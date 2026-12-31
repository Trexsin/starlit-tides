// TouchControls: the on-screen controls for phones and tablets.
//
// Laid out the way touch action games usually are: movement under the left thumb, actions
// in the right thumb's arc, the pause button up top, everything inside the safe area.
//
//   Left half      DRAG TO STEER (default): a steering slider appears where the thumb lands;
//                  sliding left / right steers, about 50 pt for a full turn. It follows a
//                  thumb that slides past its end, so turning back is instant. With
//                  auto-accelerate off it becomes a round stick (up / down = faster / slower).
//                  Or ARROW BUTTONS (Settings): left / right, anywhere on the half counts as
//                  the nearer one.
//   Right half     Active abilities: a button each above DASH, with the card's picture and its
//                  recharge; it turns gold when casting now would catch a hunter.
//                  DASH: the big button (with its recharge ring); any other tap on this half
//                  dashes too, as the finger lifts, because a swipe there turns the view round
//                  the ship (OrbitCamera; with "Look around" off it dashes at once). SLOW: hold the smaller button beside it to ease off. With arrow
//                  buttons and auto-accelerate off, a FAST button sits above it.
//   Top right      pause.
//
// Controls sit dim and brighten under a thumb; dash and hits also buzz (Haptics). For the
// first few runs the controls carry short labels. Any tap skips the intro.
//
// Phones are wider than 16:9, so every UI canvas is sized by the screen's height there
// (FitCanvases): the screens were laid out in a 1920 x 1080 box, and that box then fits.
// Only made on mobile (RunSystems adds it); StarlitInput reads Move / DashFrame / PauseFrame /
// TapFrame from here, so nothing else needs to know about touches.

