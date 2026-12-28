// NightForge (scratch): the Night Blade (sculpt/neon.py game) into the game's skin prefab.
using System.IO; using UnityEditor; using UnityEngine; using UnityEngine.Rendering;
namespace StarlitTides.EditorTools
{
    public static class NightForge
    {
        const string Src = "/private/tmp/claude-501/s/537337507709/scratchpad/sculpt/out/", Gen = "Assets/_StarlitTides/Generated/BoatSkins/", Id = "nightblade";
        static Texture2D Tex(string k, bool data)
        {
            string p = Gen + "Textures/" + Id + k + ".png"; File.Copy(Src + Id + k + ".png", p, true); AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
            var t = (TextureImporter)AssetImporter.GetAtPath(p); t.sRGBTexture = !data; t.mipmapEnabled = true; t.anisoLevel = 8; t.maxTextureSize = 4096; t.wrapMode = TextureWrapMode.Clamp; t.textureCompression = TextureImporterCompression.CompressedHQ;
            foreach (string pf in new[] { "iPhone", "Android" }) { var s = t.GetPlatformTextureSettings(pf); s.overridden = true; s.maxTextureSize = k == "_albedo" ? 2048 : 1024; s.format = TextureImporterFormat.ASTC_6x6; t.SetPlatformTextureSettings(s); }
            t.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        public static void Bake()
        {
            string mp = Gen + "Materials/" + Id + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(mp); if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, mp); }
            m.SetTexture("_BaseMap", Tex("_albedo", false)); m.SetTexture("_MetallicGlossMap", Tex("_metal", true)); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1f); m.SetFloat("_Metallic", 1f);
            m.SetTexture("_EmissionMap", Tex("_emit", false)); m.SetColor("_EmissionColor", Color.white * 2.1f); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; EditorUtility.SetDirty(m);
            string[] names = { "Part", "Shutters", "Fin R", "Fin L", "Wing R", "Wing L", "Blade R", "Blade L" }; Vector3[] at = { Vector3.zero, new Vector3(0f, 0.85f, -4.0825f), new Vector3(1f, 1.21f, -2.75f), new Vector3(-1f, 1.21f, -2.75f), new Vector3(1.3f, 0.55f, -0.7f), new Vector3(-1.3f, 0.55f, -0.7f), new Vector3(0.75f, 0.42f, 1.839f), new Vector3(-0.75f, 0.42f, 1.839f) };
            string ap = Gen + "Meshes/" + Id + ".asset"; AssetDatabase.DeleteAsset(ap); var root = new GameObject(Id).transform; int tris = 0;
            for (int i = 0; i < 8; i++)
            {
                Mesh me = DragonForge.Load(Id, i); me.name = Id + " " + names[i]; if (i == 0) AssetDatabase.CreateAsset(me, ap); else AssetDatabase.AddObjectToAsset(me, ap); tris += me.triangles.Length / 3;
                var g = new GameObject(names[i]); g.transform.SetParent(root, false); g.transform.localPosition = at[i]; g.AddComponent<MeshFilter>().sharedMesh = me; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.lightProbeUsage = LightProbeUsage.Off;
            }
            void Anchor(string n, Vector3 p) { var g = new GameObject("FX Anchor " + n); g.transform.SetParent(root, false); g.transform.localPosition = p; }
            Anchor("Engine", new Vector3(0f, 0.85f, -4.5f)); Anchor("Jet R", new Vector3(0.98f, 0.68f, -4.1f)); Anchor("Jet L", new Vector3(-0.98f, 0.68f, -4.1f)); Anchor("Tip R", new Vector3(2.93f, 0.84f, -3.3f)); Anchor("Tip L", new Vector3(-2.93f, 0.84f, -3.3f));
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, "Assets/_StarlitTides/Resources/BoatSkins/" + Id + ".prefab"); Object.DestroyImmediate(root.gameObject); AssetDatabase.SaveAssets(); Debug.Log("[WF] baked " + Id + " tris " + tris);
        }

        // Forms II and III (sculpt/nbforms.py): parts, hinges and anchors come from its text file; both share the first form's neon and metal.
        public static void Forms()
        {
            Material first = AssetDatabase.LoadAssetAtPath<Material>(Gen + "Materials/" + Id + ".mat");
            foreach (string id in new[] { "nightblade_2", "nightblade_3" })
            {
                Material m = first;
                if (id == "nightblade_3")
                {
                    string p = Gen + "Textures/" + id + "_albedo.png"; File.Copy(Src + id + "_albedo.png", p, true); AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate); EditorUtility.CopySerialized(AssetImporter.GetAtPath(Gen + "Textures/" + Id + "_albedo.png"), AssetImporter.GetAtPath(p)); AssetImporter.GetAtPath(p).SaveAndReimport();
                    string mp = Gen + "Materials/" + id + ".mat"; m = AssetDatabase.LoadAssetAtPath<Material>(mp); if (m == null) { m = new Material(first); AssetDatabase.CreateAsset(m, mp); } m.CopyPropertiesFromMaterial(first); m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(p)); EditorUtility.SetDirty(m);
                }
                string ap = Gen + "Meshes/" + id + ".asset"; AssetDatabase.DeleteAsset(ap); var root = new GameObject(id).transform; int tris = 0, i = 0;
                foreach (string line in File.ReadAllLines(Src + id + ".txt"))
                {
                    string[] w = line.Split('|'); float N(int k) { return float.Parse(w[k], System.Globalization.CultureInfo.InvariantCulture); } bool part = w[0] == "part";
                    var g = new GameObject(part ? w[1] : "FX Anchor " + w[1]); g.transform.SetParent(root, false); g.transform.localPosition = new Vector3(N(2), N(3), N(4)); g.transform.localScale = Vector3.one * N(5); if (!part) continue;
                    if (w[1] == "Part") g.transform.localPosition = Vector3.zero;
                    Mesh me = DragonForge.Load(id, i); me.name = id + " " + w[1]; if (i++ == 0) AssetDatabase.CreateAsset(me, ap); else AssetDatabase.AddObjectToAsset(me, ap); tris += me.triangles.Length / 3;
                    g.AddComponent<MeshFilter>().sharedMesh = me; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.lightProbeUsage = LightProbeUsage.Off;
                }
                PrefabUtility.SaveAsPrefabAsset(root.gameObject, "Assets/_StarlitTides/Resources/BoatSkins/" + id + ".prefab"); Object.DestroyImmediate(root.gameObject); Debug.Log("[WF] baked " + id + " tris " + tris);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
