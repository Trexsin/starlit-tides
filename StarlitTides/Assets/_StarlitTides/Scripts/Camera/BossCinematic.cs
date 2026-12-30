// BossCinematic: the quick film that introduces a boss (about four seconds, skippable).
//
// Every boss has several takes of its own (BossEntrances.cs): in each one the boss does something
// different and the camera films it differently. This class is the film crew they share:
//
//   which take     a shuffle bag per boss, remembered between runs, so a boss shows all its takes
//                  before one comes back and never the same one twice in a row. Most takes can also
//                  be filmed from the left or from the right (Side), picked each time.
//   the camera     its own Cinemachine camera, placed by the take every frame (Look, Down), with a
//                  little hand-held sway and Shake. It cuts in through a blink of black, and at the
//                  end either glides back to the sailing view or, if it was looking the other way,
//                  cuts back through black.
//   the screen     cinema bars, the boss's name (Title), the HUD out of the way
//   the boat       can't steer and can't be hit, the light doesn't drain and nothing spawns
//                  (GameManager.InGracePeriod), and the rocks already out are cleared at the cut.
//
// Dash / Enter / a tap skips it. The boss's own code never waits on real time, so pausing, a photo
// or a card pick just hold the film where it is.
//
// None of this draws from GameRandom: a film must not change the sea a seed gives.

using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

namespace StarlitTides
{
    public class BossCinematic : MonoBehaviour
    {
        public static BossCinematic Instance { get; private set; }
        /// <summary>A boss is being introduced: no steering, no drain, no spawns.</summary>
        public static bool Playing { get; private set; }
        /// <summary>The boat can't be hit: during the film and a moment after you have the helm again.</summary>
        public static bool Safe { get { return Playing || Time.time < safeUntil; } }
        static float safeUntil = -1f;

        /// <summary>Tests: plays this take (and side) instead of drawing one. -1 = draw as usual.</summary>
        public static int ForceTake = -1;
        public static float ForceSide;

        const float DipIn = 0.16f, DipHold = 0.06f, DipOut = 0.28f, SafeAfter = 1.4f;
        const float GlideMin = 1.1f, GlideMax = 2.2f, GlideSpeed = 22f;   // the way back takes longer from further off: never a lurch
        const float BarHeight = 118f;      // of 1080
        const float CutAngle = 78f;        // looking further than this from the sailing view: cut back, don't swing round

        /// <summary>-1 or +1: which side this take is filmed from.</summary>
        public float Side { get; private set; }
        /// <summary>0..1, new every time: small differences in how a take is framed.</summary>
        public float Vary { get; private set; }
        /// <summary>Set by a take that has to end on a cut, whatever way it looks.</summary>
        public bool CutBack { get; set; }

        CinemachineCamera cam;
        CinemachineBlendDefinition blend;
        CinemachineCore.GetBlendOverrideDelegate chained;
        Canvas canvas;
        Image black;
        RectTransform top, bottom, titleRoot, titleLine;
        TextMeshProUGUI title, skip;
        CanvasGroup hudGroup, titleGroup;
        float bars, blackness, titleClock = -1f, hudShown = 1f, shake, slow = 1f, filmClock;
        int titleSide;
        Color tint = Color.white;
        bool slowed;
        float glide = GlideMin;
        Vector3 aim;
        bool aimSet;
        readonly System.Random random = new System.Random();
        readonly HashSet<DriftingObject> cleared = new HashSet<DriftingObject>();
        readonly List<Renderer> hidden = new List<Renderer>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Playing = false; safeUntil = -1f; ForceTake = -1; ForceSide = 0f; }

        void Awake() { Instance = this; }

        void OnDestroy()
        {
            if (Instance != this) return;
            Abort();
            Instance = null;
            if (CinemachineCore.GetBlendOverride == BlendFor) CinemachineCore.GetBlendOverride = chained;
            if (cam != null) Destroy(cam.gameObject);
        }

        // ------------------------------------------------------------------ the film