using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using TMPro;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace StarlitTides
{
    // Before StarlitInput's readers, so they see this frame's touches.
    [DefaultExecutionOrder(-110)]
    public class TouchControls : MonoBehaviour
    {
        public static TouchControls Instance { get; private set; }

        /// <summary>Steering (x) and throttle (y), each -1..1.</summary>
        public static Vector2 Move;
        /// <summary>Time.frameCount of the last dash tap / pause tap / any tap.</summary>
        public static int DashFrame = -1, PauseFrame = -1, TapFrame = -1;
        /// <summary>The same for the button that lists the skills held (SkillsView).</summary>
        public static int SkillsFrame = -1;
        /// <summary>The same for each active ability's button (RunCards.KeyOf).</summary>
        public static readonly int[] AbilityFrame = { -1, -1, -1, -1, -1, -1 };

        // Canvas units (1080 tall): on an iPhone 16 Pro Max one unit is about 0.4 pt.
        const float Range = 120f;          // thumb travel for a full turn
        const float DeadZone = 0.08f;
        const int HintRuns = 3;            // runs that show the control labels
        static readonly Vector2 SteerRest = new Vector2(270f, 210f);   // from the bottom-left corner

        static readonly Color Glass = new Color(0.02f, 0.03f, 0.09f, 0.42f);

        class Pad
        {
            public RectTransform rect;
            public Image disc, ring;
            public bool held;
            public float glow;
            public Card card;        // ability buttons
            public RawImage art;
            public Image sweep;
        }

        // Ability buttons, from the bottom-right corner: over DASH and the inner buttons.
        static readonly Vector2[] AbilityAt = { new Vector2(-150f, 430f), new Vector2(-318f, 430f), new Vector2(-486f, 475f), new Vector2(-150f, 598f), new Vector2(-318f, 598f), new Vector2(-486f, 643f) };   // (the last: a boat skin's own ability)
        const float AbilitySize = 130f;

        Canvas canvas;
        CanvasGroup group;
        RectTransform canvasRect, steer, steerKnob, pauseButton, skillsButton;
        Image steerTrack, steerRound, knobDisc, dashSweep;
        Pad dash, slow, fast, left, right;
        readonly Pad[] abilities = new Pad[StarlitInput.PowerKey + 1];
        bool cardsDirty = true;
        TextMeshProUGUI[] hintLabels;
        float hintTime;
        bool pendingPause, pendingSkills, arrows, throttle, hints;
        int steerTouch = -1;
        Vector2 steerOrigin;
        int lookTouch = -1;            // the finger that landed on open sea: a tap (dash) or a swipe (look)
        Vector2 lookFrom, lookLast;
        double lookBegan;
        bool looking;
        const float SwipeStart = 26f;  // canvas units before a tap becomes a swipe
        const double TapTime = 0.35;
        float dashFlash, readyPulse, idleFor, shown;
        bool wasReady = true;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        void OnEnable()
        {
            EnhancedTouchSupport.Enable();
            RunCards.OnChanged += MarkDirty;
            cardsDirty = true;
        }

        void MarkDirty() { cardsDirty = true; }

        void OnDisable()
        {
            EnhancedTouchSupport.Disable();
            RunCards.OnChanged -= MarkDirty;
            Release();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Move = Vector2.zero;
        }

        void Update()
        {
            if (canvas == null) Build();

            if (pendingPause) { pendingPause = false; PauseFrame = Time.frameCount; }
            if (pendingSkills) { pendingSkills = false; SkillsFrame = Time.frameCount; }
            foreach (ETouch t in ETouch.activeTouches)
                if (t.began) TapFrame = Time.frameCount;
            if (Time.frameCount % 30 == 0 || Screen.width != fitWidth || Screen.height != fitHeight) FitCanvases();

            GameManager game = GameManager.Instance;
            StarlitInput input = StarlitInput.Instance;
            bool active = game != null && game.State == GameState.Playing && !PhotoMode.IsActive &&
                          input != null && input.gameplayEnabled;
            // Fade in and out rather than pop.
            shown = Mathf.MoveTowards(shown, active ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            group.alpha = shown;
            canvas.enabled = shown > 0.001f;
            if (!active) { Release(); return; }

            SettingsManager settings = SettingsManager.Instance;
            arrows = settings != null && settings.TouchArrows;
            throttle = settings == null || !settings.AutoAccelerate;
            steer.gameObject.SetActive(!arrows);
            steerKnob.gameObject.SetActive(!arrows);
            left.rect.gameObject.SetActive(arrows);
            right.rect.gameObject.SetActive(arrows);
            fast.rect.gameObject.SetActive(arrows && throttle);
            if (steerTrack.gameObject.activeSelf == throttle) steerTrack.gameObject.SetActive(!throttle);
            if (steerRound.gameObject.activeSelf != throttle) steerRound.gameObject.SetActive(throttle);

            if (cardsDirty) RefreshAbilities();
            ReadTouches();
            Animate();
        }

        void ReadTouches()
        {
            left.held = right.held = slow.held = fast.held = dash.held = false;
            foreach (Pad p in abilities) p.held = false;
            bool steering = false;
            Vector2 steerMove = Vector2.zero;
            float divide = (left.rect.localPosition.x + right.rect.localPosition.x) * 0.5f;
            bool lookSeen = false;

            foreach (ETouch t in ETouch.activeTouches)
            {
                Vector2 screen = t.screenPosition;
                if (t.touchId == lookTouch) { lookSeen = true; Look(t, screen); continue; }   // wherever it has got to
                if (RectTransformUtility.RectangleContainsScreenPoint(pauseButton, screen, null) || RectTransformUtility.RectangleContainsScreenPoint(skillsButton, screen, null)) continue;   // the Button takes it
                bool leftHalf = screen.x < Screen.width * 0.5f;
                Vector2 p = ToCanvas(screen);

                if (leftHalf)
                {
                    if (t.ended) { if (t.touchId == steerTouch) steerTouch = -1; continue; }
                    if (arrows) { if (p.x < divide) left.held = true; else right.held = true; continue; }
                    if (steerTouch < 0 && t.began) { steerTouch = t.touchId; steerOrigin = p; }
                    if (t.touchId != steerTouch) continue;
                    steering = true;
                    Vector2 off = p - steerOrigin;
                    if (!throttle) off.y = 0f;
                    if (off.magnitude > Range) { steerOrigin += off - off.normalized * Range; off = off.normalized * Range; }
                    Vector2 v = off / Range;
                    float m = v.magnitude;
                    steerMove = m < DeadZone ? Vector2.zero : v * ((m - DeadZone) / (1f - DeadZone) / m);
                    continue;
                }

                if (t.ended) continue;
                if (Near(slow, p)) { slow.held = true; continue; }
                if (arrows && throttle && Near(fast, p)) { fast.held = true; continue; }
                int cast = System.Array.FindIndex(abilities, a => Near(a, p));
                if (cast >= 0)
                {
                    abilities[cast].held = true;
                    if (t.began) { AbilityFrame[cast] = Time.frameCount; Haptics.Play(Haptics.Kind.Light); }
                    continue;
                }
                if (Near(dash, p)) dash.held = true;
                if (!t.began) continue;
                if (dash.held || lookTouch >= 0 || !OrbitCamera.Enabled) { Dash(); continue; }
                lookTouch = t.touchId;
                lookSeen = true;
                lookFrom = lookLast = screen;
                lookBegan = Time.unscaledTimeAsDouble;
                looking = false;
            }
            if (!steering) steerTouch = -1;
            if (!lookSeen) lookTouch = -1;

            float x = arrows ? (right.held ? 1f : 0f) - (left.held ? 1f : 0f) : steerMove.x;
            float y = arrows ? (fast.held ? 1f : 0f) : steerMove.y;
            if (slow.held) y = -1f;
            Move = new Vector2(x, y);
            if (steering || x != 0f || slow.held || dash.held) idleFor = 0f;
        }

        static void Dash()
        {
            DashFrame = Time.frameCount;
            if (Instance != null) Instance.dashFlash = 1f;
        }

        // The finger on open sea: once it has moved it turns the view; lifted before that, it was a tap.
        void Look(ETouch t, Vector2 screen)
        {
            if (!looking && (ToCanvas(screen) - ToCanvas(lookFrom)).magnitude > SwipeStart) { looking = true; lookLast = screen; }
            if (looking) { OrbitCamera.Swipe(screen - lookLast); lookLast = screen; }
            if (!t.ended) return;
            if (!looking && Time.unscaledTimeAsDouble - lookBegan < TapTime) Dash();
            lookTouch = -1;
        }

        // Inside a button, or just outside it (thumbs land a little off).
        static bool Near(Pad a, Vector2 p)
        {
            if (!a.rect.gameObject.activeInHierarchy) return false;
            Vector2 d = p - (Vector2)a.rect.localPosition;
            float r = a.rect.sizeDelta.x * 0.62f;
            return d.sqrMagnitude < r * r;
        }

        void Release()
        {
            steerTouch = -1;
            lookTouch = -1;
            Move = Vector2.zero;
        }

        RectTransform Space { get { return (RectTransform)steer.parent; } }

        Vector2 ToCanvas(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Space, screen, null, out Vector2 local);
            return local;
        }

        void Animate()
        {
            float dt = Time.unscaledDeltaTime;
            idleFor += dt;

            // Steering: at rest it waits faintly in the corner; under a thumb it lights up.
            bool held = steerTouch >= 0;
            Vector2 rest = new Vector2(-Space.rect.width * 0.5f, -Space.rect.height * 0.5f) + SteerRest;
            Vector2 centre = held ? steerOrigin : rest;
            steer.localPosition = centre;
            steerKnob.localPosition = centre + Move * Range * (held ? 1f : 0f);
            float restAlpha = Mathf.Lerp(0.5f, 0.22f, Mathf.Clamp01((idleFor - 3f) / 2f));
            float a = held ? 1f : restAlpha;
            steerTrack.color = steerRound.color = UiKit.Alpha(Glass, Glass.a * (0.6f + 0.4f * a));
            knobDisc.color = held ? UiKit.Alpha(UiKit.Gold, 0.85f) : Color.Lerp(Glass, UiKit.Alpha(UiKit.Ink, 0.5f), 0.35f + 0.3f * a);

            foreach (Pad p in new[] { slow, fast, left, right })
            {
                p.glow = Mathf.MoveTowards(p.glow, p.held ? 1f : 0f, dt * 12f);
                Light(p, p.glow, false);
            }

            AbilitySystem system = AbilitySystem.Instance;
            foreach (Pad p in abilities)
            {
                if (p.card == null || system == null) continue;
                float left01 = 1f - system.Cooldown01(p.card.id);
                bool charged = system.Usable(p.card.id);
                p.glow = Mathf.MoveTowards(p.glow, p.held ? 1f : 0f, dt * 12f);
                Light(p, p.glow, charged && system.WouldCatch(p.card.id));
                p.sweep.fillAmount = left01;
                p.art.color = charged ? Color.white : new Color(0.6f, 0.65f, 0.78f);
                float early = 1f - system.SinceDenied(p.card.id) / 0.3f;
                if (early > 0f) p.rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 70f) * 8f * early);
                else p.rect.localRotation = Quaternion.identity;
            }

            // Dash: a recharge sweep, a pulse the moment it is ready, a flash when used.
            BoatController boat = BoatController.Instance;
            float charge = boat != null ? boat.DashCooldown01 : 1f;
            bool ready = charge >= 1f;
            if (ready && !wasReady) readyPulse = 1f;
            wasReady = ready;
            readyPulse = Mathf.MoveTowards(readyPulse, 0f, dt * 2.5f);
            dashFlash = Mathf.MoveTowards(dashFlash, 0f, dt * 4f);
            dash.glow = Mathf.Max(dashFlash, readyPulse * 0.6f);
            Light(dash, dash.glow, ready);
            dashSweep.fillAmount = charge;
            dashSweep.color = UiKit.Alpha(ready ? UiKit.Gold : UiKit.Ink, ready ? 0f : 0.55f);
            dash.rect.localScale = Vector3.one * (1f + 0.06f * readyPulse - 0.05f * dashFlash);

            // The labels fade after the first 12 seconds of sailing.
            if (hints)
            {
                hintTime += dt;
                float h = 0.8f * Mathf.Clamp01((14f - hintTime) / 2f);
                foreach (TextMeshProUGUI t in hintLabels) t.alpha = h;
            }
        }

        // One button for each active ability held, in the place of its key.
        void RefreshAbilities()
        {
            cardsDirty = false;
            foreach (Pad p in abilities) p.card = null;
            foreach (Card c in RunCards.HeldIn(CardKind.Ability))
            {
                int key = RunCards.KeyOf(c);
                if (key < 0) continue;
                abilities[key].card = c;
                abilities[key].art.texture = UiKit.CardArt(c);
            }
            Pad own = abilities[StarlitInput.PowerKey];
            own.card = SkinForms.Button != null && SkinForms.Button.active ? SkinForms.Button : null;   // (Wave Ride needs no button)
            if (own.card != null) own.art.texture = UiKit.CardArt(own.card);
            foreach (Pad p in abilities) p.rect.gameObject.SetActive(p.card != null);
        }

        static void Light(Pad p, float glow, bool gold)
        {
            p.disc.color = Color.Lerp(Glass, new Color(0.35f, 0.45f, 0.7f, 0.55f), glow);
            Color edge = gold ? UiKit.Gold : UiKit.Ink;
            p.ring.color = UiKit.Alpha(edge, (gold ? 0.7f : 0.38f) + 0.3f * glow);
            p.rect.localScale = Vector3.one * (1f - 0.05f * glow);
        }

        /// <summary>
        /// Wide screens: every scaled UI canvas fits the 1080-unit height (the screens were laid
        /// out in a 1920 x 1080 box); narrower ones (tablets) fit the width instead.
        /// </summary>
        static void FitCanvases()
        {
            fitWidth = Screen.width;
            fitHeight = Screen.height;
            foreach (CanvasScaler scaler in FindObjectsByType<CanvasScaler>()) Fit(scaler);
        }

        static int fitWidth, fitHeight;   // the screen last fitted to: a foldable changes shape as it opens

        /// <summary>Fits one canvas to a phone's or tablet's screen (does nothing elsewhere). For canvases built on first use.</summary>
        public static void Fit(CanvasScaler scaler)
        {
            if (!Application.isMobilePlatform || scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) return;
            float aspect = Screen.width / (float)Mathf.Max(1, Screen.height);
            float match = aspect >= 16f / 9f - 0.01f ? 1f : 0f;
            if (scaler.matchWidthOrHeight != match) scaler.matchWidthOrHeight = match;
        }

        // ------------------------------------------------------------------ building

        void Build()
        {
            GameObject go = new GameObject("Touch Controls", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 45;   // over the HUD, under the harbour (50) and card picks (60)
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            group = go.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            SafeArea.On(canvas);
            if (HudView.Instance != null) SafeArea.On(HudView.Instance.GetComponent<Canvas>());
            canvasRect = (RectTransform)go.transform;
            Vector2 mid = new Vector2(0.5f, 0.5f), bottomLeft = Vector2.zero, bottomRight = new Vector2(1f, 0f);

            // Drag steering: a capsule track (or a round base when it also sets the speed) and a knob.
            steer = UiKit.Rect("Steer", canvasRect, mid, Vector2.zero, new Vector2(Range * 2f + 120f, 120f));
            UiKit.Image("Shade", steer, UiKit.Glow, new Color(0.01f, 0.02f, 0.06f, 0.3f), mid, Vector2.zero, new Vector2(Range * 2f + 260f, 260f));
            steerTrack = UiKit.Image("Track", steer, UiKit.Pill, Glass, mid, Vector2.zero, new Vector2(Range * 2f + 120f, 120f), true, 0.35f);
            UiKit.Image("Track Edge", steerTrack.rectTransform, UiKit.OutlineThin, UiKit.Alpha(UiKit.Ink, 0.3f), mid, Vector2.zero, new Vector2(Range * 2f + 120f, 120f), true, 0.5f);
            steerRound = UiKit.Image("Round", steer, UiKit.Circle, Glass, mid, Vector2.zero, new Vector2(Range * 2f + 60f, Range * 2f + 60f));
            UiKit.Image("Round Edge", steerRound.rectTransform, UiKit.RingThin, UiKit.Alpha(UiKit.Ink, 0.3f), mid, Vector2.zero, new Vector2(Range * 2f + 60f, Range * 2f + 60f));
            for (int side = -1; side <= 1; side += 2)
                Chevron(steer, new Vector2(side * (Range + 20f), 0f), 26f, side > 0 ? 0f : 180f, UiKit.Alpha(UiKit.Ink, 0.45f));
            steerKnob = UiKit.Rect("Knob", canvasRect, mid, Vector2.zero, new Vector2(104f, 104f));
            UiKit.Image("Glow", steerKnob, UiKit.Glow, UiKit.Alpha(UiKit.Ink, 0.2f), mid, Vector2.zero, new Vector2(190f, 190f));
            knobDisc = UiKit.Image("Disc", steerKnob, UiKit.Circle, UiKit.Ink, mid, Vector2.zero, new Vector2(104f, 104f));

            // Arrow buttons (Settings > Arrow buttons).
            left = MakePad("Left", bottomLeft, new Vector2(165f, 180f), 190f);
            Chevron(left.rect, Vector2.zero, 40f, 180f, UiKit.Alpha(UiKit.Ink, 0.9f));
            right = MakePad("Right", bottomLeft, new Vector2(400f, 180f), 190f);
            Chevron(right.rect, Vector2.zero, 40f, 0f, UiKit.Alpha(UiKit.Ink, 0.9f));

            // The right thumb's arc: DASH in the corner, SLOW inside it, FAST above SLOW.
            dash = MakePad("Dash", bottomRight, new Vector2(-195f, 195f), 210f);
            dashSweep = UiKit.Image("Recharge", dash.rect, UiKit.RingMid, Color.clear, mid, Vector2.zero, new Vector2(210f, 210f));
            dashSweep.type = Image.Type.Filled;
            dashSweep.fillMethod = Image.FillMethod.Radial360;
            dashSweep.fillOrigin = (int)Image.Origin360.Top;
            dashSweep.fillClockwise = true;
            Chevron(dash.rect, new Vector2(0f, -14f), 40f, 90f, UiKit.Alpha(UiKit.Ink, 0.95f));
            Chevron(dash.rect, new Vector2(0f, 14f), 40f, 90f, UiKit.Alpha(UiKit.Ink, 0.95f));
            slow = MakePad("Slow", bottomRight, new Vector2(-445f, 120f), 150f);
            Chevron(slow.rect, new Vector2(0f, 9f), 30f, -90f, UiKit.Alpha(UiKit.Ink, 0.85f));
            Chevron(slow.rect, new Vector2(0f, -9f), 30f, -90f, UiKit.Alpha(UiKit.Ink, 0.85f));
            fast = MakePad("Fast", bottomRight, new Vector2(-445f, 300f), 150f);
            Chevron(fast.rect, Vector2.zero, 30f, 90f, UiKit.Alpha(UiKit.Ink, 0.85f));

            for (int i = 0; i < abilities.Length; i++)
            {
                Pad p = abilities[i] = MakePad("Ability " + (i + 1), bottomRight, AbilityAt[i], AbilitySize);
                float inner = AbilitySize - 10f;
                RectTransform mask = UiKit.Mask("Picture", p.rect, UiKit.Circle, mid, Vector2.zero, new Vector2(inner, inner));
                p.art = UiKit.Raw("Art", mask, null, mid, Vector2.zero, new Vector2(inner, inner));
                p.art.uvRect = UiKit.IconCrop;
                p.sweep = UiKit.Image("Recharge", mask, UiKit.Circle, new Color(0.01f, 0.015f, 0.05f, 0.72f), mid, Vector2.zero, new Vector2(inner, inner));
                p.sweep.type = Image.Type.Filled;
                p.sweep.fillMethod = Image.FillMethod.Radial360;
                p.sweep.fillOrigin = (int)Image.Origin360.Top;
                p.sweep.fillClockwise = false;
                p.ring.transform.SetAsLastSibling();
                p.rect.gameObject.SetActive(false);
            }

            // Labels for the first few runs.
            int runs = PlayerPrefs.GetInt("ST_TouchHintRuns", 0);
            hints = runs < HintRuns;
            PlayerPrefs.SetInt("ST_TouchHintRuns", runs + 1);
            hintLabels = new[]
            {
                Label("Steer Hint", bottomLeft, SteerRest + new Vector2(0f, -100f), "DRAG TO STEER"),
                Label("Dash Hint", bottomRight, new Vector2(-195f, 62f), "DASH"),
                Label("Slow Hint", bottomRight, new Vector2(-445f, 25f), "SLOW"),
            };
            foreach (TextMeshProUGUI t in hintLabels) t.gameObject.SetActive(hints);

            // Pause: up top, out of the way of both thumbs.
            Vector2 topRight = new Vector2(1f, 1f);
            pauseButton = RoundButton("Pause", new Vector2(-HudSkin.Margin, -205f), () => pendingPause = true);
            UiKit.Image("Bar L", pauseButton, UiKit.Pill, UiKit.Alpha(UiKit.Ink, 0.9f), mid, new Vector2(-10f, 0f), new Vector2(11f, 34f), true, 3f);
            UiKit.Image("Bar R", pauseButton, UiKit.Pill, UiKit.Alpha(UiKit.Ink, 0.9f), mid, new Vector2(10f, 0f), new Vector2(11f, 34f), true, 3f);
            // The skills held, beside it: two little cards.
            skillsButton = RoundButton("Skills", new Vector2(-HudSkin.Margin - 112f, -205f), () => pendingSkills = true);
            SkillsIcon(skillsButton, 1f, new Color(0.05f, 0.08f, 0.16f, 1f));
            FitCanvases();
        }

        // A glass disc hung from the top right corner.
        RectTransform RoundButton(string name, Vector2 position, System.Action press)
        {
            Vector2 mid = new Vector2(0.5f, 0.5f), size = new Vector2(96f, 96f);
            RectTransform rt = UiKit.Rect(name, canvasRect, new Vector2(1f, 1f), position, size);
            Image disc = UiKit.Image("Disc", rt, UiKit.Circle, Glass, mid, Vector2.zero, size);
            disc.raycastTarget = true;
            UiKit.Image("Ring", rt, UiKit.RingThin, UiKit.Alpha(UiKit.Ink, 0.45f), mid, Vector2.zero, size);
            Button button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = disc;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => { press(); Haptics.Play(Haptics.Kind.Tick); });
            return rt;
        }

        /// <summary>The skills list's sign: two cards, one behind the other (here and on the ability bar).</summary>
        public static void SkillsIcon(Transform parent, float scale, Color dark)
        {
            Vector2 mid = new Vector2(0.5f, 0.5f), card = new Vector2(27f, 38f) * scale;
            for (int i = 0; i < 2; i++)
            {
                RectTransform rt = UiKit.Rect("Card " + i, parent, mid, new Vector2(i == 0 ? -7f : 7f, i == 0 ? 2f : -2f) * scale, card);
                rt.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 14f : -8f);
                UiKit.Image("Gap", rt, UiKit.RoundedSmall, dark, mid, Vector2.zero, card + Vector2.one * 6f * scale, true, 2.4f / scale);
                UiKit.Image("Face", rt, UiKit.RoundedSmall, UiKit.Alpha(UiKit.Ink, i == 0 ? 0.55f : 0.95f), mid, Vector2.zero, card, true, 2.6f / scale);
                if (i == 1) UiKit.Image("Star", rt, UiKit.Sparkle, dark, mid, Vector2.zero, new Vector2(24f, 24f) * scale);
            }
        }

        Pad MakePad(string name, Vector2 anchor, Vector2 position, float size)
        {
            Vector2 mid = new Vector2(0.5f, 0.5f);
            Pad p = new Pad();
            p.rect = UiKit.Rect(name, canvasRect, anchor, position, new Vector2(size, size));
            p.rect.pivot = mid;
            UiKit.Image("Shade", p.rect, UiKit.Glow, new Color(0.01f, 0.02f, 0.06f, 0.35f), mid, Vector2.zero, new Vector2(size * 1.5f, size * 1.5f));
            p.disc = UiKit.Image("Disc", p.rect, UiKit.Circle, Glass, mid, Vector2.zero, new Vector2(size, size));
            p.ring = UiKit.Image("Ring", p.rect, UiKit.RingThin, UiKit.Alpha(UiKit.Ink, 0.4f), mid, Vector2.zero, new Vector2(size, size));
            return p;
        }

        // A chevron of two round-ended strokes; angle 0 points right.
        static void Chevron(RectTransform parent, Vector2 at, float size, float angle, Color color)
        {
            Vector2 mid = new Vector2(0.5f, 0.5f);
            RectTransform c = UiKit.Rect("Chevron", parent, mid, at, Vector2.zero);
            c.localEulerAngles = new Vector3(0f, 0f, angle);
            float s = size / 40f;
            UiKit.Image("Upper", c, UiKit.Pill, color, mid, new Vector2(0f, 10f) * s, new Vector2(34f, 10f) * s, true, 3f).rectTransform.localEulerAngles = new Vector3(0f, 0f, -45f);
            UiKit.Image("Lower", c, UiKit.Pill, color, mid, new Vector2(0f, -10f) * s, new Vector2(34f, 10f) * s, true, 3f).rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
        }

        TextMeshProUGUI Label(string name, Vector2 anchor, Vector2 position, string text)
        {
            TextMeshProUGUI t = UiKit.Text(name, canvasRect, text, true, 20, UiKit.Alpha(UiKit.Ink, 0.75f), TextAlignmentOptions.Center, anchor, position, new Vector2(300f, 34f), 4f);
            t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            UiKit.Shadow(t);
            return t;
        }
    }
}
