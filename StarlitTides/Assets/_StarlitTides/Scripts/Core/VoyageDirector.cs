// VoyageDirector: a run is a journey out to sea through seven zones.
//
//   1 Lantern Bay     the bay at sunset, rocks and logs, friendly bow-riding dolphins
//   2 Glow Reef       emerald glowing sea at dusk, moon-jelly blooms, sea turtles
//   3 Sunset Channel  the last of the sunset, dolphin pods porpoising, manta rays
//   4 Orca Strait     night falls, icy sea under a clear moonlit sky, orca hunts and wave-washing
//   5 Storm Reach     storm in the night, humpback bubble-net lunges, lion's mane jellies
//   6 Aurora Deep     deep night under the aurora (its only zone), everything, mixed
//   7 Kraken Hollow   the moon sinks into ink-dark water, octopuses and the Kraken
//   then Voyage 2, 3... (zones 2-7 again, faster each loop, all through the night)
//
// The sky keeps time: the intro's sunset carries straight into the run, and
// the dusk deepens with every metre sailed (each zone's 'sunset' is the sky at
// its start, blending toward the next zone's across it) until night has fallen
// in Orca Strait, a clear moonlit night. Later voyages sail on through the night.
//
// Each zone sets:
//   - the gameplay numbers (tide speed, light drain, orb value, rate and
//     spacing, filler rocks/logs, wind and sea state) that DifficultyManager
//     hands to the spawners and the boat
//
// Light economy: later zones bring MORE orbs (shorter gaps, longer chains,
// shorter breaks), every orb worth a thirtieth of the meter (30 orbs fill it) and placed further apart, so the
// sea looks about as rich at 18 m/s as at 8 m/s; the drain rises zone by zone.
// Orbs are small (about 3.3%) and the drain barely rises (1.55% a second in
// Lantern Bay to 1.87% in Aurora Deep) while the chains get denser: catching
// every orb pays about 1.05x the drain in Lantern Bay, about 1.35x in Aurora
// Deep, and with the Perfect Chain bonus a flawless chain gains more
// (about 1.25x rising to 1.4x), so a good run can climb back up even at speed. Each miss still costs; the later
// zones get harder through speed and hazards rather than through the drain. The rest of the difficulty
// comes from steering skill: reach, hazards, wind and waves. The gameplay
// numbers always come from DefaultZones() (code is the tuning source), the
// look stays as saved in the scene.
//   - which creature encounters may happen (EncounterDirector)
//   - the look: fog, ambient light, moonlight, sunset/aurora/storm, the sea's
//     colours, and the scenery set (AmbientSeaField)
// Zones are measured in distance (about 16 km and 20 minutes a voyage; the first two zones are short): the zone ends where it
// ends, however fast you sail. Each zone also has a PAR TIME (its length at the
// zone's normal speed, plus 5%). Past par the dark rises: the light drains faster (+10%
// per 10 s), after 30 s one more hunter may strike at once, and the screen
// edges darken. Finishing under par earns a bonus. Inside a zone the
// PacingDirector runs the beats (arrival, teach, activity, sea event, hunt,
// swarm, approach) at distance marks; the arrival beat opens every zone after
// the first (no new hazards) with a banner naming it.
// From the moment the run starts the coast drifts away behind the boat and sinks
// below the horizon (gone by the end of Lantern Bay), so the bay really is left behind. Everything resets on the menu.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public enum EncounterKind
    {
        BowRiders, JellyBloom, LionsMane, TurtleSurfacing, DolphinPod, MantaGlide,
        OrcaHunt, OrcaWaveWash, HumpbackLunge, GiantWhale,
        // Kraken Hollow (appended: scenes store these by number)
        Ringlets, DeepReacher, Inkjets, Mimics, Dumbos,
        // One newcomer per zone (WildLife)
        MoonTerns, MoonWells, FlyingFish, FrozenShip, StormOarfish, GlassSquid, BlackSmokers
    }

    [DefaultExecutionOrder(-40)]
    public class VoyageDirector : MonoBehaviour
    {
        public static VoyageDirector Instance { get; private set; }

        /// <summary>Raised when a new zone begins (the zone, and the voyage number from 1).</summary>
        public static event Action<Zone, int> OnZoneStarted;

        [Serializable]
        public class EncounterWeight
        {
            public EncounterKind kind;
            public float weight = 1f;
            public EncounterWeight() { }
            public EncounterWeight(EncounterKind k, float w) { kind = k; weight = w; }
        }

        [Serializable]
        public class Zone
        {
            public string name = "Zone";
            [Tooltip("Shown under the zone name on the banner.")]
            public string subtitle = "";
            [Tooltip("Metres from the start of the zone to its end.")]
            public float length = 2400f;

            [Header("Gameplay")]
            public float tideSpeed = 8f;
            public float drainPerSecond = 0.04f;
            [Tooltip("Light each orb gives back (0.1 = 10% of the meter).")]
            public float orbValue = 0.1f;
            public float orbGroupInterval = 4.5f;
            public Vector2Int orbsPerGroup = new Vector2Int(4, 5);
            [Tooltip("Seconds between orbs in a chain. Each orb is placed far enough sideways that reaching the next takes hard steering (combos are possible, but very hard).")]
            public float orbGap = 1.3f;
            [Tooltip("How far sideways the next orb in a chain is, as a fraction of the boat's real reach in the gap (min, max). Small early, large late.")]
            public Vector2 orbReach = new Vector2(0.45f, 0.85f);
            [Tooltip("Orbs per chain (min, max).")]
            public Vector2Int orbChain = new Vector2Int(5, 8);
            [Tooltip("Calm seconds between two chains (min, max), at the zone's normal speed.")]
            public Vector2 orbBreak = new Vector2(2.6f, 3.6f);
            [Tooltip("Wind strength 0..1 (pushes the boat sideways in gusts). A storm adds its own.")]
            [Range(0f, 1f)] public float wind;
            [Tooltip("Wave height for the zone (1 = calm night). A storm raises it further.")]
            public float seaState = 1f;
            [Tooltip("Seconds between filler rocks/logs.")]
            public float fillerInterval = 1f;
            [Range(0f, 1f)] public float logChance = 0.25f;
            [Tooltip("Chance a filler spawn is a single drifting jellyfish.")]
            [Range(0f, 1f)] public float jellyChance = 0f;
            [Tooltip("Creature encounters that can happen here. The FIRST one opens the zone (teach, then test).")]
            public EncounterWeight[] encounters = new EncounterWeight[0];
            [Tooltip("Seconds of calm between two encounters.")]
            public float encounterGap = 6f;
            public bool hiddenOrbs;

            [Header("Look")]
            [Tooltip("Off = the bay's own night look and sea colours.")]
            public bool customLook;
            public SkyController.AtmospherePreset atmosphere;
            public Weather weather = Weather.Calm;
            [Range(0f, 1f)] public float sunset;
            [Range(0f, 1f)] public float ambientAurora = 0.15f;
            public Color seaShallow, seaDeep, seaHorizon, seaNear;
            [ColorUsage(false, true)] public Color seaFoam, seaBio, seaBio2;
            [Tooltip("Index of the scenery set in AmbientSeaField.zoneSets (-1 = the default bands).")]
            public int scenerySet = -1;
        }

        public Zone[] zones = DefaultZones();

        [Tooltip("Take the gameplay numbers from the code (DefaultZones) instead of the values saved in the scene.")]
        public bool codeTuning = true;

        [Header("Zone flow")]
        [Tooltip("Calm seconds at the start of each zone after the first, when no PacingDirector runs the beats.")]
        public float restDuration = 5f;
        [Tooltip("Zone the voyage loops back to after the last one.")]
        public int loopToZone = 1;
        public float loopTideBonus = 2f;
        public float maxTide = 24f;
        [Tooltip("Seconds the look takes to blend into the next zone.")]
        public float lookBlendTime = 14f;
        [Tooltip("Seconds (at the current speed) before the zone border that the sky, sea and weather start turning into the next zone's, so you sail INTO it.")]
        public float transitionLead = 6f;

        [Header("Par time and the rising dark")]
        [Tooltip("Par = the zone's length at normal speed, times this (a little slack, so sailing at normal speed is never punished).")]
        public float parSlack = 1.05f;
        [Tooltip("Past par, the light drains this much faster per second over (0.01 = +10% per 10 s).")]
        public float darkDrainPerSecond = 0.01f;
        [Tooltip("The drain never rises above this multiple.")]
        public float maxDarkDrain = 2.5f;
        [Tooltip("Seconds past par before one more hunter may strike at once.")]
        public float darkStrikerDelay = 30f;
        [Tooltip("Seconds past par for the screen edges to darken fully.")]
        public float darkVisualTime = 60f;
        [Tooltip("Points for finishing a zone under par (more the further under).")]
        public float underParBonus = 500f;

        [Header("Coast departure")]
        [Tooltip("Land objects (children of the environment root) that fall behind once a run starts. Kept movable by Editor/CoastStaticFix.")]
        public string[] coastObjects = { "Terrain", "Village", "Pier", "Bridge", "Lighthouse", "Forest", "Mountains" };
        public string environmentRoot = "== STARLIT ENVIRONMENT ==";
        [Tooltip("The land sinks this many metres per metre it falls behind (it drops below the horizon).")]
        public float coastSinkRate = 0.035f;

        public int Stage { get; private set; }            // zones crossed this run (0 = Lantern Bay)
        public int ZoneIndex { get; private set; }        // index into zones
        public int Voyage { get { return Stage < zones.Length ? 1 : 2 + (Stage - zones.Length) / Mathf.Max(1, zones.Length - loopToZone); } }
        /// <summary>Seconds sailed in this zone (stops while a boss holds the zone).</summary>
        public float ZoneTime { get; private set; }
        /// <summary>Metres sailed in this zone (throttle and dash included).</summary>
        public float ZoneDistance { get; private set; }
        public Zone Current { get { return zones[ZoneIndex]; } }
        /// <summary>The zone after this one, for whatever is made ready ahead of time.</summary>
        public Zone Upcoming { get { return zones[NextIndex()]; } }
        public float ZoneLength { get { return Mathf.Max(100f, Current.length); } }
        /// <summary>0 at the zone's start, 1 at its end.</summary>
        public float ZoneProgress { get { return Mathf.Clamp01(ZoneDistance / ZoneLength); } }
        /// <summary>True while something (a boss) stops the zone's distance and clock.</summary>
        public bool HoldProgress { get; set; }
        /// <summary>Set by BossDirector: called at the end of a zone; true holds the zone (a boss fight).</summary>
        public static Func<bool> BossGate;
        /// <summary>Set by BossDirector: is a boss still waiting at the end of this zone? (the next zone's look waits for it)</summary>
        public static Func<bool> BossAhead;
        /// <summary>Zones finished under par this run.</summary>
        public int ZonesUnderPar { get; private set; }
        public bool InRest
        {
            get
            {
                if (Stage == 0) return false;
                PacingDirector pacing = PacingDirector.Instance;
                return pacing != null ? pacing.Beat == Beat.Arrival : ZoneTime < restDuration;
            }
        }
        public bool Active { get { GameManager g = GameManager.Instance; return g != null && g.State == GameState.Playing; } }
        /// <summary>Zones sailed by Progress 1 (the start of Aurora Deep). Fixed, so adding a zone after it doesn't ease
        /// the zones before it: Heat (Progress / 1.2) is full by the end of Aurora Deep and stays full in Kraken Hollow.</summary>
        public const float ProgressSpan = 5f;
        /// <summary>0 at the start of a run, 1 at the start of Aurora Deep, 1.2 at its end (1.4 after Kraken Hollow), more in later voyages.</summary>
        public float Progress { get { return (Stage + ZoneProgress) / ProgressSpan; } }

        /// <summary>The zone's normal sea speed (no throttle or dash; cards included).</summary>
        public float NormalSpeed { get { return Mathf.Max(3f, TideSpeed * RunModifiers.TideMul); } }
        /// <summary>Seconds the zone takes at its normal speed, plus a little slack.</summary>
        public float ParTime { get { return ZoneLength / NormalSpeed * parSlack; } }
        public float OverPar { get { return Mathf.Max(0f, ZoneTime - ParTime); } }
        /// <summary>The rising dark's drain multiplier (1 until par).</summary>
        public float DarkDrainMul { get { return Mathf.Min(maxDarkDrain, 1f + OverPar * darkDrainPerSecond); } }
        /// <summary>Extra hunters the rising dark allows at once.</summary>
        public int DarkStrikers { get { return OverPar >= darkStrikerDelay ? 1 : 0; } }
        /// <summary>How far the dark has risen, for the screen edges (0..1).</summary>
        public float Dark01 { get { return Active ? Mathf.Clamp01(OverPar / Mathf.Max(1f, darkVisualTime)) : 0f; } }

        /// <summary>Raised when a zone is finished (the zone, seconds taken, par seconds).</summary>
        public static event Action<Zone, float, float> OnZoneCleared;

        // Loop bonus: each voyage after the first is faster and denser.
        int Loop { get { return Mathf.Max(0, Voyage - 1); } }
        public float TideSpeed { get { return Mathf.Min(maxTide, Current.tideSpeed + Loop * loopTideBonus); } }
        public float DrainPerSecond { get { return (Current.drainPerSecond + Loop * 0.001f) * DarkDrainMul; } }
        public float OrbGap { get { return Mathf.Max(0.85f, Current.orbGap - Loop * 0.03f); } }
        public Vector2 OrbReach { get { return new Vector2(Mathf.Min(0.6f, Current.orbReach.x + Loop * 0.03f), Mathf.Min(0.92f, Current.orbReach.y + Loop * 0.03f)); } }
        public float OrbValue { get { return Current.orbValue; } }   // 30 orbs fill the meter, every zone and voyage
        public float OrbGroupInterval { get { return Current.orbGroupInterval; } }
        public Vector2Int OrbChain { get { return new Vector2Int(Current.orbChain.x, Current.orbChain.y + Mathf.Min(2, Loop)); } }
        public Vector2 OrbBreak { get { float k = Mathf.Max(0.75f, 1f - Loop * 0.06f); return Current.orbBreak * k; } }
        /// <summary>Wind (0..1) and wave height of the zone being sailed into (blends with the look).</summary>
        public float Wind { get { return Mathf.Lerp(lookFrom != null ? lookFrom.wind : 0f, lookTo != null ? lookTo.wind : 0f, Smooth(lookT)); } }
        public float SeaState { get { return Mathf.Lerp(lookFrom != null ? lookFrom.seaState : 1f, lookTo != null ? lookTo.seaState : 1f, Smooth(lookT)); } }
        public float FillerInterval { get { return Mathf.Max(0.42f, Current.fillerInterval - Loop * 0.06f); } }
        // Encounters come a little closer together as you sail through each zone (x1.2 at its start, x0.85 at its end).
        public float EncounterGap { get { return Mathf.Max(2.5f, (Current.encounterGap - Loop * 0.6f) * Mathf.Lerp(1.2f, 0.85f, ZoneProgress)); } }

        // ---- look state ----
        Zone lookFrom, lookTo;
        float lookT = 1f;
        bool snapSunset;

        /// <summary>The time of day (SkyController.sunset) for where the boat is now: dusk deepening into night.</summary>
        public float SunsetNow
        {
            get
            {
                if (Voyage > 1) return 0f;
                float to = ZoneIndex + 1 < zones.Length ? zones[ZoneIndex + 1].sunset : 0f;
                return Mathf.Lerp(Current.sunset, to, ZoneProgress);
            }
        }
        SkyController.AtmospherePreset blendedAtmosphere;

        // The sea material's own colours (restored when play ends, so the editor never saves runtime values).
        static readonly int ShallowId = Shader.PropertyToID("_ShallowColor"), DeepId = Shader.PropertyToID("_DeepColor"),
            HorizonId = Shader.PropertyToID("_HorizonColor"), NearId = Shader.PropertyToID("_NearColor"),
            FoamId = Shader.PropertyToID("_FoamColor"), BioId = Shader.PropertyToID("_BioColor"), Bio2Id = Shader.PropertyToID("_BioColor2"),
            CalmZoneId = Shader.PropertyToID("_CalmZone");
        Material sea;
        Color[] seaOriginal;
        /// <summary>Multiplies the sea's bioluminescence colours (KrakenForeshadow's slow heartbeat). 1 = as the zone says.</summary>
        [System.NonSerialized] public float bioPulse = 1f;
        Vector4 calmZoneOriginal;

        // ---- coast ----
        readonly List<Transform> coast = new List<Transform>();
        readonly List<Vector3> coastStart = new List<Vector3>();
        float coastBehind;      // metres the land has fallen behind
        bool coastLeaving, coastGone;
        float probeTimer;

        void Awake()
        {
            Instance = this;
            AddMissingZones();
            if (codeTuning) ApplyCodeTuning();
        }

        // Zones added in code after the scene was built (Kraken Hollow) are appended from DefaultZones(),
        // look included, so a new zone needs no scene rebuild.
        void AddMissingZones()
        {
            var list = new List<Zone>(zones);
            foreach (Zone z in DefaultZones())
                if (list.Find(x => x.name == z.name) == null) list.Add(z);
            if (list.Count != zones.Length) zones = list.ToArray();
        }

        // Copies the gameplay numbers, the encounter list, the time of day (sunset, aurora, weather) and the subtitle from
        // DefaultZones() onto the scene's zones (matched by name), leaving the rest of each zone's look as saved.
        void ApplyCodeTuning()
        {
            Zone[] tuned = DefaultZones();
            foreach (Zone z in zones)
            {
                Zone t = System.Array.Find(tuned, x => x.name == z.name);
                if (t == null) continue;
                z.length = t.length;
                z.tideSpeed = t.tideSpeed; z.drainPerSecond = t.drainPerSecond; z.orbValue = t.orbValue;
                z.orbGap = t.orbGap; z.orbReach = t.orbReach; z.orbChain = t.orbChain; z.orbBreak = t.orbBreak;
                z.fillerInterval = t.fillerInterval; z.logChance = t.logChance; z.jellyChance = t.jellyChance;
                z.encounters = t.encounters; z.encounterGap = t.encounterGap; z.hiddenOrbs = t.hiddenOrbs;
                z.wind = t.wind; z.seaState = t.seaState;
                z.sunset = t.sunset; z.ambientAurora = t.ambientAurora; z.weather = t.weather; z.subtitle = t.subtitle;
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            // Only put the shared sea material back (so the editor never saves runtime colours).
            // Don't touch the coast or the reflection probe here: on a restart the whole scene
            // is being destroyed, and asking the probe to re-render then (time-sliced over the
            // next frames) crashed the player in native code once the probe was gone.
            RestoreSea();
        }

        void OnEnable()
        {
            GameManager.OnRunStarted += HandleRunStarted;
            GameManager.OnStateChanged += HandleStateChanged;
        }

        void OnDisable()
        {
            GameManager.OnRunStarted -= HandleRunStarted;
            GameManager.OnStateChanged -= HandleStateChanged;
        }

        void Start()
        {
            OceanController ocean = OceanController.Instance;
            if (ocean != null && ocean.oceanMaterial != null)
            {
                sea = ocean.oceanMaterial;
                seaOriginal = new[] { sea.GetColor(ShallowId), sea.GetColor(DeepId), sea.GetColor(HorizonId), sea.GetColor(NearId),
                                      sea.GetColor(FoamId), sea.GetColor(BioId), sea.GetColor(Bio2Id) };
                if (sea.HasProperty(CalmZoneId)) calmZoneOriginal = sea.GetVector(CalmZoneId);
            }
            FindCoast();
            lookFrom = lookTo = zones[0];
        }

        void FindCoast()
        {
            coast.Clear(); coastStart.Clear();
            GameObject root = GameObject.Find(environmentRoot);
            if (root == null) return;
            foreach (string name in coastObjects)
            {
                Transform t = root.transform.Find(name);
                if (t == null) continue;
                coast.Add(t); coastStart.Add(t.position);
            }
            Transform vfx = root.transform.Find("Ambient VFX");
            if (vfx != null)
                foreach (Transform child in vfx)
                    if (child.name.StartsWith("Fireflies")) { coast.Add(child); coastStart.Add(child.position); }
        }

        // ------------------------------------------------------------------ run flow

        void HandleRunStarted()
        {
            Stage = 0; ZoneIndex = 0; ZoneTime = 0f; ZoneDistance = 0f;
            ZonesUnderPar = 0; HoldProgress = false;
            lookFrom = lookTo = zones[0]; lookT = 1f;
            snapSunset = true;   // the run opens at the bay's sunset (where the intro left the sky)
            ResetCoast();
            // The boat sets sail at once, so the bay (pier, village, lighthouse) starts falling
            // behind right away. Held still, the pier just off the lane's left edge looked
            // like it was sailing along with the boat.
            coastLeaving = true;
            probeTimer = 3f;   // the reflections catch up once the camera has settled, not on the run's first frames
            AnnounceZone();
        }

        void HandleStateChanged(GameState state)
        {
            // Back on the menu (or the intro): the bay again, as it was.
            if (state == GameState.Menu || state == GameState.Intro)
            {
                Stage = 0; ZoneIndex = 0; ZoneTime = 0f; ZoneDistance = 0f;
                HoldProgress = false;
                lookFrom = lookTo = zones[0]; lookT = 1f;
                ResetCoast();
            }
        }

        void Update()
        {
            GameManager game = GameManager.Instance;
            bool playing = game != null && game.State == GameState.Playing;

            if (playing && !HoldProgress)
            {
                ZoneTime += Time.deltaTime;
                ZoneDistance += DifficultyManager.MetresThisFrame;
                // Start turning the look toward the next zone a little before the border.
                Zone upcoming = zones[NextIndex()];
                float tide = OceanController.Instance != null ? Mathf.Max(3f, OceanController.Instance.tideSpeed) : NormalSpeed;
                bool boss = BossAhead != null && BossAhead();
                if (!boss && ZoneDistance >= ZoneLength - transitionLead * tide && lookTo != upcoming) BeginLook(upcoming);
                if (ZoneDistance >= ZoneLength && (BossGate == null || !BossGate())) NextZone();
            }

            UpdateLook(game, playing);
            UpdateCoast(playing);
        }

        int NextIndex()
        {
            int next = ZoneIndex + 1;
            return next >= zones.Length ? Mathf.Clamp(loopToZone, 0, zones.Length - 1) : next;
        }

        // Starts a smooth blend from whatever is on screen now to a zone's look.
        void BeginLook(Zone target)
        {
            lookFrom = BlendSnapshot();
            lookTo = target;
            lookT = 0f;
            // New scenery starts appearing on the horizon now and crossfades with the old.
            AmbientSeaField field = AmbientSeaField.Instance;
            if (field != null) field.SetScenerySet(target.scenerySet);
        }

        void NextZone()
        {
            ClearZone();
            Stage++;
            int next = NextIndex();
            ZoneIndex = next;
            if (lookTo != zones[ZoneIndex]) BeginLook(zones[ZoneIndex]);   // (normally already blending since transitionLead)
            ZoneTime = 0f; ZoneDistance = 0f;
            coastLeaving = true;   // (already set at the run's start; kept for debug jumps)
            AnnounceZone();
        }

        // The zone is behind us: under par earns a bonus, scaled by how far under.
        void ClearZone()
        {
            float par = ParTime, time = ZoneTime;
            if (OnZoneCleared != null) OnZoneCleared(Current, time, par);
            if (time > par) return;   // pearls are rare: only a zone under par finds one
            ZonesUnderPar++;
            float points = underParBonus * (1f + Mathf.Clamp01((par - time) / par) * 4f);
            if (ScoreManager.Instance != null) ScoreManager.Instance.AddBonus(points);
            if (HudView.Instance != null)
                HudView.Instance.Popup("UNDER PAR  " + FormatTime(par - time) + "  <color=#FFD27A>+" + Mathf.RoundToInt(points) + "</color>");
            Pearls.Earn(1);
        }

        /// <summary>"0:12" style.</summary>
        public static string FormatTime(float seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        /// <summary>Back to the start of the zone the boat is in (GameManager, a revive).</summary>
        public void RestartZone()
        {
            ZoneTime = 0f; ZoneDistance = 0f; HoldProgress = false;
            lookFrom = lookTo = Current; lookT = 1f;
            snapSunset = true;
            if (Stage > 0) return;
            ResetCoast();   // Lantern Bay: the harbour is astern again
            coastLeaving = true;
            probeTimer = 3f;
        }

        public void AnnounceZone()
        {
            AmbientSeaField field = AmbientSeaField.Instance;
            if (field != null) field.SetScenerySet(Current.scenerySet);
            if (OnZoneStarted != null) OnZoneStarted(Current, Voyage);
        }

        /// <summary>Jumps straight to a zone (testing and demos).</summary>
        public void DebugJumpToZone(int index)
        {
            RunGuard.MarkPractice();
            index = Mathf.Clamp(index, 0, zones.Length - 1);
            Stage = index; ZoneIndex = index; HoldProgress = false;
            ZoneDistance = ZoneLength * 0.08f;   // past the arrival beat
            ZoneTime = ZoneDistance / NormalSpeed;
            lookFrom = lookTo = zones[index]; lookT = 1f;
            if (index > 0) { coastLeaving = true; coastBehind = Mathf.Max(coastBehind, 2000f); }
            AnnounceZone();
        }

        /// <summary>Moves to a few seconds (at normal speed) before the zone's end (testing).</summary>
        public void DebugSkipToEnd(float secondsBefore)
        {
            RunGuard.MarkPractice();
            ZoneDistance = Mathf.Max(0f, ZoneLength - secondsBefore * NormalSpeed);
            ZoneTime = ZoneDistance / NormalSpeed;
        }

        // ------------------------------------------------------------------ look

        // A copy of the current blended look, so a zone change mid-blend never jumps.
        Zone BlendSnapshot()
        {
            Zone z = new Zone();
            z.customLook = true;
            z.atmosphere = blendedAtmosphere;
            float t = Smooth(lookT);
            z.weather = lookTo.weather;
            z.wind = Mathf.Lerp(lookFrom.wind, lookTo.wind, t);
            z.seaState = Mathf.Lerp(lookFrom.seaState, lookTo.seaState, t);
            z.sunset = Mathf.Lerp(lookFrom.sunset, lookTo.sunset, t);
            z.ambientAurora = Mathf.Lerp(lookFrom.ambientAurora, lookTo.ambientAurora, t);
            Color[] a = SeaColors(lookFrom), b = SeaColors(lookTo);
            z.seaShallow = Color.Lerp(a[0], b[0], t); z.seaDeep = Color.Lerp(a[1], b[1], t);
            z.seaHorizon = Color.Lerp(a[2], b[2], t); z.seaNear = Color.Lerp(a[3], b[3], t);
            z.seaFoam = Color.Lerp(a[4], b[4], t); z.seaBio = Color.Lerp(a[5], b[5], t); z.seaBio2 = Color.Lerp(a[6], b[6], t);
            return z;
        }

        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        Color[] SeaColors(Zone z)
        {
            if (z == null || !z.customLook)
                return seaOriginal ?? new[] { Color.black, Color.black, Color.black, Color.black, Color.white, Color.white, Color.white };
            return new[] { z.seaShallow, z.seaDeep, z.seaHorizon, z.seaNear, z.seaFoam, z.seaBio, z.seaBio2 };
        }

        SkyController.AtmospherePreset Atmosphere(Zone z, SkyController sky)
        {
            return z != null && z.customLook ? z.atmosphere : sky.night;
        }

        void UpdateLook(GameManager game, bool playing)
        {
            SkyController sky = SkyController.Instance;
            if (sky == null) return;
            lookT = Mathf.Min(1f, lookT + Time.deltaTime / Mathf.Max(0.1f, lookBlendTime));
            float t = Smooth(lookT);

            blendedAtmosphere = SkyController.Lerp(Atmosphere(lookFrom, sky), Atmosphere(lookTo, sky), t);
            bool inMenu = game == null || game.State == GameState.Menu || game.State == GameState.Intro;
            sky.zoneLook = blendedAtmosphere;
            sky.zoneLookWeight = Mathf.MoveTowards(sky.zoneLookWeight, inMenu ? 0f : 1f, Time.deltaTime * 0.5f);

            if (playing)
            {
                // (The intro animates the sunset itself, so only drive it during play.)
                if (snapSunset) { sky.sunset = SunsetNow; snapSunset = false; }
                sky.sunset = Mathf.MoveTowards(sky.sunset, SunsetNow, Time.deltaTime * 0.12f);
                sky.ambientAurora = Mathf.Lerp(lookFrom.ambientAurora, lookTo.ambientAurora, t);
                WeatherManager weather = WeatherManager.Instance;
                // The weather turns together with the sky (toward the zone being blended in).
                if (weather != null) { weather.forceWeather = true; weather.forcedWeather = lookTo.weather; }
            }
            else if (inMenu)
            {
                WeatherManager weather = WeatherManager.Instance;
                if (weather != null) weather.forceWeather = false;
                sky.ambientAurora = Mathf.MoveTowards(sky.ambientAurora, zones[0].ambientAurora, Time.deltaTime * 0.3f);
                if (game != null && game.State == GameState.Menu) sky.sunset = Mathf.MoveTowards(sky.sunset, 0f, Time.deltaTime * 0.3f);
            }

            if (sea != null && seaOriginal != null)
            {
                Color[] a = SeaColors(lookFrom), b = SeaColors(lookTo);
                float w = sky.zoneLookWeight;
                sea.SetColor(ShallowId, Color.Lerp(seaOriginal[0], Color.Lerp(a[0], b[0], t), w));
                sea.SetColor(DeepId, Color.Lerp(seaOriginal[1], Color.Lerp(a[1], b[1], t), w));
                sea.SetColor(HorizonId, Color.Lerp(seaOriginal[2], Color.Lerp(a[2], b[2], t), w));
                sea.SetColor(NearId, Color.Lerp(seaOriginal[3], Color.Lerp(a[3], b[3], t), w));
                sea.SetColor(FoamId, Color.Lerp(seaOriginal[4], Color.Lerp(a[4], b[4], t), w));
                sea.SetColor(BioId, Color.Lerp(seaOriginal[5], Color.Lerp(a[5], b[5], t), w) * bioPulse);
                sea.SetColor(Bio2Id, Color.Lerp(seaOriginal[6], Color.Lerp(a[6], b[6], t), w) * bioPulse);
            }
        }

        void RestoreSea()
        {
            if (sea == null || seaOriginal == null) return;
            sea.SetColor(ShallowId, seaOriginal[0]); sea.SetColor(DeepId, seaOriginal[1]);
            sea.SetColor(HorizonId, seaOriginal[2]); sea.SetColor(NearId, seaOriginal[3]);
            sea.SetColor(FoamId, seaOriginal[4]); sea.SetColor(BioId, seaOriginal[5]); sea.SetColor(Bio2Id, seaOriginal[6]);
            if (sea.HasProperty(CalmZoneId)) sea.SetVector(CalmZoneId, calmZoneOriginal);
        }

        // ------------------------------------------------------------------ coast

        // The land doesn't move, the boat does: so once we leave the bay the coast
        // falls behind at the tide speed, and sinks as it nears the horizon.
        void UpdateCoast(bool playing)
        {
            if (!coastLeaving || coastGone || coast.Count == 0) return;
            float tide = OceanController.Instance != null ? OceanController.Instance.tideSpeed : 8f;
            if (playing) coastBehind += tide * Time.deltaTime;
            ApplyCoast();

            probeTimer -= Time.deltaTime;
            if (probeTimer <= 0f)
            {
                probeTimer = 15f;   // (each refresh is time-sliced, but still not free)
                if (ReflectionProbeRefresher.Instance != null) ReflectionProbeRefresher.Instance.Refresh();
            }

            if (coastBehind > 1600f)
            {
                coastGone = true;
                foreach (Transform t in coast) if (t != null) t.gameObject.SetActive(false);
                if (ReflectionProbeRefresher.Instance != null) ReflectionProbeRefresher.Instance.Refresh();
            }
        }

        void ApplyCoast()
        {
            float sink = Mathf.Max(0f, coastBehind - 120f) * coastSinkRate;
            Vector3 offset = new Vector3(0f, -sink, -coastBehind);
            for (int i = 0; i < coast.Count; i++)
                if (coast[i] != null) coast[i].position = coastStart[i] + offset;
            if (sea != null && sea.HasProperty(CalmZoneId))
                sea.SetVector(CalmZoneId, new Vector4(calmZoneOriginal.x, calmZoneOriginal.y - coastBehind, calmZoneOriginal.z, calmZoneOriginal.w));
        }

        void ResetCoast()
        {
            bool moved = coastBehind > 0f || coastGone;
            coastBehind = 0f; coastLeaving = false; coastGone = false;
            for (int i = 0; i < coast.Count; i++)
            {
                if (coast[i] == null) continue;
                coast[i].gameObject.SetActive(true);
                coast[i].position = coastStart[i];
            }
            if (sea != null && sea.HasProperty(CalmZoneId)) sea.SetVector(CalmZoneId, calmZoneOriginal);
            if (moved && ReflectionProbeRefresher.Instance != null) ReflectionProbeRefresher.Instance.Refresh();
        }

        // ------------------------------------------------------------------ the voyage

        static SkyController.AtmospherePreset Atmo(Color fog, float density, Color sky, Color equator, Color ground, Color light, float intensity)
        {
            return new SkyController.AtmospherePreset
            {
                fogColor = fog, fogDensity = density, ambientSky = sky, ambientEquator = equator,
                ambientGround = ground, lightColor = light, lightIntensity = intensity
            };
        }

        static EncounterWeight E(EncounterKind k, float w) { return new EncounterWeight(k, w); }

        /// <summary>The seven zones. Tuning notes are in docs/gameplay.md.</summary>
        public static Zone[] DefaultZones()
        {
            return new[]
            {
                new Zone
                {
                    name = "Lantern Bay", subtitle = "Find your way out of the harbour", length = 1800f,
                    tideSpeed = 8f, drainPerSecond = 0.0155f, orbValue = 1f / 30f, orbGap = 1.25f, orbReach = new Vector2(0.32f, 0.6f),
                    orbChain = new Vector2Int(3, 4), orbBreak = new Vector2(2.4f, 3.1f), wind = 0f, seaState = 1f,
                    fillerInterval = 1.25f, logChance = 0.3f, jellyChance = 0f,
                    encounters = new[] { E(EncounterKind.BowRiders, 1f), E(EncounterKind.MoonTerns, 1f), E(EncounterKind.TurtleSurfacing, 0.8f) }, encounterGap = 9f, hiddenOrbs = true,
                    customLook = false, weather = Weather.Calm, sunset = 0.85f, ambientAurora = 0f, scenerySet = 0,
                },
                new Zone
                {
                    name = "Glow Reef", subtitle = "Jellyfish blooms drift with the current", length = 2700f,
                    tideSpeed = 10f, drainPerSecond = 0.016f, orbValue = 1f / 30f, orbGap = 1.2f, orbReach = new Vector2(0.32f, 0.6f),
                    orbChain = new Vector2Int(4, 5), orbBreak = new Vector2(2.4f, 3.2f), wind = 0.1f, seaState = 1f,
                    fillerInterval = 1.05f, logChance = 0.15f, jellyChance = 0.12f,
                    encounters = new[] { E(EncounterKind.JellyBloom, 3f), E(EncounterKind.MoonWells, 2.5f), E(EncounterKind.TurtleSurfacing, 2f) }, encounterGap = 6.5f,
                    customLook = true, weather = Weather.Calm, sunset = 0.6f, ambientAurora = 0f, scenerySet = 1,
                    atmosphere = Atmo(new Color(0.03f, 0.13f, 0.15f), 0.0009f, new Color(0.12f, 0.42f, 0.46f), new Color(0.08f, 0.26f, 0.3f),
                                      new Color(0.02f, 0.05f, 0.05f), new Color(0.6f, 1f, 0.92f), 1.45f),
                    seaShallow = new Color(0f, 0.72f, 0.62f), seaDeep = new Color(0f, 0.08f, 0.1f), seaHorizon = new Color(0.03f, 0.26f, 0.28f),
                    seaNear = new Color(0f, 0.58f, 0.52f), seaFoam = new Color(0.55f, 1.2f, 0.9f),
                    seaBio = new Color(0.2f, 4.2f, 2.2f), seaBio2 = new Color(3.8f, 0.7f, 2.8f),
                },
                new Zone
                {
                    name = "Sunset Channel", subtitle = "Dolphin pods race the last of the sunset", length = 3900f,
                    tideSpeed = 12f, drainPerSecond = 0.0165f, orbValue = 1f / 30f, orbGap = 1.1f, orbReach = new Vector2(0.33f, 0.61f),
                    orbChain = new Vector2Int(4, 6), orbBreak = new Vector2(2.2f, 3.0f), wind = 0.3f, seaState = 1.15f,
                    fillerInterval = 0.9f, logChance = 0.3f, jellyChance = 0.05f,
                    encounters = new[] { E(EncounterKind.DolphinPod, 3f), E(EncounterKind.FlyingFish, 2.5f), E(EncounterKind.MantaGlide, 2f), E(EncounterKind.BowRiders, 0.7f), E(EncounterKind.JellyBloom, 0.8f) },
                    encounterGap = 5.5f,
                    customLook = true, weather = Weather.Calm, sunset = 0.45f, ambientAurora = 0f, scenerySet = 2,
                    atmosphere = Atmo(new Color(0.22f, 0.1f, 0.24f), 0.0009f, new Color(0.35f, 0.22f, 0.5f), new Color(0.5f, 0.24f, 0.32f),
                                      new Color(0.08f, 0.04f, 0.06f), new Color(1f, 0.6f, 0.45f), 1.4f),
                    seaShallow = new Color(0.3f, 0.07f, 0.4f), seaDeep = new Color(0.05f, 0.008f, 0.11f), seaHorizon = new Color(0.62f, 0.2f, 0.32f),
                    seaNear = new Color(0.2f, 0.05f, 0.32f), seaFoam = new Color(1.1f, 0.72f, 0.55f),
                    seaBio = new Color(4.2f, 1.6f, 0.4f), seaBio2 = new Color(4.0f, 0.4f, 2.6f),
                },
                new Zone
                {
                    name = "Orca Strait", subtitle = "A pod of orcas is hunting", length = 4500f,
                    tideSpeed = 14f, drainPerSecond = 0.0175f, orbValue = 1f / 30f, orbGap = 1.0f, orbReach = new Vector2(0.34f, 0.62f),
                    orbChain = new Vector2Int(5, 6), orbBreak = new Vector2(2.3f, 3.1f), wind = 0.45f, seaState = 1.3f,
                    fillerInterval = 0.85f, logChance = 0.1f, jellyChance = 0.04f,
                    encounters = new[] { E(EncounterKind.OrcaHunt, 3f), E(EncounterKind.FrozenShip, 2f), E(EncounterKind.OrcaWaveWash, 2f), E(EncounterKind.DolphinPod, 1f) },
                    encounterGap = 4.5f,
                    customLook = true, weather = Weather.Calm, sunset = 0.15f, ambientAurora = 0f, scenerySet = 3,
                    atmosphere = Atmo(new Color(0.06f, 0.08f, 0.2f), 0.0008f, new Color(0.3f, 0.36f, 0.72f), new Color(0.18f, 0.2f, 0.42f),
                                      new Color(0.03f, 0.04f, 0.07f), new Color(0.75f, 0.86f, 1.1f), 1.7f),
                    seaShallow = new Color(0.08f, 0.52f, 0.88f), seaDeep = new Color(0.01f, 0.03f, 0.13f), seaHorizon = new Color(0.12f, 0.18f, 0.45f),
                    seaNear = new Color(0.05f, 0.45f, 0.8f), seaFoam = new Color(0.9f, 1.0f, 1.2f),
                    seaBio = new Color(0.6f, 2.6f, 4.6f), seaBio2 = new Color(2.6f, 0.7f, 4.4f),
                },
                new Zone
                {
                    name = "Storm Reach", subtitle = "Humpbacks feed beneath the storm", length = 5100f,
                    tideSpeed = 16f, drainPerSecond = 0.0182f, orbValue = 1f / 30f, orbGap = 0.95f, orbReach = new Vector2(0.35f, 0.63f),
                    orbChain = new Vector2Int(5, 7), orbBreak = new Vector2(2.2f, 3.0f), wind = 0.8f, seaState = 1f,
                    fillerInterval = 0.75f, logChance = 0.25f, jellyChance = 0.06f,
                    encounters = new[] { E(EncounterKind.HumpbackLunge, 3f), E(EncounterKind.StormOarfish, 2.5f), E(EncounterKind.LionsMane, 2f), E(EncounterKind.GiantWhale, 1f), E(EncounterKind.OrcaHunt, 0.8f) },
                    encounterGap = 3.8f,
                    customLook = true, weather = Weather.Storm, sunset = 0f, ambientAurora = 0f, scenerySet = 4,
                    atmosphere = Atmo(new Color(0.05f, 0.06f, 0.1f), 0.0012f, new Color(0.1f, 0.13f, 0.24f), new Color(0.07f, 0.08f, 0.14f),
                                      new Color(0.02f, 0.02f, 0.03f), new Color(0.6f, 0.7f, 0.95f), 0.9f),
                    seaShallow = new Color(0.1f, 0.3f, 0.62f), seaDeep = new Color(0.01f, 0.02f, 0.08f), seaHorizon = new Color(0.14f, 0.12f, 0.3f),
                    seaNear = new Color(0.07f, 0.28f, 0.56f), seaFoam = new Color(0.8f, 0.95f, 1.25f),
                    seaBio = new Color(0.6f, 2.8f, 5.2f), seaBio2 = new Color(3.8f, 0.7f, 5.0f),
                },
                new Zone
                {
                    name = "Aurora Deep", subtitle = "Everything that lives in the sea, under the lights", length = 5700f,
                    tideSpeed = 18f, drainPerSecond = 0.0187f, orbValue = 1f / 30f, orbGap = 0.9f, orbReach = new Vector2(0.36f, 0.64f),
                    orbChain = new Vector2Int(6, 7), orbBreak = new Vector2(2.2f, 3.0f), wind = 0.55f, seaState = 1.35f,
                    fillerInterval = 0.7f, logChance = 0.2f, jellyChance = 0.06f,
                    encounters = new[]
                    {
                        E(EncounterKind.OrcaHunt, 2f), E(EncounterKind.GlassSquid, 3f), E(EncounterKind.HumpbackLunge, 2f), E(EncounterKind.DolphinPod, 2f), E(EncounterKind.JellyBloom, 1.5f),
                        E(EncounterKind.OrcaWaveWash, 1.5f), E(EncounterKind.MantaGlide, 1f), E(EncounterKind.LionsMane, 1f), E(EncounterKind.TurtleSurfacing, 1f),
                        E(EncounterKind.GiantWhale, 0.6f),
                    },
                    encounterGap = 3f,
                    customLook = true, weather = Weather.Aurora, sunset = 0f, ambientAurora = 1f, scenerySet = 5,
                    atmosphere = Atmo(new Color(0.05f, 0.08f, 0.17f), 0.0008f, new Color(0.26f, 0.42f, 0.58f), new Color(0.2f, 0.18f, 0.4f),
                                      new Color(0.03f, 0.05f, 0.06f), new Color(0.75f, 1f, 0.95f), 1.6f),
                    seaShallow = new Color(0.03f, 0.62f, 0.55f), seaDeep = new Color(0.01f, 0.04f, 0.1f), seaHorizon = new Color(0.2f, 0.12f, 0.4f),
                    seaNear = new Color(0.02f, 0.52f, 0.48f), seaFoam = new Color(0.8f, 1.15f, 1.0f),
                    seaBio = new Color(0.3f, 4.4f, 2.0f), seaBio2 = new Color(4.2f, 0.6f, 3.4f),
                },
                // The finale: the moon sinks, the water turns ink-dark and the light comes from the creatures themselves.
                // Until its own creatures and scenery exist it borrows deep-sea encounters and Aurora Deep's scenery (set 5).
                new Zone
                {
                    name = "Kraken Hollow", subtitle = "Something vast is waking in the dark", length = 6300f,
                    tideSpeed = 19f, drainPerSecond = 0.0192f, orbValue = 1f / 30f, orbGap = 0.88f, orbReach = new Vector2(0.37f, 0.65f),
                    orbChain = new Vector2Int(6, 8), orbBreak = new Vector2(2.2f, 3.0f), wind = 0.3f, seaState = 1.45f,
                    fillerInterval = 0.7f, logChance = 0.2f, jellyChance = 0f,
                    encounters = new[]
                    {
                        E(EncounterKind.Ringlets, 3f), E(EncounterKind.BlackSmokers, 2.5f), E(EncounterKind.DeepReacher, 2.5f), E(EncounterKind.Inkjets, 2f),
                        E(EncounterKind.Mimics, 1f), E(EncounterKind.Dumbos, 0.8f),
                    },
                    encounterGap = 3.2f,
                    customLook = true, weather = Weather.Calm, sunset = 0f, ambientAurora = 0f, scenerySet = HollowScenery.SetIndex,
                    atmosphere = Atmo(new Color(0.05f, 0.02f, 0.1f), 0.001f, new Color(0.22f, 0.12f, 0.4f), new Color(0.12f, 0.06f, 0.22f),
                                      new Color(0.03f, 0.01f, 0.05f), new Color(0.7f, 0.6f, 1f), 1.1f),
                    seaShallow = new Color(0.14f, 0.05f, 0.36f), seaDeep = new Color(0.01f, 0.004f, 0.04f), seaHorizon = new Color(0.2f, 0.06f, 0.3f),
                    seaNear = new Color(0.1f, 0.04f, 0.3f), seaFoam = new Color(1f, 0.8f, 1.3f),
                    seaBio = new Color(0.4f, 1.8f, 5f), seaBio2 = new Color(4.6f, 0.5f, 3f),
                },
            };
        }
    }
}