        /// <summary>Introduces the boss. Ends once the sailing view is back.</summary>
        public IEnumerator Run(BossDirector d, Boss b)
        {
            if (!Build()) { b.Arrive(d); b.Station(d, true); yield return BossDirector.Pause(2.5f); yield break; }

            Playing = true;
            CutBack = false;
            tint = b.Tint;
            title.text = b.Title.ToUpper();
            titleClock = -1f;
            filmClock = 0f;
            shake = 0f; slow = 1f; aimSet = false;
            SettingsForSkip();

            for (float t = 0f; t < DipIn; t += Step) { blackness = t / DipIn; yield return null; }
            blackness = 1f;
            ClearSea(d);
            b.Arrive(d);
            Side = ForceSide != 0f ? Mathf.Sign(ForceSide) : random.Next(2) == 0 ? -1f : 1f;
            Vary = (float)random.NextDouble();
            int take = ForceTake >= 0 ? ForceTake % b.Takes : Draw(b);

            // The take runs on a small stack of its own (its shots are nested), so a skip can drop it at once.
            var stack = new Stack<IEnumerator>();
            stack.Push(b.Take(take, d, this));
            bool live = false, skipped = false;
            while (stack.Count > 0)
            {
                IEnumerator now = stack.Peek();
                if (!now.MoveNext()) { stack.Pop(); continue; }
                IEnumerator inner = now.Current as IEnumerator;
                if (inner != null) { stack.Push(inner); continue; }
                if (!live)
                {
                    // The first frame is posed: cut to it.
                    live = true;
                    blend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
                    cam.PreviousStateIsValid = false;
                    cam.Priority.Value = 40;
                }
                HideLights();
                filmClock += Step;
                blackness = 1f - Mathf.Clamp01((filmClock - DipHold) / DipOut);
                yield return null;
                if (filmClock > 0.6f && SkipPressed) { skipped = true; break; }
            }
            slow = 1f;

            Camera main = Camera.main;
            bool cut = skipped || CutBack || Vector3.Angle(cam.transform.forward, SailForward) > CutAngle || main == null;
            if (cut)
            {
                for (float t = 0f; t < DipIn; t += Step) { blackness = Mathf.Max(blackness, t / DipIn); yield return null; }
                blackness = 1f;
                blend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
            }
            else
            {
                BoatController boat = BoatController.Instance;
                Vector3 sail = (boat != null ? boat.transform.position : Vector3.zero) + new Vector3(0f, 10.5f, -13f);   // (CameraAspectFit.followOffset)
                glide = Mathf.Clamp(0.8f + Vector3.Distance(cam.transform.position, sail) / GlideSpeed, GlideMin, GlideMax);
                blend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, glide);
            }
            b.Station(d, cut);
            cam.Priority.Value = 0;
            if (cut) yield return null;
            GiveBack();
            if (!cut) safeUntil = Time.time + Mathf.Max(SafeAfter, glide + 0.4f);
            if (cut) for (float t = 0f; t < DipOut; t += Step) { blackness = 1f - t / DipOut; yield return null; }
            blackness = 0f;
            for (float t = 0f; t < (cut ? 0.4f : glide); t += Step) yield return null;
        }

        /// <summary>Stops at once (the run ended, or the boss was called off).</summary>
        public void Abort()
        {
            blackness = 0f;
            if (cam != null) cam.Priority.Value = 0;
            if (Playing) GiveBack();
        }

        // The helm, the HUD and the clock go back to the player.
        void GiveBack()
        {
            Playing = false;
            foreach (Renderer r in hidden) if (r != null) r.forceRenderingOff = false;
            hidden.Clear(); cleared.Clear();
            slow = 1f;
            titleClock = -1f;
            if (slowed) { slowed = false; TimeEffects.Clear(TimeEffect.Cinematic); }
            safeUntil = Time.time + SafeAfter;
            GameManager game = GameManager.Instance;
            if (StarlitInput.Instance != null) StarlitInput.Instance.gameplayEnabled = game != null && game.IsPlaying && !PhotoMode.IsActive;
        }

        static bool Held { get { GameManager g = GameManager.Instance; return g == null || !g.IsPlaying || PhotoMode.IsActive; } }
        // Real seconds, but none while paused (so the black and the glide keep their pace in slow motion).
        static float Step { get { return Held ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.05f); } }

        static bool SkipPressed
        {
            get
            {
                StarlitInput input = StarlitInput.Instance;
                return !Held && input != null && input.SkipPressed && !input.PausePressed;
            }
        }

        static Vector3 SailForward { get { return new Vector3(0f, -10f, 24.4f); } }

        // A take this boss hasn't shown lately: the bag empties before anything comes back.
        int Draw(Boss b)
        {
            string key = "ST_BossTakes_" + b.GetType().Name;
            int saved = PlayerPrefs.GetInt(key, 0), used = saved & 0xFFFF, last = (saved >> 16) - 1;
            var left = new List<int>();
            for (int i = 0; i < b.Takes; i++) if ((used & (1 << i)) == 0) left.Add(i);
            if (left.Count == 0)
            {
                used = 0;
                for (int i = 0; i < b.Takes; i++) if (i != last || b.Takes == 1) left.Add(i);
            }
            int take = left[random.Next(left.Count)];
            PlayerPrefs.SetInt(key, (used | (1 << take)) | ((take + 1) << 16));
            return take;
        }

        // Rocks, logs and leftover creatures go while the screen is black: nothing drifts through the shot,
        // and the fight starts on open water.
        static void ClearSea(BossDirector d)
        {
            if (EncounterDirector.Instance != null) EncounterDirector.Instance.GiveWay();
            if (DifficultyManager.Instance != null) DifficultyManager.Instance.FillerScale = d.bossFiller;
            var gone = new List<DriftingObject>();
            foreach (DriftingObject o in DriftingObject.Active)
                if (o is Obstacle && !(o is BossBody)) gone.Add(o);
            foreach (DriftingObject o in gone) if (o != null) o.Despawn();
        }

        // Orbs, stars, channel buoys and an activity's beacon glow, and right in front of a low lens they white out
        // the picture. They stay where they are and keep drifting, only unseen until the sailing view is back.
        void HideLights()
        {
            foreach (DriftingObject o in DriftingObject.Active)
                if ((o is Orb || o is LaneMarker) && cleared.Add(o)) Hide(o);
            if (hidden.Count > 0 && Time.frameCount % 10 != 0) return;
            if (ActivityDirector.Instance != null) Hide(ActivityDirector.Instance);
        }

        void Hide(Component c)
        {
            foreach (Renderer r in c.GetComponentsInChildren<Renderer>(true))
                if (!r.forceRenderingOff) { r.forceRenderingOff = true; hidden.Add(r); }
        }

        // ------------------------------------------------------------------ for the takes

        /// <summary>One shot: 'frame' is called every frame with 0..1 over 'seconds' of game time.</summary>
        public IEnumerator Shot(float seconds, Action<float> frame)
        {
            float t = 0f;
            while (true)
            {
                frame(Mathf.Clamp01(t / seconds));
                yield return null;
                if (t >= seconds) yield break;
                t += Time.deltaTime;
            }
        }

        /// <summary>Films 'target' from 'eye' (kept above the water).</summary>
        public void Look(Vector3 eye, Vector3 target, float fov, float roll = 0f)
        {
            eye.y = Mathf.Max(eye.y, BossDirector.Water(eye) + 0.55f);
            Vector3 to = target - eye;
            if (to.sqrMagnitude < 0.01f) to = Vector3.forward;
            Place(eye, Quaternion.LookRotation(to, Vector3.up) * Quaternion.Euler(0f, 0f, roll), fov);
        }

        /// <summary>As Look, but the camera operator follows the target with a lag ('sharpness': about 3 loose, 12 tight).</summary>
        public void Follow(Vector3 eye, Vector3 target, float sharpness, float fov, float roll = 0f)
        {
            if (!aimSet) { aim = target; aimSet = true; }
            aim = Vector3.Lerp(aim, target, 1f - Mathf.Exp(-sharpness * Time.deltaTime));
            Look(eye, aim, fov, roll);
        }

        /// <summary>Films from 'eye' at a pitch (90 = straight down) and heading: for shots from above.</summary>
        public void Down(Vector3 eye, float pitch, float yaw, float fov)
        {
            Place(eye, Quaternion.Euler(pitch, yaw, 0f), fov);
        }

        void Place(Vector3 eye, Quaternion rotation, float fov)
        {
            float t = Time.time;
            shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 1.6f);
            // Hand-held: a slow drift, and a quick rattle when something big lands.
            float sway = 0.35f, rattle = shake * shake * 2.4f;
            Quaternion hand = Quaternion.Euler(
                (Mathf.PerlinNoise(t * 0.7f, 1.3f) - 0.5f) * sway + (Mathf.PerlinNoise(t * 19f, 7.7f) - 0.5f) * rattle,
                (Mathf.PerlinNoise(2.1f, t * 0.6f) - 0.5f) * sway + (Mathf.PerlinNoise(5.5f, t * 17f) - 0.5f) * rattle,
                (Mathf.PerlinNoise(t * 15f, 3.1f) - 0.5f) * rattle * 0.8f);
            cam.transform.SetPositionAndRotation(eye, rotation * hand);
            LensSettings lens = cam.Lens;
            // The takes are framed for 16:9: a wider screen just sees more, a squarer one gets a taller view.
            float aspect = Camera.main != null ? Mathf.Max(0.5f, Camera.main.aspect) : 16f / 9f;
            if (aspect < 16f / 9f) fov = 2f * Mathf.Atan(Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * (16f / 9f) / aspect) * Mathf.Rad2Deg;
            lens.FieldOfView = Mathf.Clamp(fov, 8f, 95f);
            cam.Lens = lens;
        }

        /// <summary>Something big hits the water: the picture rattles (and the phone, through HitFeedback).</summary>
        public void Shake(float amount) { shake = Mathf.Max(shake, amount); }

        /// <summary>Slow motion (1 = normal speed). Holds until changed.</summary>
        public void Slow(float scale) { slow = Mathf.Clamp(scale, 0.1f, 1f); }

        /// <summary>Brings the boss's name in: -1 lower left, 0 lower middle, +1 lower right.</summary>
        public void Title(int side)
        {
            if (titleClock >= 0f) return;
            titleClock = 0f;
            titleSide = side;
        }

        // ------------------------------------------------------------------ the screen

        void Update()
        {
            if (!Playing) return;
            // Resuming from a pause or a photo switches the controls back on: keep them off until the film ends.
            if (StarlitInput.Instance != null) StarlitInput.Instance.gameplayEnabled = false;
            if (Held) return;
            if (slow < 1f) { slowed = true; TimeEffects.Set(TimeEffect.Cinematic, slow); }
            else if (slowed) { slowed = false; TimeEffects.Clear(TimeEffect.Cinematic); }
        }

        void LateUpdate()
        {
            if (canvas == null) return;
            float dt = Step;
            bars = Mathf.MoveTowards(bars, Playing ? 1f : 0f, dt * (Playing ? 5f : 1.8f));
            hudShown = Mathf.MoveTowards(hudShown, Playing ? 0f : 1f, dt * (Playing ? 8f : 2.5f));
            if (hudGroup != null) hudGroup.alpha = hudShown;

            bool on = !Held && (Playing || bars > 0.001f || blackness > 0.001f);
            if (canvas.enabled != on) canvas.enabled = on;
            if (!on) return;

            float slide = Mathf.SmoothStep(0f, 1f, bars);
            top.anchoredPosition = new Vector2(0f, (1f - slide) * (BarHeight + 2f));
            bottom.anchoredPosition = new Vector2(0f, -(1f - slide) * (BarHeight + 2f));
            black.color = new Color(0f, 0f, 0f, Mathf.Clamp01(blackness));
            skip.alpha = Playing ? Mathf.Clamp01((filmClock - 0.6f) / 0.5f) * 0.55f : Mathf.MoveTowards(skip.alpha, 0f, dt * 4f);

            if (Playing && titleClock >= 0f)
            {
                titleClock += dt;
                float x = titleSide * 0.5f + 0.5f;
                titleRoot.anchorMin = titleRoot.anchorMax = new Vector2(x, 0f);
                titleRoot.pivot = new Vector2(x, 0f);
                titleRoot.anchoredPosition = new Vector2(-titleSide * 96f, BarHeight + 44f);
                title.alignment = titleSide < 0 ? TextAlignmentOptions.Left : titleSide > 0 ? TextAlignmentOptions.Right : TextAlignmentOptions.Center;
                titleLine.anchorMin = titleLine.anchorMax = titleLine.pivot = new Vector2(x, 0f);
                float k = UiKit.EaseOut(titleClock / 0.9f);
                titleGroup.alpha = Mathf.Clamp01(titleClock / 0.35f);
                title.characterSpacing = Mathf.Lerp(26f, 9f, k);
                title.color = Color.Lerp(new Color(tint.r, tint.g, tint.b, 1f), Color.white, 0.45f);
                titleLine.sizeDelta = new Vector2(Mathf.Lerp(0f, 420f, k), 2.5f);
            }
            else titleGroup.alpha = Mathf.MoveTowards(titleGroup.alpha, 0f, dt * 4f);
        }

        void SettingsForSkip()
        {
            string key = StarlitInput.DashKeyName;
            skip.text = Application.isMobilePlatform ? "TAP TO SKIP" : string.IsNullOrEmpty(key) ? "" : key + "  SKIP";
        }

        CinemachineBlendDefinition BlendFor(ICinemachineCamera from, ICinemachineCamera to, CinemachineBlendDefinition normal, UnityEngine.Object owner)
        {
            if (cam != null && (ReferenceEquals(from, cam) || ReferenceEquals(to, cam))) return blend;
            return chained != null ? chained(from, to, normal, owner) : normal;
        }

        bool Build()
        {
            if (cam != null && canvas != null) return true;
            HudView hud = HudView.Instance;
            if (hud == null || Camera.main == null || Camera.main.GetComponent<CinemachineBrain>() == null) return false;

            var go = new GameObject("CM Boss Camera");
            cam = go.AddComponent<CinemachineCamera>();
            cam.Priority.Enabled = true;
            cam.Priority.Value = 0;
            LensSettings lens = LensSettings.Default;
            lens.FieldOfView = 48f; lens.NearClipPlane = 0.3f; lens.FarClipPlane = 3000f;
            cam.Lens = lens;
            chained = CinemachineCore.GetBlendOverride;
            CinemachineCore.GetBlendOverride = BlendFor;

            Canvas hudCanvas = hud.GetComponentInParent<Canvas>();
            if (hudCanvas != null)
            {
                hudGroup = hudCanvas.GetComponent<CanvasGroup>();
                if (hudGroup == null) hudGroup = hudCanvas.gameObject.AddComponent<CanvasGroup>();
            }

            var ui = new GameObject("Boss Cinematic", typeof(RectTransform));
            ui.transform.SetParent(transform, false);
            canvas = ui.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 46;   // over the HUD and the touch controls, under the harbour (50) and card picks (60)
            CanvasScaler scaler = ui.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;

            top = Bar("Top Bar", 1f);
            bottom = Bar("Bottom Bar", 0f);

            titleRoot = UiKit.Rect("Name", ui.transform, Vector2.zero, Vector2.zero, new Vector2(1200f, 96f));
            titleGroup = titleRoot.gameObject.AddComponent<CanvasGroup>();
            titleGroup.alpha = 0f;
            title = UiKit.Text("Title", titleRoot, "", true, 66f, Color.white, TextAlignmentOptions.Left, new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(1200f, 84f));
            title.textWrappingMode = TextWrappingModes.NoWrap;
            UiKit.Shadow(title);
            titleLine = UiKit.Image("Line", titleRoot, null, new Color(1f, 0.9f, 0.7f, 0.85f), Vector2.zero, Vector2.zero, new Vector2(0f, 2.5f)).rectTransform;

            skip = UiKit.Text("Skip", bottom, "", false, 20f, UiKit.Ink, TextAlignmentOptions.Right, new Vector2(1f, 0.5f), new Vector2(-96f, 0f), new Vector2(400f, 30f), 4f);
            skip.alpha = 0f;

            RectTransform full = UiKit.Stretch("Black", ui.transform);
            black = full.gameObject.AddComponent<Image>();
            black.color = Color.clear;
            black.raycastTarget = false;
            canvas.enabled = false;
            return true;
        }

        RectTransform Bar(string name, float edge)
        {
            RectTransform rt = UiKit.Rect(name, canvas.transform, new Vector2(0.5f, edge), Vector2.zero, new Vector2(0f, BarHeight));
            rt.anchorMin = new Vector2(0f, edge);
            rt.anchorMax = new Vector2(1f, edge);
            rt.sizeDelta = new Vector2(0f, BarHeight);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;
            return rt;
        }
    }
}
