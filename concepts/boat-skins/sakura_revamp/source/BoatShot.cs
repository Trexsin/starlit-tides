using System; using System.Collections; using System.IO; using System.Linq;
using UnityEngine; using UnityEditor; using UnityEditor.SceneManagement; using Unity.Cinemachine;
using StarlitTides;
[InitializeOnLoad]
public static class BoatShot
{
    static BoatShot() { EditorApplication.playModeStateChanged += s => {
        if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("bshot", false)) new GameObject("BoatBot").AddComponent<BoatBot>();
        if (s == PlayModeStateChange.EnteredEditMode && SessionState.GetBool("bshot", false)) { SessionState.SetBool("bshot", false); EditorApplication.Exit(0); } }; }
    public static void Run() { string b = Environment.GetEnvironmentVariable("BAKE"); if (!string.IsNullOrEmpty(b)) StarlitTides.EditorTools.DragonForge.Bake(b); if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WF_DESIGNS"))) StarlitTides.EditorTools.WayfarerForge.Designs(); SessionState.SetBool("bshot", true); EditorSceneManager.OpenScene("Assets/_StarlitTides/Scenes/StarlitBay.unity"); EditorApplication.EnterPlaymode(); }
}
public class BoatBot : MonoBehaviour
{
    string dir; float born; int errors; bool clear = true;
    void Log(string s) { File.AppendAllText(dir + "/out.txt", s + "\n"); }
    void Start()
    {
        DontDestroyOnLoad(gameObject); dir = Environment.GetEnvironmentVariable("SHOT_DIR"); born = Time.realtimeSinceStartup;
        Application.runInBackground = true; Time.captureDeltaTime = 1f / 30f; AudioListener.pause = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
        Application.logMessageReceived += (m, st, t) => { if (t == LogType.Exception || t == LogType.Error) { errors++; if (errors < 6) Log("ERR " + m + "\n" + st); } };
        StartCoroutine(Go());
    }
    void LateUpdate()
    {
        GameManager g = GameManager.Instance; if (g != null && g.lightMeter != null && g.IsPlaying) { float v = g.lightMeter.Value; if (v < 0.97f) g.lightMeter.Add(1f - v); }
        if (clear && BoatController.Instance != null) foreach (DriftingObject o in DriftingObject.Active.ToList()) if (Mathf.Abs(o.transform.position.z - BoatController.Instance.transform.position.z) < 22f) o.gameObject.SetActive(false);
        if (Time.realtimeSinceStartup - born > 900f) { Log("TIMEUP"); EditorApplication.ExitPlaymode(); enabled = false; }
    }
    readonly System.Collections.Generic.List<Renderer> hidden = new System.Collections.Generic.List<Renderer>();
    void Snap(string file, int W, int H)
    {
        Camera cam = Camera.main; var big = new RenderTexture(W * 2, H * 2, 24) { antiAliasing = 4 }; var rt = new RenderTexture(W, H, 0);
        var req = new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = big }; UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam, req);
        Graphics.Blit(big, rt); big.Release(); var act = RenderTexture.active; RenderTexture.active = rt; var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); RenderTexture.active = act;
        File.WriteAllBytes(dir + "/" + file + ".png", tex.EncodeToPNG()); Destroy(tex); rt.Release();
    }
    IEnumerator Go()
    {
        for (int i = 0; i < 40; i++) yield return null;
        GameManager.Instance.StartRun(); yield return null;
        if (LevelSystem.Instance != null) LevelSystem.Instance.enabled = false;
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude)) c.enabled = false;
        Camera cam = Camera.main; cam.targetTexture = new RenderTexture(320, 180, 24); var brain = cam.GetComponent<CinemachineBrain>();
        for (int i = 0; i < 520; i++) yield return null;      // the zone title has gone and the view is back
        foreach (string id in Environment.GetEnvironmentVariable("BOATS").Split(','))
        {
            string kind = id.StartsWith("wyrm") ? "wyrm" : id.StartsWith("indigo") ? "indigo" : id.StartsWith("sakura") ? "sakura" : "wayfarer"; BoatSkin b0 = BoatSkins.All.First(x => x.id == kind);
            BoatModel.ApplySkin(BoatController.Instance, new BoatSkin { id = kind, name = b0.name, style = b0.style, rarity = b0.rarity, line = b0.line, swatch = b0.swatch, light = b0.light, vessel = "BoatSkins/" + id });
            for (int i = 0; i < 45; i++) yield return null;
            Transform v = BoatController.Instance.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.StartsWith("Vessel")) ?? BoatController.Instance.transform;
            var rs = BoatController.Instance.GetComponentsInChildren<MeshRenderer>().Where(r => (r.name == "Part" || r.name.StartsWith("Wing")) && r.enabled).ToList();
            Bounds bb = rs.Count > 0 ? rs[0].bounds : new Bounds(v.position, Vector3.one); foreach (var r in rs) bb.Encapsulate(r.bounds);
            Log(id + " size " + bb.size + " tris " + rs.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3) + " t " + (Time.realtimeSinceStartup - born).ToString("F0"));
            if (Environment.GetEnvironmentVariable("CLIP") == "1")
            {
                // the back's ridge line and the keel line, in slices along the vessel
                var ves = BoatController.Instance.GetComponentsInChildren<Transform>().First(t => t.name == "Vessel" || t.name.StartsWith("Vessel")); Bounds lb = new Bounds(); bool any = false; var pts = new System.Collections.Generic.List<Vector3>();
                foreach (var r in rs.Where(q => q.name == "Part")) { var mm = ves.worldToLocalMatrix * r.transform.localToWorldMatrix; foreach (Vector3 q in r.GetComponent<MeshFilter>().sharedMesh.vertices) { Vector3 w = mm.MultiplyPoint3x4(q); if (float.IsNaN(w.x)) continue; pts.Add(w); if (!any) { lb = new Bounds(w, Vector3.zero); any = true; } else lb.Encapsulate(w); } }
                const int S = 14; var top = new Vector3[S]; var bot = new Vector3[S]; for (int i = 0; i < S; i++) { top[i].y = -99f; bot[i].y = 99f; }
                foreach (Vector3 q in pts) { int i = Mathf.Clamp((int)((q.z - lb.min.z) / lb.size.z * S), 0, S - 1); if (q.y > top[i].y) top[i] = q; if (q.y < bot[i].y) bot[i] = q; }
                foreach (int zone in new[] { 0, 4 })
                {
                    VoyageDirector.Instance.DebugJumpToZone(zone); for (int i = 0; i < 240; i++) yield return null;
                    int n = 450, over = 0, slices = 0, air = 0;
                    for (int i = 0; i < n; i++)
                    {
                        yield return null; int o = 0, k = 0; for (int j = 1; j < S - 2; j++) { Vector3 w = ves.TransformPoint(top[j]); if (OceanController.Instance.GetWaterHeight(w) > w.y) o++; w = ves.TransformPoint(bot[j]); Vector3 w2 = ves.TransformPoint(id == "indigo_3" ? new Vector3(-bot[j].x, bot[j].y, bot[j].z) : bot[j]); if (OceanController.Instance.GetWaterHeight(w) < w.y && OceanController.Instance.GetWaterHeight(w2) < w2.y) k++; }
                        slices += o; if (o > 0) over++; if (k == S - 3) air++;
                    }
                    Log(id + " zone " + zone + " back under water: " + (100f * over / n).ToString("F1") + "% of frames, " + (100f * slices / n / (S - 3)).ToString("F1") + "% of the back; wholly out of the water " + (100f * air / n).ToString("F1") + "%");
                }
                VoyageDirector.Instance.DebugJumpToZone(0); for (int i = 0; i < 240; i++) yield return null;
            }
            if (Environment.GetEnvironmentVariable("DASH") == "1")
            {
                var bc = BoatController.Instance; var F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude)) c.enabled = false;
                for (int d = 0; d < 1; d++)
                {
                    typeof(BoatController).GetField("dashPressedAt", F).SetValue(bc, Time.unscaledTime); int fr = 0; while (!bc.IsDashing && fr++ < 20) { typeof(BoatController).GetField("dashPressedAt", F).SetValue(bc, Time.unscaledTime); yield return null; }
                    Log(id + " dashing " + bc.IsDashing);
                    for (int i = 0; i <= 27; i++)
                    {
                        if (i % 5 == 2)
                        {
                            Snap(id + "_dash" + (i / 5), 1920, 1080); brain.enabled = false; Vector3 pp = cam.transform.position; Quaternion qq = cam.transform.rotation; float ff = cam.fieldOfView; Vector3 cc0 = v.position + Vector3.up * .9f; Vector3 of = new Vector3(2.6f, 2.0f, -4.6f); cam.transform.position = cc0 + of; cam.transform.rotation = Quaternion.LookRotation(-of); cam.fieldOfView = 44f; Snap(id + "_dashnear" + (i / 5), 960, 640); cam.transform.SetPositionAndRotation(pp, qq); cam.fieldOfView = ff; brain.enabled = true;
                        }
                        yield return null;
                    }
                }
                for (int i = 0; i < 60; i++) yield return null;
                var pv = new BoatPreview(1272, 832); pv.SetActive(true); var sk = BoatSkins.Find("wyrm"); string was = sk.vessel; sk.vessel = "BoatSkins/" + id; pv.Show(sk);
                for (int i = 0; i <= 200; i++)
                {
                    pv.Tick(); yield return null; if (i == 30 || i == 142 || i == 148 || i == 156) { var act = RenderTexture.active; RenderTexture.active = pv.Texture; var tx = new Texture2D(pv.Texture.width, pv.Texture.height, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, tx.width, tx.height), 0, 0); RenderTexture.active = act; File.WriteAllBytes(dir + "/" + id + "_yard" + i + ".png", tx.EncodeToPNG()); Destroy(tx); }
                }
                pv.Dispose(); sk.vessel = was;
            }
            if (Environment.GetEnvironmentVariable("YARD") == "1")
            {   // the harbour's own skin picture: neutral light, so the true colours show
                var pv = new BoatPreview(1272, 832); pv.SetActive(true); pv.Show(new BoatSkin { id = kind, name = b0.name, style = b0.style, rarity = b0.rarity, line = b0.line, swatch = b0.swatch, light = b0.light, vessel = "BoatSkins/" + id });
                for (int i = 0; i <= 40; i++) { pv.Tick(); yield return null; }
                var act = RenderTexture.active; RenderTexture.active = pv.Texture; var tx = new Texture2D(pv.Texture.width, pv.Texture.height, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, tx.width, tx.height), 0, 0); RenderTexture.active = act; File.WriteAllBytes(dir + "/" + id + "_yard.png", tx.EncodeToPNG()); Destroy(tx); pv.Dispose();
            }
            Time.timeScale = 0f; yield return null; yield return null;
            Snap(id + "_game", 1920, 1080);
            foreach (var ps in FindObjectsByType<ParticleSystemRenderer>(FindObjectsInactive.Exclude)) if (!ps.transform.IsChildOf(BoatController.Instance.transform)) { ps.enabled = false; hidden.Add(ps); }
            brain.enabled = false; Vector3 p0 = cam.transform.position; Quaternion q0 = cam.transform.rotation; float f0 = cam.fieldOfView; bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds); Vector3 c0 = bb.center;
            foreach (var shot in new (string n, Vector3 o, float fov)[] { ("hero", new Vector3(-3.2f, 1.0f, 4.6f), 38f), ("rear", new Vector3(1.6f, 2.6f, -4.6f), 38f), ("side", new Vector3(-5.6f, .7f, .3f), 36f), ("face", new Vector3(-1.5f, .75f, 3.6f), 26f), ("top", new Vector3(1.9f, 4.2f, -3.4f), 38f) })
            {
                Transform an = v.GetComponentsInChildren<Transform>().FirstOrDefault(z => z.name == "FX Anchor Breath"); Vector3 cc = shot.n == "face" && an != null ? an.position + new Vector3(0f, .28f, -.45f) : c0 - (id.Contains("silk") ? BoatController.Instance.transform.forward * (id.EndsWith("3") ? 1.0f : .6f) : id.Contains("_rim") || id.Contains("_dress") || id.Contains("_set") ? BoatController.Instance.transform.forward * .45f : Vector3.zero); cam.transform.position = cc + shot.o; cam.transform.rotation = Quaternion.LookRotation(-shot.o, Vector3.up); cam.fieldOfView = shot.fov * (id.StartsWith("indigo") ? 1.06f : id.Contains("torii") || id.Contains("robe") || id.Contains("armour") ? 1.16f : 1f);
                yield return null; Snap(id + "_" + shot.n, 1200, 800);
            }
            foreach (var ps in hidden) if (ps != null) ps.enabled = true; hidden.Clear();
            cam.transform.SetPositionAndRotation(p0, q0); cam.fieldOfView = f0; brain.enabled = true; Time.timeScale = 1f; yield return null;
        }
        Log("DONE errors " + errors); EditorApplication.ExitPlaymode();
    }
}
