// StarlitNoiseTextures: two small textures that let the sea and sky shaders skip
// most of their noise maths without changing how anything looks.
//
//   _StarlitNoiseLattice  1024 x 1024 random numbers (2 MB). The sea and sky's
//                         value noise reads its four corner values from here in a
//                         single gather instead of hashing them (StarlitNoise.hlsl,
//                         STARLIT_NOISE_TEXTURE). Same noise shape and softness.
//   _StarlitGalaxyNoise   512 x 512 cube map of the Milky Way's three noise fields
//                         (12 MB), drawn once at start-up by StarlitGalaxyBake.shader.
//                         They depend on the view direction only, so the sky reads
//                         them instead of working out nine octaves of 3D noise.
//
// Both are set as global shader textures before the first scene loads (and in the
// editor, so the Scene view matches).

using UnityEngine;
using UnityEngine.Rendering;

namespace StarlitTides
{
    public static class StarlitNoiseTextures
    {
        const int LatticeSize = 1024;   // must match SN_LATTICE_SIZE in StarlitNoise.hlsl
        const int GalaxySize = 512;

        static readonly int LatticeId = Shader.PropertyToID("_StarlitNoiseLattice");
        static readonly int GalaxyId = Shader.PropertyToID("_StarlitGalaxyNoise");
        static readonly int BakeFaceId = Shader.PropertyToID("_BakeFace");
        static readonly int BakeSizeId = Shader.PropertyToID("_BakeSize");

        static Texture2D lattice;
        static RenderTexture galaxy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            if (lattice == null) lattice = MakeLattice();
            Shader.SetGlobalTexture(LatticeId, lattice);

            if (galaxy == null || !galaxy.IsCreated()) BakeGalaxy();
            if (galaxy != null) Shader.SetGlobalTexture(GalaxyId, galaxy);
        }

        static Texture2D MakeLattice()
        {
            // OpenGL ES doesn't promise 16-bit whole-number textures (an extension adds them); every
            // phone has half floats, so those stand in where the 16-bit ones are missing.
            bool r16 = SystemInfo.SupportsTextureFormat(TextureFormat.R16);
            var tex = new Texture2D(LatticeSize, LatticeSize, r16 ? TextureFormat.R16 : TextureFormat.RHalf, false, true)
            {
                name = "StarlitNoiseLattice",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Point,
                anisoLevel = 0,
                hideFlags = HideFlags.HideAndDontSave
            };
            var values = new ushort[LatticeSize * LatticeSize];
            var random = new System.Random(20261205);   // fixed: the same sea every launch
            for (int i = 0; i < values.Length; i++)
            {
                int v = random.Next(0, 65536);
                values[i] = r16 ? (ushort)v : Mathf.FloatToHalf(v / 65535f);
            }
            if (!r16) Debug.Log("[Starlit Tides] Noise grid: half floats (no 16-bit textures here).");
            tex.SetPixelData(values, 0);
            tex.Apply(false, true);   // GPU only from here: no CPU copy kept
            return tex;
        }

        static void BakeGalaxy()
        {
            Shader shader = Resources.Load<Shader>("StarlitGalaxyBake");
            if (shader == null || !shader.isSupported) return;

            if (galaxy != null) Object.DestroyImmediate(galaxy);
            var desc = new RenderTextureDescriptor(GalaxySize, GalaxySize, RenderTextureFormat.ARGBHalf, 0)
            {
                dimension = TextureDimension.Cube,
                useMipMap = false,
                autoGenerateMips = false,
                msaaSamples = 1
            };
            galaxy = new RenderTexture(desc)
            {
                name = "StarlitGalaxyNoise",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            galaxy.Create();

            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            var block = new MaterialPropertyBlock();
            var cmd = new CommandBuffer { name = "Starlit Galaxy Bake" };
            for (int face = 0; face < 6; face++)
            {
                cmd.SetRenderTarget(galaxy, 0, CubemapFace.PositiveX + face);
                block.SetInt(BakeFaceId, face);
                block.SetFloat(BakeSizeId, GalaxySize);
                cmd.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1, block);
                Graphics.ExecuteCommandBuffer(cmd);   // run per face: the block is read when recorded
                cmd.Clear();
            }
            cmd.Release();
            Object.DestroyImmediate(material);
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void EditorInit()
        {
            // Textures made with HideAndDontSave outlive a script reload: free them first.
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += () =>
            {
                if (lattice != null) Object.DestroyImmediate(lattice);
                if (galaxy != null) Object.DestroyImmediate(galaxy);
            };
            // The graphics device may not be ready this early on the first import.
            UnityEditor.EditorApplication.delayCall += Init;
        }
#endif
    }
}
