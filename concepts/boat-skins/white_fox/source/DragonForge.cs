// DragonForge: turns the sculpted dragons (sculpt/out) into boat-skin prefabs.
using System; using System.IO; using System.Linq; using System.Collections.Generic;
using UnityEditor; using UnityEngine; using UnityEngine.Rendering;
namespace StarlitTides.EditorTools
{
    public static class DragonForge
    {
        const string Src = "/private/tmp/claude-501/s/537337507709/scratchpad/sculpt/out/", Gen = "Assets/_StarlitTides/Generated/BoatSkins/", Pre = "Assets/_StarlitTides/Resources/BoatSkins/";
        public static void Bake(string list) { foreach (string s in list.Split(',')) try { One(s); } catch (Exception e) { Debug.LogError("[DF] " + s + ": " + e); } AssetDatabase.SaveAssets(); }
        internal static Texture2D Tex(string s, string k, bool data)
        {
            string p = Gen + "Textures/wyrm_" + s + k + ".png"; File.Copy(Src + s + k + ".png", p, true); AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
            var t = (TextureImporter)AssetImporter.GetAtPath(p); t.sRGBTexture = !data; t.mipmapEnabled = false; t.wrapMode = TextureWrapMode.Clamp; t.npotScale = TextureImporterNPOTScale.None; t.textureCompression = TextureImporterCompression.Uncompressed; t.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        internal static Mesh Load(string s, int i)
        {
            using (var r = new BinaryReader(File.OpenRead(Src + s + "_" + i + ".bin")))
            {
                int nv = r.ReadInt32(), nf = r.ReadInt32(); var v = new Vector3[nv]; var n = new Vector3[nv]; var u = new Vector2[nv];
                for (int k = 0; k < nv; k++) { v[k] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); n[k] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); u[k] = new Vector2(r.ReadSingle(), r.ReadSingle()); }
                var t = new int[nf * 3]; for (int k = 0; k < t.Length; k++) t[k] = r.ReadInt32();
                for (int k = 0; k < t.Length; k += 3) if (Vector3.Dot(Vector3.Cross(v[t[k + 1]] - v[t[k]], v[t[k + 2]] - v[t[k]]), n[t[k]] + n[t[k + 1]] + n[t[k + 2]]) < 0f) { int q = t[k + 1]; t[k + 1] = t[k + 2]; t[k + 2] = q; }
                var m = new Mesh { name = s + " " + i, indexFormat = IndexFormat.UInt32 }; m.vertices = v; m.normals = n; m.uv = u; m.triangles = t; m.RecalculateBounds(); return m;
            }
        }
        static void One(string s)
        {
            string id = "wyrm_" + s; var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetTexture("_BaseMap", Tex(s, "_albedo", false)); m.SetTexture("_MetallicGlossMap", Tex(s, "_metal", true)); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1f); m.SetFloat("_Metallic", 1f);
            m.SetTexture("_EmissionMap", Tex(s, "_emit", false)); m.SetColor("_EmissionColor", Color.white * 2.5f); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; m.name = id;
            string mp = Gen + "Materials/" + id + ".mat"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(m, mp);
            var meshes = new[] { Load(s, 0), Load(s, 1) }; string ap = Gen + "Meshes/" + id + ".asset"; AssetDatabase.DeleteAsset(ap); AssetDatabase.CreateAsset(meshes[0], ap); AssetDatabase.AddObjectToAsset(meshes[1], ap);
            var root = new GameObject(id).transform;
            for (int i = 0; i < 2; i++) { var g = new GameObject(i == 0 ? "Part" : "Wing Part"); g.transform.SetParent(root, false); g.AddComponent<MeshFilter>().sharedMesh = meshes[i]; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.lightProbeUsage = LightProbeUsage.Off; }
            Mesh quad = null; float[] a = File.ReadAllText(Src + s + ".txt").Split(' ').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); Vector3 mouth = new Vector3(a[0], a[1], a[2]);
            // the motes, lights and breath marker of the skin it would replace; not its rings and ribbons
            var old = AssetDatabase.LoadAssetAtPath<GameObject>(Pre + "wyrm.prefab");
            foreach (Transform t in old.transform) if (t.name == "FX Mote" || t.name == "FX Light" || t.name.StartsWith("FX Anchor")) { var c = UnityEngine.Object.Instantiate(t.gameObject, root, false); c.name = t.name; var cf = c.GetComponent<MeshFilter>(); if (cf != null) { if (quad == null) { quad = UnityEngine.Object.Instantiate(cf.sharedMesh); quad.name = "wyrm quad"; AssetDatabase.AddObjectToAsset(quad, ap); } if (cf.sharedMesh.vertexCount != quad.vertexCount) Debug.LogError("[DF] odd mote mesh"); cf.sharedMesh = quad; } if (t.name.StartsWith("FX Anchor")) c.transform.localPosition = mouth; }
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, Pre + id + ".prefab"); UnityEngine.Object.DestroyImmediate(root.gameObject); Debug.Log("[DF] baked " + id + " tris " + meshes.Sum(x => x.triangles.Length / 3));
        }
    }
}
