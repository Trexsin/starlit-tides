// FoxForge (scratch): turns the sculpted white fox (sculpt/fox.py) into a boat-skin prefab.
using System; using System.IO; using System.Linq; using UnityEditor; using UnityEngine; using UnityEngine.Rendering;
namespace StarlitTides.EditorTools
{
    public static class FoxForge
    {
        const string Src = "/private/tmp/claude-501/s/537337507709/scratchpad/sculpt/out/", Gen = "Assets/_StarlitTides/Generated/BoatSkins/", Pre = "Assets/_StarlitTides/Resources/BoatSkins/";
        public static void Bake() { foreach (string s in (Environment.GetEnvironmentVariable("FOX") ?? "fox2,fox3").Split(',')) One(s); AssetDatabase.SaveAssets(); }
        static void One(string s)
        {
            string id = "sakura_" + s; var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetTexture("_BaseMap", DragonForge.Tex(s, "_albedo", false)); m.SetTexture("_MetallicGlossMap", DragonForge.Tex(s, "_metal", true)); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1f); m.SetFloat("_Metallic", 1f);
            m.SetTexture("_EmissionMap", DragonForge.Tex(s, "_emit", false)); m.SetColor("_EmissionColor", Color.white * 2.5f); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; m.name = id;
            string mp = Gen + "Materials/" + id + ".mat"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(m, mp); var meshes = new[] { DragonForge.Load(s, 0), DragonForge.Load(s, 1) }; string ap = Gen + "Meshes/" + id + ".asset"; AssetDatabase.DeleteAsset(ap); AssetDatabase.CreateAsset(meshes[0], ap); AssetDatabase.AddObjectToAsset(meshes[1], ap);
            var root = new GameObject(id).transform; for (int i = 0; i < 2; i++) { var g = new GameObject("Part"); g.transform.SetParent(root, false); g.AddComponent<MeshFilter>().sharedMesh = meshes[i]; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.lightProbeUsage = LightProbeUsage.Off; }
            float[] a = File.ReadAllText(Src + s + ".txt").Split(' ').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var lg = new GameObject("FX Light"); lg.transform.SetParent(root, false); lg.transform.localPosition = new Vector3(a[0], a[1] + 0.1f, a[2] + 0.6f); var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.74f, 0.82f); l.intensity = s.StartsWith("stag") || s.StartsWith("barge") || s.StartsWith("bloom") || s.StartsWith("bower") ? 0.9f : 2.2f; l.range = 7f; l.shadows = LightShadows.None;
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, Pre + id + ".prefab"); UnityEngine.Object.DestroyImmediate(root.gameObject); Debug.Log("[WF] baked " + id + " tris " + meshes.Sum(x => x.triangles.Length / 3));
        }
    }
}
