// LittleStar: the small comet that tells the player what to do, in place of writing across the screen.
//
//   LittleStar.Say(mood, "Sail into that beam!")   it flies out of the boat's lantern and says one short line
//   LittleStar.Lesson(mood, "...")                 the same, for how a thing works: it gives way to anything weightier
//   LittleStar.Gift(colour, "...")                 it holds up what was won
//   LittleStar.Point(place, "...")                 call every frame: while it says that line, its whole body aims at the place
//   LittleStar.Guide(place, "...")                 call every frame: it also stays out for as long as it is asked to
//
// Its colour is the message: gold = go, red = danger, holding an orb = won. Aiming, its body stretches at the
// place, a line of small stars runs there and rings spread on the water. With there: true it waits over
// the place itself and waves the boat in. While it says anything else it does not aim: what it says and where
// it points are always about the same thing.
//
// Every instruction (Go or Danger) is said once and never again, kept between runs: after that the star only
// comes out to point, without a word. News (Happy: a prize, a quest done, a boss calmed) is said each time. Only one line at a time: a weightier one takes over, any other waits its turn briefly.
//
// The pictures are baked by tools/little_star/bake.py into Resources/LittleStar; the tail is drawn here
// (LittleStarTail). It has a canvas of its own, under the warning marks. Added at runtime by RunSystems.

