// ZoneTitleCard: announces each new zone with its wordmark standing on the far horizon.
//
//         sky          L A N T E R N           moon
//                          B A Y
//                      ^^^/\/\/\/\^^^        <- the hill tops, just under its foot
//     ~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~    sea line: nothing is drawn below it
//
// The wordmark (Resources/Wordmarks/<zone id>.png, painted by
// tools/wordmarks/generate_wordmarks.py: lantern, coral, sun, orca, lightning,
// aurora built into the letters) goes on a quad far out on the horizon, facing the
// camera, as large as the sky above the hills allows (CameraAspectFit tilts the view up
// and widens it meanwhile, so the whole name fits). It stands right on top of the hills:
// Place reads the meshes of the hills in front of it (the far islands, and in the bay
// the coast's mountain ridges), finds how high their tops reach across the title's span
// as seen from the sailing camera, and sets the bottom of the lettering (LetterBottom;
// the generator lines every wordmark up to it) just above them, so the whole name
// can be read. It is depth-tested, so those hills, sea stacks and the
// lighthouse cliff stay in front, and it takes some of the scene fog
// (StarlitHorizonTitle shader).
// Only the zone's name is shown: no zone number, no subtitle.
//
// How it plays (about 10.5 s, unhurried):
//   0.0  rises up from behind the mountains, easing up with a slight overshoot (3 s)
//   2.6  a band of light sweeps slowly across the letters
//        then it holds, breathing softly, the bottom rows wavering like a mirage
//   8.2  it breaks up into motes from the top down and sinks a little
// The clock holds while paused or picking a card. A zone without a wordmark
// falls back to HudView's banner (CanShow). ComboHud steps aside while this
// shows (Alpha), since both sit in the upper middle of the screen.
//
// What a title needs is made ready ahead of time (GetReady): the hills' outlines on the menu, the next
// zone's wordmark and Kraken Hollow's arm while the zone before is still on. Anything not ready in time
// is simply made on the spot.

using System.Collections;
using UnityEngine;

namespace StarlitTides
{
    public class ZoneTitleCard : MonoBehaviour
    {
        public static ZoneTitleCard Instance { get; private set; }
        /// <summary>How visible the title is right now (0..1).</summary>
        public static float Alpha { get { return Instance != null ? Instance.shown : 0f; } }
        /// <summary>From the title's start until it breaks up: the camera opens up for it (CameraAspectFit).</summary>
        public static bool WantsRoom { get { return Instance != null && Instance.quad != null && Instance.clock < OutroStart + 0.8f; } }

        [Tooltip("Metres out to the title: behind the bay's mountain ridges (640, 900 m) and the near horizon islands (640-780 m), in front of the far island (1150 m).")]
        public float distance = 1100f;
        [Tooltip("Largest width, as a share of the screen width (at the widest sailing lens). The sky above the hills usually makes it smaller.")]
        public float screenWidth = 0.6f;
        [Tooltip("How far the lettering stands clear above the mountain tops, as a share of the title's height.")]
        public float clearance = 0.02f;
        [Tooltip("Only if the ridge can't be read: how far the quad's bottom sits below the sea line, as a share of its height.")]
        public float sink = -0.05f;
        [Range(0f, 1f)] public float fogAmount = 0.15f;

        const float Duration = 10.5f;
        const float RiseTime = 3.0f;
        const float OutroStart = 8.2f;
        const float SeaLevel = 0f;
        /// <summary>Where the wordmarks' lettering ends, from the top of the image (generate_wordmarks.py BOTTOM).</summary>
        const float LetterBottom = 0.82f;
        /// <summary>The sailing camera's usual eye point (it is still blending out of the intro when the first zone starts):
        /// the camera anchor's rest point (0, 0, 2) plus CameraAspectFit.followOffset.</summary>
        static readonly Vector3 SailEye = new Vector3(0f, 10.5f, -11f);

