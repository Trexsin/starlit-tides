// StarlitFullScreenFeature: the atmosphere and sharpening passes, drawn with as
// little memory traffic as possible.
//
// URP's own "Full Screen Pass" feature copies the whole camera picture into a new
// texture before every pass, and that copy takes the camera's settings: with MSAA
// on it is a multisampled texture (165 MB at 2940 x 1846 with 4x MSAA and 64-bit
// colour), filled and read again every frame. These passes only ever read the
// resolved picture, so this feature draws exactly the same image with far less work:
//
//   ATMOSPHERE (before post-processing)
//     - no fog this frame: nothing is drawn at all
//     - fog without god rays: no copy. The fog is a plain mix toward the haze
//       colour, which the GPU's blending does directly on the picture
//       (pass 1 of StarlitAtmosphere: Blend One SrcAlpha).
//     - with god rays (they gather light from the picture): the bright sky is
//       taken at half size, the rays are marched over that (a quarter of the
//       pixels, one read per step) and the fog pass adds them. God rays are
//       soft, so half size looks the same; the old full-size copy of the
//       picture and the full-size march (2 reads per step per pixel) are gone.
//   SHARPEN (after post-processing)
//     - reads the post-processed picture and draws straight to the screen, which
//       also replaces URP's final copy to the screen. (When something still has to
//       follow, such as the FSR upscale, it writes a new texture instead, which
//       becomes the camera picture: still no copy.)
//     - post-processing itself writes to a single-sample texture. URP would
//       otherwise keep that output multisampled whenever a pass follows it, which
//       is wasted: post-processing writes the same value to every sample.
//     - it also applies the display settings (brightness, gamma, contrast, saturation)
//     - strength 0 and display settings at default: nothing is drawn (the picture
//       goes straight to the screen).