using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlitTides
{
    public class LittleStar : MonoBehaviour
    {
        public enum Mood { Go, Danger, Happy }

        public static LittleStar Instance { get; private set; }

        const float R = 44f;                 // the star's radius on a 1920 x 1080 canvas
        const float Pic = R * 448f / 96f;    // a baked picture's size at that radius
        const int Sparks = 9, Hearts = 3;
        static readonly Color Gold = new Color(1f, 0.78f, 0.38f), Red = new Color(1f, 0.42f, 0.3f), Green = new Color(0.24f, 0.85f, 0.54f);
        static readonly Color Paper = new Color(1f, 0.98f, 0.94f), InkBlue = new Color(0.137f, 0.149f, 0.29f);

        struct Line { public Mood mood; public string text, key; public float seconds, asked; public int weight; public bool gift; public Color tint; }

        Line line, next;
        bool talking, waiting;
        float clock;          // how long the line has been up
        bool counted, known;  // this showing has been counted; the player knew the line before it

        Vector3 place;
        bool there;
        Mood guideMood;
        string about;         // the line the place belongs to
        float pointedAt = -10f, guidedAt = -10f;

        Canvas canvas;
        RectTransform canvasRect, star, bodyRect, faceRect, orb, bubble;
        CanvasGroup group, bubbleGroup;
        Image body, face, glow, orbGlow, orbCore, bubbleBack, bubbleEdge, bubbleTip;
        TextMeshProUGUI words;
        LittleStarTail tail;
        readonly Image[] sparks = new Image[Sparks], sparkGlows = new Image[Sparks], rings = new Image[2], hearts = new Image[Hearts];
        Sprite bodyGo, bodyRest, bodyHot, bodyHotGo, faceGo, faceRest, faceBlink, faceScared, faceHappy, heart;

        Vector2 pos, vel;
        float show, side = 1f, aim = 90f, aimVel, bubbleShow, trailShow;
        string laidOut;
        Vector2 bubbleSize;

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }
        void OnEnable() { GameManager.OnRunStarted += Forget; }
        void OnDisable() { GameManager.OnRunStarted -= Forget; }

        void Forget() { talking = waiting = false; pointedAt = guidedAt = -10f; show = 0f; }

        // ------------------------------------------------------------------ what the game calls

        /// <summary>One short line. weight: 0 a lesson, 1 an event or a boss, 2 act now. key: what counts as "the same line" when it has a number in it.</summary>
        public static void Say(Mood mood, string text, int weight = 1, string key = null)
        {
            if (Instance != null) Instance.Ask(new Line { mood = mood, text = text, key = key ?? text, weight = weight });
        }

        /// <summary>How something works.</summary>
        public static void Lesson(Mood mood, string text)
        {
            Say(mood, text, 0);
        }

        /// <summary>Something was won: it holds it up.</summary>
        public static void Gift(Color tint, string text)
        {
            if (Instance != null) Instance.Ask(new Line { mood = Mood.Happy, text = text, key = text, weight = 1, gift = true, tint = tint });
        }

        /// <summary>The place the line 'about' speaks of. Call it every frame it holds.</summary>
        public static void Point(Vector3 world, string about, Mood mood = Mood.Go, bool there = false)
        {
            if (Instance == null) return;
            Instance.place = world; Instance.about = about; Instance.guideMood = mood; Instance.there = there;
            Instance.pointedAt = Time.unscaledTime;
        }

        /// <summary>As Point, and the star comes out and stays while it is called.</summary>
        public static void Guide(Vector3 world, string about, Mood mood = Mood.Go, bool there = false)
        {
            if (Instance == null) return;
            Point(world, about, mood, there);
            Instance.guidedAt = Time.unscaledTime;
        }

        /// <summary>Is it in the middle of saying something?</summary>
        public static bool Talking { get { return Instance != null && (Instance.Speaking || Instance.waiting); } }
        /// <summary>On screen now (testing).</summary>
        public static bool Out { get { return Instance != null && Instance.show > 0.5f; } }
        public static string Words { get { return Instance != null && Instance.Speaking ? Instance.line.text : ""; } }

        void Ask(Line l)
        {
            if (string.IsNullOrEmpty(l.text)) return;
            GameManager game = GameManager.Instance;
            if (game == null || game.State == GameState.Menu || game.State == GameState.GameOver) return;
            if (talking && line.key == l.key) return;
            if (Known(l) && Speaking) return;   // it has nothing to say: it must not cut a line short
            l.seconds = Mathf.Clamp(1.9f + l.text.Length * 0.06f, 2.6f, 4.8f);
            l.asked = Time.unscaledTime;
            // A line is always up long enough to be read, unless what comes next matters more.
            if (Speaking && l.weight <= line.weight && clock < Mathf.Min(2f, line.seconds))
            {
                if (!waiting || l.weight >= next.weight) { next = l; waiting = true; }
                return;
            }
            Begin(l);
        }

        void Begin(Line l)
        {
            line = l; talking = true; clock = 0f; counted = false;
            known = Known(l);
        }

        // ------------------------------------------------------------------ what the player already knows

        static string KeyOf(string text)
        {
            uint h = 2166136261;
            foreach (char c in text) h = (h ^ c) * 16777619;
            return "ST_Star_" + h.ToString("x8");
        }

        static int Seen(string text) { return PlayerPrefs.GetInt(KeyOf(text), 0); }

        // An instruction that has been given. (News is never old.)
        static bool Known(Line l) { return l.mood != Mood.Happy && Seen(l.key) > 0; }

        // A line is up and it is being said, not only pointed at.
        bool Speaking { get { return talking && !known; } }

        // ------------------------------------------------------------------ every frame

        void LateUpdate()
        {
            GameManager game = GameManager.Instance;
            Camera cam = Camera.main;
            BoatController boat = BoatController.Instance;
            if (game == null || cam == null || boat == null) return;
            if (game.State == GameState.Menu || game.State == GameState.GameOver) Forget();

            float now = Time.unscaledTime, dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            bool free = game.IsPlaying && !PhotoMode.IsActive && !BossCinematic.Playing;
            if (free) Turn(dt, now);

            bool guided = now - guidedAt < 0.25f, pointed = now - pointedAt < 0.25f && (!talking || line.key == about);
            bool want = free && (Speaking || guided || (talking && pointed));   // (an old line brings it out only to point)
            if (!want && show <= 0f) { if (canvas != null && canvas.enabled) canvas.enabled = false; return; }
            if (canvas == null) Build();
            if (!canvas.enabled) canvas.enabled = true;

            Mood mood = talking && !pointed ? line.mood : guideMood;
            Vector2 lantern = ToCanvas(cam.WorldToViewportPoint(boat.transform.position + Vector3.up * 1.6f));
            if (show <= 0f) { pos = lantern; vel = Vector2.up * 600f; aim = 90f; side = lantern.x > 40f ? -1f : 1f; trailShow = 0f; bubbleShow = 0f; }
            show = Mathf.MoveTowards(show, want ? 1f : 0f, dt * (free ? 4f : 9f));

            // Where the place is on screen (a place behind the camera is somewhere below).
            Vector2 half = canvasRect.rect.size * 0.5f, target = Vector2.zero;
            bool hover = false;
            if (pointed)
            {
                Vector3 s = cam.WorldToViewportPoint(place);
                target = ToCanvas(s);
                if (s.z < 1f) { target = new Vector2(-target.x, -half.y); }
                hover = there && s.z > 1f && Mathf.Abs(target.x) < half.x - 80f;
            }

            // Its place: beside the boat, on the side with more room, so the water ahead stays clear.
            if (lantern.x > half.x * 0.22f) side = -1f; else if (lantern.x < -half.x * 0.22f) side = 1f;
            Vector2 goal = want ? lantern + new Vector2(side * 190f, 84f) : lantern;
            if (hover && want) goal = target + new Vector2(0f, R * 2.1f);
            goal.x = Mathf.Clamp(goal.x, -half.x + 110f, half.x - 110f);
            goal.y = Mathf.Clamp(goal.y, -half.y + 130f, half.y * 0.62f);
            pos = Vector2.SmoothDamp(pos, goal, ref vel, 0.2f, 6000f, Mathf.Max(0.0001f, dt));

            Pose(mood, pointed && !hover, target, now, dt);
            Trail(pointed && want, hover, target, lantern, cam, now, dt, half);
            Talk(mood, pointed, now, dt);
            group.alpha = Mathf.SmoothStep(0f, 1f, show);
        }

        void Turn(float dt, float now)
        {
            if (waiting && now - next.asked > 5f) waiting = false;
            if (talking)
            {
                clock += dt;
                if (!counted && clock > 1.2f) { counted = true; PlayerPrefs.SetInt(KeyOf(line.key), Mathf.Min(99, Seen(line.key) + 1)); }
                if (clock >= line.seconds || (waiting && clock > 2f)) talking = false;
            }
            if (!talking && waiting) { waiting = false; Begin(next); }
        }

        // A viewport point on the canvas, from its middle.
        Vector2 ToCanvas(Vector3 view) { return Vector2.Scale(new Vector2(view.x - 0.5f, view.y - 0.5f), canvasRect.rect.size); }

        void Pose(Mood mood, bool aiming, Vector2 target, float now, float dt)
        {
            bool hot = mood == Mood.Danger;
            float bob = Mathf.Sin(now * 4.2f);
            star.anchoredPosition = pos + new Vector2(hot ? Mathf.Sin(now * 36f) * 1.2f : 0f, bob * R * 0.07f);

            // It looks where it is going while it flies, then at the place, or up when there is none.
            bool flying = vel.magnitude > 420f;
            float want = flying ? Mathf.Atan2(vel.y, vel.x) * Mathf.Rad2Deg
                       : aiming ? Mathf.Atan2(target.y - pos.y, target.x - pos.x) * Mathf.Rad2Deg
                       : 90f + (hot ? Mathf.Sin(now * 9f) * 13f : Mathf.Sin(now * 2f) * 7f);
            aim = Mathf.SmoothDampAngle(aim, want, ref aimVel, 0.09f, 2000f, Mathf.Max(0.0001f, dt));
            bool stretched = flying || aiming;
            float jab = stretched ? 1f + 0.05f * Mathf.Max(0f, Mathf.Sin(now * 6f)) : 1f;

            body.sprite = hot ? (stretched ? bodyHotGo : bodyHot) : stretched ? bodyGo : bodyRest;
            bodyRect.localRotation = Quaternion.Euler(0f, 0f, aim - 90f);
            bodyRect.localScale = new Vector3(1f - bob * 0.02f, (1f + bob * 0.02f) * jab, 1f);
            bool blink = Mathf.Repeat(now, 3.1f) < 0.13f;
            face.sprite = hot ? faceScared : mood == Mood.Happy ? faceHappy : blink ? faceBlink : stretched ? faceGo : faceRest;
            float a = aim * Mathf.Deg2Rad;
            faceRect.anchoredPosition = stretched ? new Vector2(Mathf.Cos(a) * R * 0.13f, Mathf.Sin(a) * R * 0.1f) : Vector2.zero;
            faceRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 2.1f) * 2.5f);
            glow.color = UiKit.Alpha(hot ? Red : Gold, 0.5f);
            tail.Set(R, a + Mathf.PI, R * (stretched ? 3.5f : 2.5f), hot, now);

            bool holds = talking && line.gift;
            if (orb.gameObject.activeSelf != holds) orb.gameObject.SetActive(holds);
            if (holds)
            {
                orbGlow.color = UiKit.Alpha(line.tint, 0.85f);
                orbCore.color = Color.Lerp(line.tint, Color.white, 0.25f);
                orb.localScale = Vector3.one * (UiKit.EaseOutBack((clock - 0.2f) / 0.3f) * (1f + 0.05f * Mathf.Sin(now * 4f)));
            }
            for (int i = 0; i < Hearts; i++)
            {
                hearts[i].enabled = holds;
                if (!holds) continue;
                float k = Mathf.Repeat(now * 0.5f + i / (float)Hearts, 1f);
                hearts[i].rectTransform.anchoredPosition = star.anchoredPosition + new Vector2((i - 1) * 46f + Mathf.Sin(now * 3f + i) * 5f, 66f + k * 50f);
                hearts[i].color = new Color(1f, 0.56f, 0.66f, Mathf.Sin(k * Mathf.PI) * 0.9f);
            }
        }

        // The line of small stars to the place, and the rings on the water there.
        void Trail(bool on, bool hover, Vector2 target, Vector2 lantern, Camera cam, float now, float dt, Vector2 half)
        {
            trailShow = Mathf.MoveTowards(trailShow, on ? 1f : 0f, dt * 5f);
            // Hovering over the place, the line runs from the boat up to it.
            float a = aim * Mathf.Deg2Rad;
            Vector2 from = hover ? lantern : pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * R * 2.2f;
            Vector2 to = new Vector2(Mathf.Clamp(target.x, -half.x, half.x), Mathf.Clamp(target.y, -half.y, half.y));
            Vector2 way = to - from;
            Vector2 bend = from + way * 0.5f + new Vector2(-way.y, way.x) * (from.x > to.x ? -0.08f : 0.08f);
            bool line_ = trailShow > 0f && way.magnitude > 70f;
            for (int i = 0; i < Sparks; i++)
            {
                sparks[i].enabled = sparkGlows[i].enabled = line_;
                if (!line_) continue;
                float u = Mathf.Repeat(i / (float)Sparks + now * 0.22f, 1f), v = 1f - u;
                Vector2 p = v * v * from + 2f * u * v * bend + u * u * to;
                float f = Mathf.Min(1f, u * 6f) * Mathf.Min(1f, v * 6f) * trailShow;
                sparks[i].rectTransform.anchoredPosition = sparkGlows[i].rectTransform.anchoredPosition = p;
                float size = (32f - 14f * u) * f;
                sparks[i].rectTransform.sizeDelta = new Vector2(size, size);
                sparkGlows[i].rectTransform.sizeDelta = new Vector2(size, size) * 1.7f;
                sparkGlows[i].color = UiKit.Alpha(Gold, 0.4f * f);
            }

            float across = 0f;
            Vector3 s = cam.WorldToViewportPoint(place), e = cam.WorldToViewportPoint(place + cam.transform.right * 3f);
            if (s.z > 1f && e.z > 1f) across = Mathf.Clamp((ToCanvas(e) - ToCanvas(s)).magnitude, 46f, 170f) * 2f;
            for (int i = 0; i < rings.Length; i++)
            {
                rings[i].enabled = trailShow > 0f && across > 0f;
                if (!rings[i].enabled) continue;
                float k = Mathf.Repeat(now * 0.7f + i * 0.5f, 1f), w = across * (0.45f + k * 0.75f);
                rings[i].rectTransform.anchoredPosition = target;
                rings[i].rectTransform.sizeDelta = new Vector2(w, w * 0.27f);
                rings[i].color = UiKit.Alpha(Gold, (1f - k) * trailShow);
            }
        }

        void Talk(Mood mood, bool pointed, float now, float dt)
        {
            bool on = Speaking && clock > 0.3f && clock < line.seconds - 0.2f;
            bubbleShow = Mathf.MoveTowards(bubbleShow, on ? 1f : 0f, dt * 5f);
            if (bubbleShow <= 0f) { if (bubble.gameObject.activeSelf) bubble.gameObject.SetActive(false); return; }
            if (!bubble.gameObject.activeSelf) bubble.gameObject.SetActive(true);
            Vector2 half = canvasRect.rect.size * 0.5f;
            if (Speaking && laidOut != line.text) Lay(line.text);
            // The bubble opens away from the boat, or to the other side if it would leave the screen.
            float s = pos.x + side * (R * 1.9f + bubbleSize.x) > half.x - 20f ? -1f : pos.x + side * (R * 1.9f + bubbleSize.x) < -half.x + 20f ? 1f : side;
            bubble.anchoredPosition = pos + new Vector2(s * (R * 1.75f + bubbleSize.x * 0.5f), -4f);
            bubbleTip.rectTransform.anchoredPosition = new Vector2(-s * bubbleSize.x * 0.5f, 0f);
            Color edge = mood == Mood.Danger ? Red : mood == Mood.Happy ? Green : Gold;
            bubbleEdge.color = edge;
            bubble.localScale = Vector3.one * (on ? Mathf.LerpUnclamped(0.5f, 1f, UiKit.EaseOutBack(bubbleShow)) : 1f);
            bubbleGroup.alpha = Mathf.Clamp01(bubbleShow * 1.6f);
        }

        void Lay(string text)
        {
            laidOut = text;
            words.text = text;
            Vector2 want = words.GetPreferredValues(text, 480f, 0f);
            Vector2 inner = new Vector2(Mathf.Min(480f, want.x) + 2f, want.y);
            words.rectTransform.sizeDelta = inner;
            bubbleSize = new Vector2(inner.x + 48f, inner.y + 26f);
            float round = 24f / Mathf.Min(bubbleSize.y * 0.5f, 30f);
            bubbleBack.rectTransform.sizeDelta = bubbleSize;
            bubbleBack.pixelsPerUnitMultiplier = round;
            bubbleEdge.rectTransform.sizeDelta = bubbleSize + new Vector2(8f, 8f);
            bubbleEdge.pixelsPerUnitMultiplier = 24f / Mathf.Min(bubbleSize.y * 0.5f + 4f, 34f);
        }

        // ------------------------------------------------------------------ building

        static Sprite Load(string name)
        {
            Texture2D tex = Resources.Load<Texture2D>("LittleStar/" + name);
            return tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect) : null;
        }

        void Build()
        {
            bodyGo = Load("body_go"); bodyRest = Load("body_rest"); bodyHot = Load("body_hot"); bodyHotGo = Load("body_hot_go");
            faceGo = Load("face_go"); faceRest = Load("face_rest"); faceBlink = Load("face_blink"); faceScared = Load("face_scared"); faceHappy = Load("face_happy");
            heart = Load("heart");

            GameObject go = new GameObject("Little Star", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 39;   // under the warning marks (ThreatIndicators, 40)
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            TouchControls.Fit(scaler);
            canvasRect = (RectTransform)go.transform;
            group = go.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            Vector2 c = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < rings.Length; i++) rings[i] = UiKit.Image("Ring", canvasRect, UiKit.RingMid, Gold, c, Vector2.zero, Vector2.one);
            for (int i = 0; i < Sparks; i++)
            {
                sparkGlows[i] = UiKit.Image("Spark Glow", canvasRect, UiKit.Glow, Gold, c, Vector2.zero, Vector2.one);
                sparks[i] = UiKit.Image("Spark", canvasRect, UiKit.Sparkle, new Color(1f, 0.98f, 0.88f), c, Vector2.zero, Vector2.one);
            }

            star = UiKit.Rect("Star", canvasRect, c, Vector2.zero, new Vector2(10f, 10f));
            glow = UiKit.Image("Glow", star, UiKit.Glow, Gold, c, Vector2.zero, new Vector2(R * 5f, R * 5f));
            RectTransform t = UiKit.Rect("Tail", star, c, Vector2.zero, new Vector2(R * 8f, R * 8f));
            t.gameObject.AddComponent<CanvasRenderer>();
            tail = t.gameObject.AddComponent<LittleStarTail>();
            tail.raycastTarget = false;
            body = UiKit.Image("Body", star, bodyGo, Color.white, c, Vector2.zero, new Vector2(Pic, Pic));
            bodyRect = body.rectTransform;
            face = UiKit.Image("Face", star, faceGo, Color.white, c, Vector2.zero, new Vector2(Pic, Pic));
            faceRect = face.rectTransform;
            orb = UiKit.Rect("Orb", star, c, new Vector2(0f, -R * 0.95f), new Vector2(10f, 10f));
            orbGlow = UiKit.Image("Glow", orb, UiKit.Glow, Color.white, c, Vector2.zero, new Vector2(R * 2.4f, R * 2.4f));
            orbCore = UiKit.Image("Core", orb, UiKit.Circle, Color.white, c, Vector2.zero, new Vector2(R * 0.84f, R * 0.84f));
            UiKit.Image("Shine", orb, UiKit.Sparkle, Color.white, c, new Vector2(-R * 0.04f, R * 0.05f), new Vector2(R * 0.8f, R * 0.8f));
            for (int i = 0; i < Hearts; i++) hearts[i] = UiKit.Image("Heart", canvasRect, heart, Color.white, c, Vector2.zero, new Vector2(30f, 30f));

            bubble = UiKit.Rect("Bubble", canvasRect, c, Vector2.zero, new Vector2(10f, 10f));
            bubbleGroup = bubble.gameObject.AddComponent<CanvasGroup>();
            UiKit.Image("Shade", bubble, UiKit.Glow, new Color(0f, 0f, 0.06f, 0.35f), c, new Vector2(0f, -6f), new Vector2(460f, 130f));
            bubbleEdge = UiKit.Image("Edge", bubble, UiKit.Rounded, Gold, c, Vector2.zero, Vector2.one, true);
            bubbleTip = UiKit.Image("Tip", bubble, UiKit.Diamond, Paper, c, Vector2.zero, new Vector2(26f, 20f));
            bubbleBack = UiKit.Image("Paper", bubble, UiKit.Rounded, Paper, c, Vector2.zero, Vector2.one, true);
            words = UiKit.Text("Words", bubble, "", false, 29f, InkBlue, TextAlignmentOptions.Center, c, new Vector2(0f, 1f), new Vector2(400f, 40f));
            words.fontStyle = FontStyles.Bold;
            words.textWrappingMode = TextWrappingModes.Normal;
            bubble.gameObject.SetActive(false);
            Canvas.ForceUpdateCanvases();   // its scale is needed at once, to place things
        }
    }
}