        Transform quad;
        MeshRenderer quadRenderer;
        Material material;
        float clock = Duration;
        float height = 100f;
        Vector3 basePos;
        float shown;
        Texture2D pending;          // a zone started during the intro: show it once sailing starts
        bool pendingArm;            // Kraken Hollow: a giant arm curls up behind the title
        bool armOn;
        Transform armMount;
        TentacleRig arm;
        float armScale, armX;
        const float ArmLength = 40f;
        const string ArmZone = "Kraken Hollow";
        float sailingSince = -1f;

        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int ShineId = Shader.PropertyToID("_Shine");
        static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
        static readonly int ClipId = Shader.PropertyToID("_ClipY");
        static readonly int SoftId = Shader.PropertyToID("_ClipSoft");
        static readonly int FogId = Shader.PropertyToID("_FogAmount");
        static readonly int TimeId = Shader.PropertyToID("_T");

        void Awake() { Instance = this; }
        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (quad != null) Destroy(quad.gameObject);
            if (material != null) Destroy(material);
            if (armMount != null) Destroy(armMount.gameObject);
        }
        IEnumerator Start()
        {
            EnsureQuad();
            StartCoroutine(GetReady(VoyageDirector.Instance != null ? VoyageDirector.Instance.Current : null));
            for (int i = 0; i < Hills.Length; i++) { yield return null; OutlineOf(i); }
        }

        void OnEnable() { VoyageDirector.OnZoneStarted += HandleZone; }
        void OnDisable() { VoyageDirector.OnZoneStarted -= HandleZone; }

        static string WordmarkPath(VoyageDirector.Zone zone) { return "Wordmarks/" + zone.name.ToLowerInvariant().Replace(' ', '_'); }

        static Texture2D Wordmark(VoyageDirector.Zone zone)
        {
            return zone == null ? null : Resources.Load<Texture2D>(WordmarkPath(zone));
        }

        Texture2D next;             // the coming zone's wordmark, held so it stays loaded

        IEnumerator GetReady(VoyageDirector.Zone zone)
        {
            if (zone == null) yield break;
            ResourceRequest load = Resources.LoadAsync<Texture2D>(WordmarkPath(zone));
            yield return load;
            next = load.asset as Texture2D;
            if (zone.name == ArmZone) { yield return null; EnsureArm(); }
        }

        /// <summary>True when this zone has a wordmark to put on the horizon.</summary>
        public bool CanShow(VoyageDirector.Zone zone)
        {
            return Wordmark(zone) != null && Resources.Load<Shader>("StarlitHorizonTitle") != null;
        }

        void HandleZone(VoyageDirector.Zone zone, int voyage)
        {
            Texture2D art = Wordmark(zone);
            if (art == null || !EnsureQuad()) return;
            pending = art;
            pendingArm = zone.name == ArmZone;
            clock = Duration;
            if (VoyageDirector.Instance != null) StartCoroutine(GetReady(VoyageDirector.Instance.Upcoming));
        }

        void Show(Texture2D art)
        {
            material.mainTexture = art;
            Place(art);
            clock = 0f;
            armOn = pendingArm && PlaceArm();
            if (!armOn && arm != null) ShowArm(false);
        }

        // ------------------------------------------------------------------ the arm behind Kraken Hollow's title

        // One giant arm, as tall as the title, standing off its right-hand side a little behind it. Its base
        // stays deep under the sea, so only a whole arm ever rises out of the water.
        void EnsureArm()
        {
            if (armMount != null) return;
            armMount = new GameObject("Title Arm").transform;
            var shape = new TentacleRig.Shape
            {
                length = ArmLength, baseRadius = 2.2f, tipRadius = 0.2f, taper = 0.8f, joints = 40, sides = 12,
                suckerSize = 0.45f, suckerSpacing = 2.6f, suckerTo = 0.86f, webWidth = 0f, seed = 919,
            };
            arm = TentacleRig.Create(armMount, shape, OctopusKit.MaterialFor(OctopusKit.Kraken), "Title Arm");
            if (arm.Renderer != null) arm.Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ShowArm(false);
        }

        bool PlaceArm()
        {
            EnsureArm();
            if (arm == null) return false;
            float width = quad.localScale.x;
            armScale = height * 1.25f / (ArmLength * 0.7f);
            armX = basePos.x + width * 0.36f;
            armMount.localScale = Vector3.one * armScale;
            // Suckers toward the title, so it curls in over the lettering.
            armMount.rotation = Quaternion.LookRotation(Vector3.up, Vector3.right);
            ShowArm(false);
            return true;
        }

