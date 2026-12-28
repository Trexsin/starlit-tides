using System; using System.Collections; using System.IO; using System.Linq; using System.Reflection; using UnityEngine; using UnityEditor; using UnityEditor.SceneManagement; using StarlitTides;
[InitializeOnLoad] public static class NightShot
{
    static NightShot() { EditorApplication.playModeStateChanged += s => { if (!SessionState.GetBool("nshot", false)) return; if (s == PlayModeStateChange.EnteredPlayMode) new GameObject("NightBot").AddComponent<NightBot>(); if (s == PlayModeStateChange.EnteredEditMode) { SessionState.SetBool("nshot", false); EditorApplication.Exit(0); } }; }
    public static void Run() { if (Environment.GetEnvironmentVariable("BAKE") == "1") StarlitTides.EditorTools.NightForge.Bake(); if (Environment.GetEnvironmentVariable("BAKE") == "2") StarlitTides.EditorTools.NightForge.Forms(); SessionState.SetBool("nshot", true); EditorSceneManager.OpenScene("Assets/_StarlitTides/Scenes/StarlitBay.unity"); EditorApplication.EnterPlaymode(); }
}
public class NightBot : MonoBehaviour
{
    const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static; string dir; int errors; float born;
    void Log(string s) { File.AppendAllText(dir + "/night.txt", s + "\n"); }
    void Start() { DontDestroyOnLoad(gameObject); dir = Environment.GetEnvironmentVariable("SHOT_DIR"); File.Delete(dir + "/night.txt"); born = Time.realtimeSinceStartup; Application.runInBackground = true; Time.captureDeltaTime = 1f / 30f; AudioListener.pause = true; QualitySettings.vSyncCount = 0;
        Application.logMessageReceived += (m, st, t) => { if (m.Contains("Raw speaker") || m.Contains("Not allowed to access")) return; if (t == LogType.Exception || t == LogType.Error || t == LogType.Assert) { if (errors++ < 8) Log("ERR " + m + "\n" + st); } }; StartCoroutine(Go()); }
    void LateUpdate() { GameManager g = GameManager.Instance; if (g != null && g.lightMeter != null && g.IsPlaying && g.lightMeter.Value < .9f) g.lightMeter.Add(.5f); if (Time.realtimeSinceStartup - born > 130f) { Log("TIMEUP"); EditorApplication.ExitPlaymode(); enabled = false; } }
    void Snap(string file, bool ui)
    {
        Camera cam = Camera.main; var was = new System.Collections.Generic.List<Canvas>(); if (ui) foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude)) if (c.isRootCanvas && c.enabled && c.renderMode == RenderMode.ScreenSpaceOverlay) { was.Add(c); c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 1f; }
        var old = cam.targetTexture; var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 }; cam.targetTexture = rt; Canvas.ForceUpdateCanvases(); UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam, new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = rt });
        RenderTexture.active = rt; var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); RenderTexture.active = null; File.WriteAllBytes(dir + "/" + file + ".png", tex.EncodeToPNG()); Destroy(tex); cam.targetTexture = old; foreach (Canvas c in was) c.renderMode = RenderMode.ScreenSpaceOverlay; rt.Release();
    }
    void Close(string file, Vector3 from, float fov = 42f)
    {
        Camera cam = Camera.main; var brain = cam.GetComponent<Unity.Cinemachine.CinemachineBrain>(); brain.enabled = false; Vector3 p = cam.transform.position; Quaternion q = cam.transform.rotation; float f = cam.fieldOfView; Vector3 c = BoatController.Instance.transform.position + new Vector3(0, .6f, from.z < 0 ? -1.2f : -.4f);
        cam.transform.position = c + from; cam.transform.LookAt(c); cam.fieldOfView = fov; Snap(file, false); cam.transform.SetPositionAndRotation(p, q); cam.fieldOfView = f; brain.enabled = true;
    }
    void Clear() { foreach (DriftingObject o in DriftingObject.Active.ToList()) if (o is Obstacle && Mathf.Abs(o.transform.position.z - BoatController.Instance.transform.position.z) < 25f) o.gameObject.SetActive(false); }
    IEnumerator Wait(int n) { for (int i = 0; i < n; i++) { if (GameManager.Instance != null && GameManager.Instance.IsPlaying) Clear(); yield return null; } }
    IEnumerator Go()
    {
        yield return Wait(40); BoatSkins.DebugSetAllOwned(true); { int form = int.Parse(Environment.GetEnvironmentVariable("FORM") ?? "1"); SkinForms.DebugSetForm(BoatSkins.Find("nightblade"), form); Log("form " + SkinForms.Look(BoatSkins.Find("nightblade"))); } BoatSkins.Equip(BoatSkins.Find("nightblade")); yield return Wait(10);
        var hv = FindFirstObjectByType<HarbourView>(FindObjectsInactive.Include); Log("harbour " + (hv != null)); if (hv != null) { foreach (var m in typeof(HarbourView).GetMethods(F).Where(m => m.DeclaringType == typeof(HarbourView) && (m.Name.Contains("Open") || m.Name.Contains("Show") || m.Name.Contains("Tab")))) Log("  " + m); }
        hv.Open(); yield return Wait(20); typeof(HarbourView).GetMethod("DebugTab", F).Invoke(hv, new object[] { 3 }); yield return Wait(45); Snap("yard0", true); yield return Wait(8); for (int i = 1; i < (Environment.GetEnvironmentVariable("CLIP") == "1" ? 0 : 12); i++) { yield return Wait(12); Snap("yard" + i, true); }
        GameManager.Instance.StartRun(); yield return Wait(5); LevelSystem.Instance.enabled = false; if (ActivityDirector.Instance != null) ActivityDirector.Instance.enabled = false; if (SeaEventDirector.Instance != null) SeaEventDirector.Instance.enabled = false; EncounterDirector.Instance.enabled = false; yield return Wait(330);
        BoatController b = BoatController.Instance; Snap("sail", true); Close("idle_rear", new Vector3(3.6f, 3.4f, -5.6f)); Close("idle_right", new Vector3(6.5f, 1.8f, 2f)); Close("idle_left", new Vector3(-6.5f, 1.8f, 2f));
        if (Environment.GetEnvironmentVariable("MODE") == "bt")
        {   // hunters attack; a bot that reacts late steers off. Counts hits and checks the slow motion.
            EncounterDirector.Instance.enabled = true; VoyageDirector.Instance.DebugJumpToZone(3); yield return Wait(200); int hits = 0, warned = 0, begun = 0, shots = 0; float real = 0f, since = -1f, lastWarn = -9f, x0 = 0f, min = 1f, on = 0f, gx = 0f; bool was = false; string log = "";
            GameManager.Instance.lightMeter.OnDamaged += a => { hits++; }; Log("dash recharge " + b.DashCooldown + " near-miss light " + RunModifiers.NearMissLight);
            int look = 0; while (real < 150f && Time.realtimeSinceStartup - born < 45f && begun < 4)
            {
                yield return null; float dt = 1f / 30f; real += dt; if (GameManager.Instance.State == GameState.LevelUp && CardPickView.Instance.IsOpen && look++ > 40) { look = 0; typeof(CardPickView).GetMethod("Choose", F).Invoke(CardPickView.Instance, new object[] { 0 }); }
                if (!GameManager.Instance.IsPlaying) continue; if (EncounterDirector.Instance != null && (int)(real / 12f) != (int)((real - dt) / 12f)) EncounterDirector.Instance.DebugStart((int)(real / 12f) % 2 == 0 ? EncounterKind.OrcaHunt : EncounterKind.DolphinPod);
                bool danger = AttackDirector.Instance.SecondsToStrike < 5f; if (danger) { if (real - lastWarn > 1f) { warned++; since = real; } lastWarn = real; }
                float side = b.transform.position.x > 0f ? -1f : 1f; if (since >= 0f && real - since > .55f) { if (gx == 0f) gx = side; TouchControls.Move = new Vector2(gx, 0f); if (real - since > 1.3f) { since = -1f; gx = 0f; TouchControls.Move = Vector2.zero; } }
                bool act = BulletTime.Active; if (act && !was) { begun++; on = real; x0 = b.transform.position.x; min = 1f; } if (act) { min = Mathf.Min(min, Time.timeScale); if (real - on > .9f && real - on < .94f) { Snap("bt" + shots, true); Close("btclose" + shots++, new Vector3(3.6f, 3.4f, -5.6f), 60f); } }
                if (!act && was && begun <= 4) Log("bullet time " + (real - on).ToString("F2") + " s, slowest " + min.ToString("F2") + ", moved " + Mathf.Abs(b.transform.position.x - x0).ToString("F1") + " m sideways, speed now " + Time.timeScale.ToString("F2")); was = act;
            }
            TouchControls.Move = Vector2.zero; Log("in " + real.ToString("F0") + " s: warned " + warned + ", hits " + hits + ", bullet times " + begun); Log("DONE errors " + errors); EditorApplication.ExitPlaymode(); yield break;
        }
        if (Environment.GetEnvironmentVariable("MODE") == "edge")
        {
            var G = GameManager.Instance; Ability A() { return ((System.Collections.IEnumerable)typeof(AbilitySystem).GetField("abilities", F).GetValue(AbilitySystem.Instance)).Cast<Ability>().First(q => q.Id == "bullet_time"); }
            void Fire() { typeof(BulletTime).GetMethod("Begin", F).Invoke(A(), new object[] { BoatController.Instance }); } void Ck(string n, bool ok) { Log((ok ? "ok   " : "FAIL ") + n); }
            float[] far = new float[2]; for (int k = 0; k < 2; k++) { while (b.DashCooldown01 < 1f) yield return Wait(1); if (k == 1) { Fire(); yield return Wait(8); } TouchControls.Move = Vector2.zero; float z0 = 0f, x0 = b.transform.position.x; TouchControls.Move = new Vector2(x0 > 0 ? -1f : 1f, 0f); TouchControls.DashFrame = Time.frameCount + 1; yield return Wait(2); TouchControls.Move = Vector2.zero; int n = 0; while (b.IsDashing && n++ < 60) yield return Wait(1); far[k] = Mathf.Abs(b.transform.position.x - x0); Log("dash " + (k == 0 ? "normal " : "in bullet time ") + far[k].ToString("F2") + " m, " + n + " frames, active " + BulletTime.Active); z0 = 0; yield return Wait(60); }
            Ck("dash goes about as far", Mathf.Abs(far[0] - far[1]) < far[0] * .25f);
            Ck("over: speed back to 1", !BulletTime.Active && Time.timeScale == 1f);
            Fire(); yield return Wait(10); float before = Time.timeScale; G.Pause(); yield return Wait(30); Ck("paused: stopped", Time.timeScale == 0f); G.Resume(); yield return Wait(3); Ck("resumed: slow again (" + before.ToString("F2") + " -> " + Time.timeScale.ToString("F2") + ")", BulletTime.Active && Time.timeScale < .5f); yield return Wait(60); Ck("then ends", !BulletTime.Active && Time.timeScale == 1f);
            Fire(); yield return Wait(10); G.BeginLevelUp(); yield return Wait(20); Ck("level-up: stopped", Time.timeScale == 0f); G.EndLevelUp(); yield return Wait(90); Ck("after level-up ends", !BulletTime.Active && Time.timeScale == 1f);
            TouchControls.Move = new Vector2(0f, -1f); yield return Wait(14); Close("brake", new Vector3(3.6f, 3.4f, -5.6f)); TouchControls.Move = Vector2.zero;
var skin = BoatSkins.Find("nightblade"); var tamper = typeof(RunGuard).GetProperty("Practice", F); SaveVault.SetInt("ST_FormQuest_nightblade_needle", 98); SaveVault.SetInt("ST_FormQuest_nightblade_frame", 0); try { tamper.SetValue(null, false); } catch (Exception e) { Log("practice: " + e.Message); } Log("counts " + RunGuard.Counts + ", form " + SkinForms.Earned(skin)); var ev = (Action<int>)typeof(NearMissDetector).GetField("OnNearMiss", F).GetValue(null); ev(150); ev(150); Ck("two near misses finish the first quest", SaveVault.GetInt("ST_FormQuest_nightblade_needle", 0) == 100); Fire(); yield return Wait(70); Ck("a clean bullet time counts: " + SaveVault.GetInt("ST_FormQuest_nightblade_frame", 0), SaveVault.GetInt("ST_FormQuest_nightblade_frame", 0) == 1); Log("epilogue: " + typeof(SkinForms).GetProperties(F).Where(q => q.PropertyType == typeof(string)).Select(q => (string)q.GetValue(null)).FirstOrDefault()); yield return Wait(5); Snap("quest", true);
            Fire(); yield return Wait(10); G.lightMeter.Add(-9999f); yield return Wait(5); Log("state " + G.State + " scale " + Time.timeScale); G.SetState(GameState.GameOver); yield return Wait(20); Ck("game over: not active", !BulletTime.Active); 
            G.Restart(); yield return Wait(60); G = GameManager.Instance; if (!G.IsPlaying) { G.StartRun(); yield return Wait(30); } Ck("new run: speed 1, not active", !BulletTime.Active && Time.timeScale == 1f); 
            Log("DONE errors " + errors); EditorApplication.ExitPlaymode(); yield break;
        }
        if (Environment.GetEnvironmentVariable("CLIP") == "1")
        {   // power-up, a turn each way, a forward dash, a sideways dash, from a chasing camera
            Camera cam = Camera.main; cam.GetComponent<Unity.Cinemachine.CinemachineBrain>().enabled = false; cam.fieldOfView = 46f; Vector3 look = b.transform.position; var v = b.GetComponentInChildren<VesselFx>(); var vel = typeof(BoatController).GetField("velocity", F); var parts = new[] { "Wing R", "Wing L", "Fin R", "Fin L", "Blade R", "Blade L", "Flap R", "Flap L" }.Select(n => v.transform.Find(n)).Where(p => p != null).ToArray(); Log("moving parts " + parts.Length);
            Vector3 home = v.transform.localPosition; float top = 0f, maxAng = 0f; typeof(VesselFx).GetMethod("PowerUp", F).Invoke(v, null);
            for (int i = 0; i < 200; i++)
            {
                if (i >= 50 && i < 84) { var q = (Vector3)vel.GetValue(b); q.x = i < 67 ? 8f : -8f; vel.SetValue(b, q); }
                if (i == 94) TouchControls.DashFrame = Time.frameCount + 1; if (i == 146) typeof(VesselFx).GetMethod("StartDash", F).Invoke(v, new object[] { Vector3.right });
                Clear(); yield return null; foreach (var p in parts) maxAng = Mathf.Max(maxAng, Quaternion.Angle(p.localRotation, Quaternion.identity)); top = Mathf.Max(top, v.transform.localPosition.y - home.y);
                look = Vector3.Lerp(look, b.transform.position, .35f); Vector3 c = look + new Vector3(0, .6f, -1.6f); cam.transform.position = c + Quaternion.Euler(0, i * .12f, 0) * new Vector3(4.2f, 3.3f, -6.8f); cam.transform.LookAt(c); if (i % 2 == 0) Snap("clip" + (i / 2).ToString("000"), false);
            }
            Log("largest part swing " + maxAng.ToString("F0") + " deg, hop " + (top * v.transform.parent.lossyScale.y).ToString("F2") + " m; at the end off rest by " + ((v.transform.localPosition - home).magnitude).ToString("F3") + ", turn " + Quaternion.Angle(v.transform.localRotation, Quaternion.identity).ToString("F1"));
            Log("DONE clip errors " + errors); EditorApplication.ExitPlaymode(); yield break;
        }
        for (int k = 0; k < 2; k++)
        {
            if (k == 1) { typeof(StarlitInput).GetFields(F); } TouchControls.DashFrame = Time.frameCount + 1; float t0 = Time.time; bool saw = false; float off = 0f, up = -90f, raw = -90f;
            for (int i = 0; i < 32; i++) { Clear(); yield return null; saw |= b.IsDashing; { var v = b.GetComponentInChildren<VesselFx>().transform; var fl = v.GetComponentsInChildren<Transform>().First(t => t.name == "FX Jet Flame"); off = Mathf.Max(off, Vector3.Angle(v.forward, fl.forward)); if (i > 1 && i < 13) up = Mathf.Max(up, Mathf.Asin(v.forward.y) * Mathf.Rad2Deg); raw = Mathf.Max(raw, Mathf.Asin(v.parent.forward.y) * Mathf.Rad2Deg); } if (k == 0 && (i == 3 || i == 6 || i == 11 || i == 17 || i == 24)) { Close("dash" + i, new Vector3(3.9f, 3.6f, -6.4f), 50f); Close("dashside" + i, new Vector3(-8.5f, 1.8f, -2.5f), 56f); } if (k == 1 && (i == 4 || i == 9 || i == 15)) Snap("dashgame" + i, true); }
            Log("plume off the hull line by at most " + off.ToString("F2") + " deg, hull nose-up at most " + up.ToString("F1") + " (boat " + raw.ToString("F1") + ")"); Log("dashed " + saw + " dir " + b.DashDirection); yield return Wait(110);
        }
        var fx = b.GetComponentInChildren<VesselFx>(); Log("at rest after dash: turn " + Quaternion.Angle(fx.transform.localRotation, Quaternion.identity).ToString("F2"));
        fx.GetType().GetMethod("StartDash", F).Invoke(fx, new object[] { Vector3.right }); for (int i = 0; i < 14; i++) { yield return null; if (i == 9) { Close("sidedash", new Vector3(3.9f, 4.6f, -6.4f), 50f); Snap("sidegame", false); } }
        VoyageDirector.Instance.DebugJumpToZone(5); yield return Wait(200); for (int i = 0; i < 3; i++) { yield return Wait(25); Close("storm" + i, new Vector3(-5f, 2.6f, -5f)); }
        int mats = Resources.FindObjectsOfTypeAll<Material>().Count(m => m.name.StartsWith("Jet Flame") || m.name.StartsWith("Night Blade (neon)")); for (int i = 0; i < 4; i++) { BoatSkins.Equip(BoatSkins.Find("wayfarer")); yield return Wait(3); BoatSkins.Equip(BoatSkins.Find("nightblade")); yield return Wait(3); }
        Log("materials before/after swapping skins 4 times: " + mats + "/" + Resources.FindObjectsOfTypeAll<Material>().Count(m => m.name.StartsWith("Jet Flame") || m.name.StartsWith("Night Blade (neon)")));
        Log("DONE errors " + errors); EditorApplication.ExitPlaymode();
    }
}