using System.Reflection;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace StarlitTides
{
    public class StarlitFullScreenFeature : ScriptableRendererFeature
    {
        public enum Kind { Atmosphere, Sharpen }

        public Kind kind = Kind.Atmosphere;
        public Material passMaterial;
        public RenderPassEvent injectionPoint = RenderPassEvent.BeforeRenderingPostProcessing;

        static readonly int BlitTextureId = Shader.PropertyToID("_BlitTexture");
        static readonly int BlitScaleBiasId = Shader.PropertyToID("_BlitScaleBias");
        static readonly int AtmoParamsId = Shader.PropertyToID("_AtmoParams");
        static readonly int AtmoRayParamsId = Shader.PropertyToID("_AtmoRayParams");
        static readonly int SharpnessId = Shader.PropertyToID("_StarlitSharpness");
        static readonly int DisplayOnId = Shader.PropertyToID("_StarlitDisplayOn");
        static readonly int GodRaysId = Shader.PropertyToID("_StarlitGodRays");

        AtmospherePass atmospherePass;
        SharpenPass sharpenPass;
        PostTargetPass postTargetPass;

        public override void Create()
        {
            atmospherePass = new AtmospherePass();
            sharpenPass = new SharpenPass();
            postTargetPass = new PostTargetPass();
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            CameraType type = renderingData.cameraData.cameraType;
            if (type == CameraType.Preview || type == CameraType.Reflection || passMaterial == null) return;

            if (kind == Kind.Atmosphere)
            {
                // The shader leaves the picture untouched without fog: skip it.
                if (Shader.GetGlobalVector(AtmoParamsId).x <= 0f) return;
                atmospherePass.material = passMaterial;
                atmospherePass.renderPassEvent = injectionPoint;
                atmospherePass.ConfigureInput(ScriptableRenderPassInput.Depth);
                atmospherePass.requiresIntermediateTexture = true;
                renderer.EnqueuePass(atmospherePass);
            }
            else
            {
                // (The same pass applies the display settings: brightness, gamma, contrast, saturation.)
                if (Shader.GetGlobalFloat(SharpnessId) <= 0.001f && Shader.GetGlobalFloat(DisplayOnId) < 0.5f) return;
                postTargetPass.renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                renderer.EnqueuePass(postTargetPass);
                sharpenPass.material = passMaterial;
                sharpenPass.renderPassEvent = injectionPoint;
                sharpenPass.requiresIntermediateTexture = true;
                renderer.EnqueuePass(sharpenPass);
            }
        }

        // ---------------------------------------------------------------- shared

        class PassData
        {
            public Material material;
            public int passIndex;
            public TextureHandle source;
            public TextureHandle destination;
            public TextureHandle extra;
            public int extraId;
            public MaterialPropertyBlock block;
        }

        static TextureDesc SingleSample(RenderGraph graph, TextureHandle like, string name)
        {
            TextureDesc desc = graph.GetTextureDesc(like);
            desc.name = name;
            desc.msaaSamples = MSAASamples.None;
            desc.bindTextureMS = false;
            desc.clearBuffer = false;
            return desc;
        }

        static Vector4 ScaleBias(in RasterGraphContext context, in TextureHandle source, in TextureHandle destination)
        {
            if (!source.IsValid()) return new Vector4(1f, 1f, 0f, 0f);
            RTHandle handle = source;
            Vector2 scale = handle != null && handle.useScaling ? (Vector2)handle.rtHandleProperties.rtHandleScale : Vector2.one;
            bool flip = context.GetTextureUVOrigin(in source) != context.GetTextureUVOrigin(in destination);
            return flip ? new Vector4(scale.x, -scale.y, 0f, scale.y) : new Vector4(scale.x, scale.y, 0f, 0f);
        }

        static void AddDraw(RenderGraph graph, string name, Material material, int passIndex, TextureHandle source,
                            TextureHandle destination, TextureHandle depth, MaterialPropertyBlock block, bool coversAll = false,
                            TextureHandle extra = default, int extraId = 0)
        {
            using (var builder = graph.AddRasterRenderPass<PassData>(name, out PassData data))
            {
                data.material = material;
                data.passIndex = passIndex;
                data.source = source;
                data.destination = destination;
                data.block = block;
                data.extra = extra;
                data.extraId = extraId;
                if (source.IsValid()) builder.UseTexture(source, AccessFlags.Read);
                if (extra.IsValid()) builder.UseTexture(extra, AccessFlags.Read);
                if (depth.IsValid()) builder.UseTexture(depth, AccessFlags.Read);
                // Every pixel overwritten: nothing needs loading first.
                builder.SetRenderAttachment(destination, 0, coversAll ? AccessFlags.WriteAll : AccessFlags.Write);
                builder.SetRenderFunc(static (PassData d, RasterGraphContext context) =>
                {
                    d.block.Clear();
                    if (d.source.IsValid()) d.block.SetTexture(BlitTextureId, d.source);
                    if (d.extra.IsValid()) d.block.SetTexture(d.extraId, d.extra);
                    d.block.SetVector(BlitScaleBiasId, ScaleBias(in context, in d.source, in d.destination));
                    context.cmd.DrawProcedural(Matrix4x4.identity, d.material, d.passIndex, MeshTopology.Triangles, 3, 1, d.block);
                });
            }
        }

        // ---------------------------------------------------------------- atmosphere

        class AtmospherePass : ScriptableRenderPass
        {
            public Material material;
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            readonly MaterialPropertyBlock brightBlock = new MaterialPropertyBlock();
            readonly MaterialPropertyBlock raysBlock = new MaterialPropertyBlock();
            static GraphicsFormat raysFormat = GraphicsFormat.None;

            // One channel of light (it can go past 1): half float where the GPU can draw to it.
            static GraphicsFormat RaysFormat()
            {
                if (raysFormat != GraphicsFormat.None) return raysFormat;
                GraphicsFormat[] wanted = { GraphicsFormat.R16_SFloat, GraphicsFormat.R16G16B16A16_SFloat, GraphicsFormat.R8G8B8A8_UNorm };
                raysFormat = GraphicsFormat.R8G8B8A8_UNorm;
                foreach (GraphicsFormat f in wanted)
                    if (SystemInfo.IsFormatSupported(f, GraphicsFormatUsage.Render)) { raysFormat = f; break; }
                return raysFormat;
            }

            static TextureDesc HalfSize(RenderGraph graph, TextureHandle like, string name)
            {
                TextureDesc desc = SingleSample(graph, like, name);
                Vector2Int size = desc.CalculateFinalDimensions();
                desc.sizeMode = TextureSizeMode.Explicit;
                desc.width = Mathf.Max(1, (size.x + 1) / 2);
                desc.height = Mathf.Max(1, (size.y + 1) / 2);
                desc.format = RaysFormat();
                desc.filterMode = FilterMode.Bilinear;
                desc.wrapMode = TextureWrapMode.Clamp;
                desc.useMipMap = false;
                desc.autoGenerateMips = false;
                return desc;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                UniversalResourceData resources = frameData.Get<UniversalResourceData>();
                TextureHandle color = resources.activeColorTexture;
                TextureHandle depth = resources.cameraDepthTexture;
                if (!color.IsValid()) return;

                // (The shader's RaysOn() makes the same test.)
                Vector4 rayParams = Shader.GetGlobalVector(AtmoRayParamsId);
                bool rays = rayParams.w > 0.5f && rayParams.x > 0f;
                if (!rays)
                {
                    // Fog only: blended straight onto the picture.
                    AddDraw(graph, "Starlit Atmosphere (fog)", material, 1, TextureHandle.nullHandle, color, depth, block);
                    return;
                }
                // God rays at half size: the bright sky (reading the resolved picture), then the march.
                TextureHandle bright = graph.CreateTexture(HalfSize(graph, color, "_StarlitGodRaysBright"));
                TextureHandle light = graph.CreateTexture(HalfSize(graph, color, "_StarlitGodRays"));
                AddDraw(graph, "Starlit God Rays (bright)", material, 2, color, bright, depth, brightBlock, coversAll: true);
                AddDraw(graph, "Starlit God Rays", material, 3, bright, light, TextureHandle.nullHandle, raysBlock, coversAll: true);
                // Fog and rays together, blended onto the picture (no full-size copy).
                AddDraw(graph, "Starlit Atmosphere (fog + rays)", material, 1, TextureHandle.nullHandle, color, depth, block,
                        extra: light, extraId: GodRaysId);
            }
        }

        // ---------------------------------------------------------------- sharpen

        // Gives post-processing a single-sample texture to write to. (A camera stack
        // sets its own target afterwards, which then takes precedence.)
        class PostTargetPass : ScriptableRenderPass
        {
            static readonly PropertyInfo Destination = typeof(UniversalResourceData).GetProperty(
                "destinationCameraColor", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                if (Destination == null || !Destination.CanWrite) return;
                UniversalResourceData resources = frameData.Get<UniversalResourceData>();
                TextureHandle color = resources.activeColorTexture;
                if (!color.IsValid() || resources.isActiveTargetBackBuffer) return;
                if (graph.GetTextureDesc(color).msaaSamples == MSAASamples.None) return;   // already single-sample
                TextureHandle existing = (TextureHandle)Destination.GetValue(resources);
                if (existing.IsValid()) return;
                Destination.SetValue(resources, graph.CreateTexture(SingleSample(graph, color, "_CameraColorAfterPostProcessing")));
            }
        }

        class SharpenPass : ScriptableRenderPass
        {
            public Material material;
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                UniversalResourceData resources = frameData.Get<UniversalResourceData>();
                UniversalCameraData camera = frameData.Get<UniversalCameraData>();
                TextureHandle source = resources.activeColorTexture;
                if (!source.IsValid() || resources.isActiveTargetBackBuffer) return;

                if (CanDrawToScreen(graph, camera, resources, source))
                {
                    // Sharpen straight into the screen and tell URP the picture is there,
                    // so it skips its own final copy.
                    AddDraw(graph, "Starlit Sharpen", material, 0, source, resources.backBufferColor, TextureHandle.nullHandle, block, coversAll: true);
                    resources.SwitchActiveTexturesToBackbuffer();
                    return;
                }
                TextureHandle destination = graph.CreateTexture(SingleSample(graph, source, "_StarlitSharpened"));
                AddDraw(graph, "Starlit Sharpen", material, 0, source, destination, TextureHandle.nullHandle, block);
                resources.cameraColor = destination;
            }

            // URP's final copy to the screen is a plain copy (and so can be replaced)
            // unless one of these needs it: the FSR upscale or FXAA after this pass,
            // HDR or alpha output, a part-screen viewport, a render texture target, a
            // shader colour conversion, frame captures, or the debug views.
            static bool CanDrawToScreen(RenderGraph graph, UniversalCameraData camera, UniversalResourceData resources, TextureHandle source)
            {
                if (Debug.isDebugBuild || !camera.isGameCamera || !camera.resolveFinalTarget) return false;
                if (!camera.isDefaultViewport || camera.isHDROutputActive || camera.isAlphaOutputEnabled) return false;
                if (camera.targetTexture != null || Display.main.requiresSrgbBlitToBackbuffer || camera.captureActions != null) return false;
                if (camera.antialiasing == AntialiasingMode.FastApproximateAntialiasing || camera.renderScale < 0.999f) return false;
                if (!resources.backBufferColor.IsValid()) return false;
                // Same size as the screen (no upscaling still to come).
                Vector2Int size = graph.GetTextureDesc(source).CalculateFinalDimensions();
                RenderTargetInfo screen = graph.GetRenderTargetInfo(resources.backBufferColor);
                return size.x == screen.width && size.y == screen.height;
            }
        }
    }
}
