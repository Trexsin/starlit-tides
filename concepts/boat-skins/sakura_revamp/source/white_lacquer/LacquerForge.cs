// LacquerForge (scratch): the painted lacquer Sakura boat (sculpt/lacquer.py) into a boat-skin prefab.
using System; using System.IO; using System.Linq; using UnityEditor; using UnityEngine; using UnityEngine.Rendering;
namespace StarlitTides.EditorTools
{
    public static class LacquerForge
    {
        const string Src = "/private/tmp/claude-501/s/537337507709/scratchpad/sculpt/out/", Gen = "Assets/_StarlitTides/Generated/BoatSkins/", Pre = "Assets/_StarlitTides/Resources/BoatSkins/";
        public static void Bake() { foreach (string s in (Environment.GetEnvironmentVariable("FOX") ?? "lacquer2,lacquer3").Split(',')) One(s); AssetDatabase.SaveAssets(); }
        static Texture2D Tex(string s, string k, bool data)
        {
            string p = Gen + "Textures/sakura_" + s + k + ".png"; File.Copy(Src + s + k + ".png", p, true); AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
            var t = (TextureImporter)AssetImporter.GetAtPath(p); t.sRGBTexture = !data; t.mipmapEnabled = true; t.anisoLevel = 8; t.maxTextureSize = 4096; t.wrapMode = TextureWrapMode.Clamp; t.textureCompression = TextureImporterCompression.CompressedHQ; t.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        static void One(string s)
        {
            string id = "sakura_" + s; var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = id };
            m.SetTexture("_BaseMap", Tex(s, "_albedo", false)); m.SetTexture("_MetallicGlossMap", Tex(s, "_metal", true)); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1f); m.SetFloat("_Metallic", 1f);
            m.SetTexture("_EmissionMap", Tex(s, "_emit", false)); m.SetColor("_EmissionColor", Color.white * 2.5f); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            string mp = Gen + "Materials/" + id + ".mat"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(m, mp); var meshes = new[] { DragonForge.Load(s, 0), DragonForge.Load(s, 1) }; string ap = Gen + "Meshes/" + id + ".asset"; AssetDatabase.DeleteAsset(ap); AssetDatabase.CreateAsset(meshes[0], ap); AssetDatabase.AddObjectToAsset(meshes[1], ap);
            var root = new GameObject(id).transform; for (int i = 0; i < 2; i++) { var g = new GameObject("Part"); g.transform.SetParent(root, false); g.AddComponent<MeshFilter>().sharedMesh = meshes[i]; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.lightProbeUsage = LightProbeUsage.Off; }
            var lg = new GameObject("FX Light"); lg.transform.SetParent(root, false); lg.transform.localPosition = new Vector3(0f, 1.3f, 0f); var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.74f, 0.82f); l.intensity = 0.7f; l.range = 5f; l.shadows = LightShadows.None;
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, Pre + id + ".prefab"); UnityEngine.Object.DestroyImmediate(root.gameObject); Debug.Log("[WF] baked " + id + " tris " + meshes.Sum(x => x.triangles.Length / 3));
        }
    }
}