        void ShowArm(bool on)
        {
            if (arm == null) return;
            arm.animate = on;
            if (arm.Renderer != null && arm.Renderer.enabled != on) arm.Renderer.enabled = on;
        }

        // Rises out of the sea behind the title as it comes up, curls over the letters, then sinks back
        // before the title dissolves.
        void AnimateArm(float t)
        {
            float up = t < 0.6f ? 0f
                     : t < 4.2f ? Mathf.SmoothStep(0f, 1f, (t - 0.6f) / 3.6f)
                     : t < 6.4f ? 1f
                     : 1f - Mathf.SmoothStep(0f, 1f, (t - 6.4f) / 2.6f);
            bool show = up > 0.002f;
            ShowArm(show);
            if (!show) return;
            const float Visible = ArmLength * 0.7f;
            float hidden = ArmLength - Visible;
            float y = SeaLevel - (hidden + 2f + (1f - up) * (Visible + 4f)) * armScale;
            armMount.position = new Vector3(armX, y, basePos.z + 40f);
            TentacleRig.Pose p = TentacleRig.Pose.Rest;
            float hold = Mathf.SmoothStep(0f, 1f, (t - 2.5f) / 3f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 6.6f) / 2f));
            p.curl = 1.4f + 0.9f * hold;
            p.tipCurl = 6f + 5f * hold;
            p.tipPower = 3f;
            p.wave = 0.35f; p.sway = 0.18f; p.waveSpeed = 1.1f; p.waveLength = 1f;
            p.root = hidden / ArmLength;
            p.bend = (-8f + 18f * hold) * Mathf.Deg2Rad;
            p.bendSpan = 0.1f;
            arm.pose = p;
        }

        // Where each wordmark's lettering and motif start, from the top of the image (measured from the PNGs).
        static float LetterTop(string wordmark)
        {
            switch (wordmark)
            {
                case "lantern_bay": return 0.2f;
                case "glow_reef": return 0.24f;
                case "sunset_channel": return 0.36f;
                case "storm_reach": return 0.15f;
                case "aurora_deep": return 0.08f;
                case "kraken_hollow": return 0.04f;
                default: return 0.02f;
            }
        }

        // Out on the horizon straight down the sailing lane (+Z, where the gameplay camera looks), facing back at it.
        void Place(Texture2D art)
        {
            Camera cam = Camera.main;
            Vector3 camPos = SailEye;
            Vector3 forward = Vector3.forward;

            // The lens widens with speed (CameraAspectFit) and is still blending out of the intro
            // when the first zone starts: size against the sailing lens so it doesn't come out small.
            float vfov = Mathf.Max(cam != null ? cam.fieldOfView : 66f, 66f);
            float aspect = cam != null ? cam.aspect : 16f / 9f;
            float halfH = Mathf.Atan(Mathf.Tan(vfov * 0.5f * Mathf.Deg2Rad) * aspect);
            float width = 2f * distance * Mathf.Tan(halfH) * screenWidth;
            height = width * art.height / Mathf.Max(1, art.width);

            Vector3 ground = new Vector3(camPos.x, SeaLevel, camPos.z) + forward * distance;

            // Sized by the width alone, the lettering would run off the top of the screen: the sky
            // sets the size (CameraAspectFit opens the view up meanwhile).
            CameraAspectFit view = FindAnyObjectByType<CameraAspectFit>();
            float letters = LetterBottom - LetterTop(art.name) + clearance;      // the lettering above the hills, as a share of the height
            float skyTop = view != null ? view.TitleTopSlope(aspect, 0.09f) : 0f;
            if (view != null)
            {
                height = Mathf.Min(height, (skyTop - 0.03f) * distance / letters);
                width = height * art.width / Mathf.Max(1, art.height);
            }

            float ridge = SkylineSlope(camPos, width * 0.5f);
            if (view != null && !float.IsNaN(ridge))
            {
                height = Mathf.Min(height, Mathf.Max(0.05f, skyTop - ridge) * distance / letters);
                width = height * art.width / Mathf.Max(1, art.height);
            }
            float centreY = float.IsNaN(ridge)
                ? SeaLevel + height * (0.5f - sink)
                : camPos.y + ridge * distance + clearance * height + height * (LetterBottom - 0.5f);
            basePos = new Vector3(ground.x, centreY, ground.z);
            quad.rotation = Quaternion.LookRotation(forward, Vector3.up);
            quad.localScale = new Vector3(width, height, 1f);
            quad.position = basePos;
            material.SetFloat(ClipId, SeaLevel);
            material.SetFloat(SoftId, height * 0.025f);
            material.SetFloat(FogId, fogAmount);
        }

        // Hills on the horizon the title can stand behind: the far islands (always there;
        // SeaFieldBuilder.BuildHorizon) and, in the bay, the coast's mountain ridges
        // (EnvironmentBuilder.BuildMountains; they fall behind once the voyage leaves the bay).
        // Their meshes can't be read at runtime (not readable, or swapped by static batching),
        // so each is made again from the same deterministic call; keep these in step with the builders.
        struct Hill
        {
            public string name; public int seed; public float xMin, xMax, peak, depth; public int points;
            public bool bay;            // a bay mountain ridge (envelope falls away on the right)
        }
        static readonly Hill[] Hills =
        {
            new Hill { name = "Island 201", seed = 201, xMin = -130f, xMax = 130f, peak = 36f, depth = 70f, points = 43 },
            new Hill { name = "Island 202", seed = 202, xMin = -95f, xMax = 95f, peak = 24f, depth = 70f, points = 32 },
            new Hill { name = "Island 205", seed = 205, xMin = -210f, xMax = 210f, peak = 70f, depth = 70f, points = 70 },
            new Hill { name = "Mountain Ridge 1", seed = 1, xMin = -2000f, xMax = 1300f, peak = 150f, depth = 120f, points = 170, bay = true },
            new Hill { name = "Mountain Ridge 2", seed = 2, xMin = -2000f, xMax = 1300f, peak = 260f, depth = 160f, points = 170, bay = true },
        };
        const int Bins = 32;

        // How high the hills in front of the title reach, as a slope (rise over distance) seen
        // from the eye point. Taken under the middle of the title, where the small second word
        // sits, so no hill covers it; the tall first word stands above them.
        // NaN when there are no hills in front.
        float SkylineSlope(Vector3 eye, float halfWidth)
        {
            float[] top = new float[Bins];
            for (int i = 0; i < Bins; i++) top[i] = float.NegativeInfinity;
            VoyageDirector voyage = VoyageDirector.Instance;
            bool inBay = voyage == null || voyage.ZoneIndex == 0;
            for (int i = 0; i < Hills.Length; i++)
                if (inBay || !Hills[i].bay) AddSkyline(i, eye, halfWidth, top);

            var middle = new System.Collections.Generic.List<float>();
            var all = new System.Collections.Generic.List<float>();
            for (int b = 0; b < Bins; b++)
            {
                if (float.IsNegativeInfinity(top[b])) continue;
                all.Add(top[b]);
                if (Mathf.Abs((b + 0.5f) / Bins * 2f - 1f) < 0.3f) middle.Add(top[b]);
            }
            var use = middle.Count >= 2 ? middle : all;
            if (use.Count == 0) return float.NaN;
            return Mathf.Max(use.ToArray());
        }

        // Each hill's shape and place in the scene. The shape takes a few milliseconds to make, so it is kept.
        readonly Vector3[][] outlines = new Vector3[Hills.Length][];
        readonly Transform[] hills = new Transform[Hills.Length];

        Vector3[] OutlineOf(int index)
        {
            if (outlines[index] != null) return outlines[index];
            Hill h = Hills[index];
            float w = h.xMax - h.xMin;
            System.Func<float, float> envelope = h.bay
                ? (System.Func<float, float>)RidgeEnvelope
                : x => Mathf.Pow(Mathf.Max(0f, Mathf.Cos(x / (w * 0.5f) * Mathf.PI * 0.5f)), 0.6f);
            Mesh mesh = ProcMesh.MountainRidge(h.seed, h.xMin, h.xMax, h.peak, h.depth, h.points, envelope);
            Vector3[] verts = mesh.vertices;
            Destroy(mesh);
            return outlines[index] = verts;
        }

        // Adds one hill's outline to the skyline bins.
        void AddSkyline(int index, Vector3 eye, float halfWidth, float[] top)
        {
            if (hills[index] == null || !hills[index].gameObject.activeInHierarchy)
            {
                GameObject go = GameObject.Find(Hills[index].name);
                if (go == null) return;
                hills[index] = go.transform;
            }
            Vector3[] verts = OutlineOf(index);
            Matrix4x4 toWorld = hills[index].localToWorldMatrix;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 p = toWorld.MultiplyPoint3x4(verts[i]);
                float dz = p.z - eye.z;
                if (p.y < 2f || dz < 150f || dz > distance - 10f) continue;   // under the sea, too near, or behind the title
                float x = (p.x - eye.x) * distance / dz;                     // where it lands, scaled out to the title
                if (Mathf.Abs(x) > halfWidth) continue;
                int b = Mathf.Clamp((int)((x + halfWidth) / (2f * halfWidth) * Bins), 0, Bins - 1);
                top[b] = Mathf.Max(top[b], (p.y - eye.y) / dz);
            }
        }

        // EnvironmentBuilder.BuildMountains' envelope: the ridges fall away on the right so the moon stays clear.
        static float RidgeEnvelope(float x)
        {
            float t = Mathf.Clamp01((x - 420f) / (-200f - 420f));
            return Mathf.Lerp(0.03f, 1f, t * t * (3f - 2f * t));
        }

        void Update()
        {
            if (quad == null) return;
            GameManager game = GameManager.Instance;
            bool held = game != null && (game.State == GameState.Paused || game.State == GameState.LevelUp);
            bool sailing = game != null && game.State == GameState.Playing;
            if (!sailing) sailingSince = -1f;
            else if (sailingSince < 0f) sailingSince = Time.unscaledTime;
            if (pending != null && sailing && Time.unscaledTime - sailingSince > 0.8f) { Show(pending); pending = null; }
            if (!held && clock < Duration) clock += Time.unscaledDeltaTime;
            // The light went out while it stood there: it goes, before the revive screen comes up in its place.
            if (game != null && game.State == GameState.GameOver && clock < OutroStart) clock = OutroStart;

            bool on = clock < Duration;
            if (quadRenderer.enabled != on) quadRenderer.enabled = on;
            if (!on) { shown = 0f; if (armOn) { armOn = false; ShowArm(false); } return; }

            float t = clock;
            if (armOn) AnimateArm(t);
            float now = Time.unscaledTime;

            // Rise out of the sea line with a slight overshoot, bob gently, sink a little at the end.
            float k = t / RiseTime;
            float rise = Mathf.Lerp(UiKit.EaseOut(k), UiKit.EaseOutBack(k), 0.5f);
            float outro = Mathf.SmoothStep(0f, 1f, (t - OutroStart) / (Duration - OutroStart));
            float bob = Mathf.Sin(now * 0.7f) * 0.005f * Mathf.Clamp01(t / RiseTime);
            quad.position = basePos + Vector3.up * height * ((rise - 1f) * 0.95f - outro * 0.12f + bob);

            float fadeIn = Mathf.Clamp01(t / 1.4f);
            float breathe = 1f + Mathf.Sin(now * 1.0f) * 0.05f;
            material.SetColor(TintId, new Color(breathe, breathe, breathe, fadeIn));
            material.SetFloat(ShineId, Mathf.Lerp(-0.4f, 1.4f, Mathf.SmoothStep(0f, 1f, (t - 2.6f) / 2.0f)));
            material.SetFloat(DissolveId, outro);
            material.SetFloat(TimeId, now);
            shown = fadeIn * (1f - outro);
        }

        bool EnsureQuad()
        {
            if (quad != null) return true;
            Shader shader = Resources.Load<Shader>("StarlitHorizonTitle");
            if (shader == null) return false;
            material = new Material(shader);

            Mesh mesh = new Mesh { name = "Horizon Title Quad" };
            mesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(1f, 1f, 0.1f));

            GameObject go = new GameObject("Horizon Title");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            quadRenderer = go.AddComponent<MeshRenderer>();
            quadRenderer.sharedMaterial = material;
            quadRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            quadRenderer.receiveShadows = false;
            quadRenderer.enabled = false;
            quad = go.transform;
            return true;
        }
    }
}
