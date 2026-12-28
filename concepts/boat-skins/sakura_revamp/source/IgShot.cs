using System; using System.IO; using System.Linq; using UnityEngine; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine.Rendering;
public static class IgShot
{
    public static void Run()
    {
        ShaderUtil.allowAsyncCompilation = false; string ig = Environment.GetEnvironmentVariable("IG"); string sk = Environment.GetEnvironmentVariable("SK"); if (sk != null) StarlitTides.EditorTools.WayfarerForge.BakeSakura(); else if (ig.Contains("duo") || ig.StartsWith("2") || ig.StartsWith("3") || ig.Contains("ridden")) StarlitTides.EditorTools.WayfarerForge.BakeIndigo6(); else if (ig.Contains("parasol") || ig.Contains("shell") || ig.Contains("twin") || ig.Contains("claw")) StarlitTides.EditorTools.WayfarerForge.BakeIndigo5(); else if (ig.Contains("rim") || ig.Contains("dress") || ig.Contains("set")) StarlitTides.EditorTools.WayfarerForge.BakeIndigo4(); else if (ig.Contains("prow") || ig.Contains("canopy") || ig.Contains("noren")) StarlitTides.EditorTools.WayfarerForge.BakeIndigo3(); else if (Environment.GetEnvironmentVariable("IG").Contains("silk") || Environment.GetEnvironmentVariable("IG").Contains("gold")) StarlitTides.EditorTools.WayfarerForge.BakeIndigo2(); else StarlitTides.EditorTools.WayfarerForge.BakeIndigo();
        string dir = Environment.GetEnvironmentVariable("SHOT_DIR"); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.4f, .42f, .52f);
        var l = new GameObject("L").AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.1f; l.transform.rotation = Quaternion.Euler(45, 150, 0);
        var cam = new GameObject("C").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.10f, .13f, .24f); cam.fieldOfView = 21f;
        cam.transform.position = Vector3.up * 50f; foreach (string n in (sk ?? "base," + ig).Split(','))
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Resources.Load<GameObject>("BoatSkins/" + (sk != null ? "sakura" : "indigo") + (n == "base" ? "" : "_" + n))); Vector3 c = new Vector3(0, .85f, 0); int i = 0;
            foreach (var o in new[] { new Vector3(-4.2f, 1.6f, 6f), new Vector3(-7.4f, 1f, 0f), new Vector3(3f, 4.6f, -5f), new Vector3(0f, 5.4f, -5.6f) })
            { cam.transform.position = c + o; cam.transform.LookAt(c); var rt = new RenderTexture(1200, 800, 24) { antiAliasing = 8 }; RenderPipeline.SubmitRenderRequest(cam, new RenderPipeline.StandardRequest { destination = rt }); RenderTexture.active = rt; var t = new Texture2D(1200, 800, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1200, 800), 0, 0); RenderTexture.active = null; File.WriteAllBytes(dir + "/" + n + "_" + i++ + ".png", t.EncodeToPNG()); }
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
