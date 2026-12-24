// StarlitOutlineFeature: draws every ink outline together, just before the solid objects.
//
// The outline is a second pass of the Stylized and BoatSkin shaders. When URP drew it as part of
// the solid objects, it drew outline, object, outline, object... and every switch between the two
// started a new batch. Drawn together, the outlines batch, and so do the objects: about 70 batch
// switches a frame instead of 200 to 350.
//
// The picture is the same pixel for pixel (with MSAA 4x a few edge pixels, 0.007%, differ slightly).
// Everything here is solid and depth-tested, and outlines still go first, so where an outline and
// its object are equally far away the object still wins.
//
// A material without an outline turns the pass off: SetShaderPassEnabled(StarlitOutlineFeature.PassTag, false).

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace StarlitTides
{
    public class StarlitOutlineFeature : ScriptableRendererFeature
    {
        /// <summary>The outline passes' LightMode tag.</summary>
        public const string PassTag = "StarlitOutline";

        OutlinePass pass;

        public override void Create()
        {
            pass = new OutlinePass { renderPassEvent = RenderPassEvent.BeforeRenderingOpaques };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            renderer.EnqueuePass(pass);   // every camera: the game, the harbour's boat preview, the reflection probe
        }

        class OutlinePass : ScriptableRenderPass
        {
            static readonly ShaderTagId Tag = new ShaderTagId(PassTag);

            class PassData { public RendererListHandle list; }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                UniversalResourceData resources = frameData.Get<UniversalResourceData>();
                UniversalRenderingData rendering = frameData.Get<UniversalRenderingData>();
                UniversalCameraData camera = frameData.Get<UniversalCameraData>();
                UniversalLightData lights = frameData.Get<UniversalLightData>();
                if (!resources.activeColorTexture.IsValid() || !resources.activeDepthTexture.IsValid()) return;

                DrawingSettings draw = RenderingUtils.CreateDrawingSettings(Tag, rendering, camera, lights, camera.defaultOpaqueSortFlags);
                draw.perObjectData = PerObjectData.None;   // one flat colour: no lights or probes
                FilteringSettings filter = new FilteringSettings(RenderQueueRange.opaque);
                using (var builder = graph.AddRasterRenderPass<PassData>("Starlit Outlines", out PassData data))
                {
                    data.list = graph.CreateRendererList(new RendererListParams(rendering.cullResults, draw, filter));
                    builder.UseRendererList(data.list);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.Write);
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.ReadWrite);
                    builder.SetRenderFunc(static (PassData d, RasterGraphContext context) => context.cmd.DrawRendererList(d.list));
                }
            }
        }
    }
}
