// PacingDirector: the rhythm inside a zone.
//
// A zone is a script of beats placed at distance marks, so something new
// happens every 20-30 s instead of one long stretch of the same. One
// challenge per zone, and both of the zone's sea events:
//
//   Arrival   0%   banner, calm water, no new hazards (not in Lantern Bay)
//   Teach     5%   the zone's signature creature, on its own
//   Activity 14%   an optional challenge (activities plug in here)
//   SeaEvent 30%   something the sea does to you (sea events plug in here)
//   Hunt     44%   mixed creatures, shorter gaps between encounters
//   Swarm    56%   the most hunters at once
//   SeaEvent 68%   a sea event of the other kind (the zone's own / roaming)
//   Hunt     80%
//   Approach 93%   calm before the zone's end (the boss waits here)
//
// Each sea-event beat draws the next of the zone's sea events
// (SeaEventDirector); zones without events run ordinary encounters. Mark is the
// index of the current scripted beat, so a director can tell a second
// SeaEvent beat from the first one coming back after a breather.
//
// It also watches how the run is going. Struggling (three hits in 20 s, or the
// light under 30%) slips in a BREATHER: no new encounters for a few seconds and
// a long, easy orb chain. Cruising (strong light, no hit for 40 s) shortens the
// gaps. The music follows Intensity.
//
// Added at runtime by RunSystems.

using System;
using UnityEngine;

namespace StarlitTides
{
    public enum Beat { Arrival, Teach, Activity, SeaEvent, Hunt, Swarm, Approach, Breather }

    public class PacingDirector : MonoBehaviour
    {
        public static PacingDirector Instance { get; private set; }

        /// <summary>Raised when the beat changes (including breathers).</summary>
        public static event Action<Beat> OnBeatStarted;

        [Serializable]
        public struct BeatMark
        {
            public Beat beat;
            [Range(0f, 1f)] public float at;
            public BeatMark(Beat b, float a) { beat = b; at = a; }
        }

        [Tooltip("The zone's beats, in order, at fractions of its length.")]
        public BeatMark[] script =
        {
            new BeatMark(Beat.Arrival, 0f), new BeatMark(Beat.Teach, 0.05f), new BeatMark(Beat.Activity, 0.14f),
            new BeatMark(Beat.SeaEvent, 0.3f), new BeatMark(Beat.Hunt, 0.44f), new BeatMark(Beat.Swarm, 0.56f),
            new BeatMark(Beat.SeaEvent, 0.68f), new BeatMark(Beat.Hunt, 0.8f), new BeatMark(Beat.Approach, 0.93f),
        };

        [Header("Gaps between encounters (x the zone's gap)")]
        public float huntGap = 0.65f;
        public float swarmGap = 0.4f;
        [Tooltip("Gap multiplier while the player is cruising.")]
        public float cruisingGap = 0.8f;

        [Header("Breathers")]
        public float breatherSeconds = 9f;
        [Tooltip("Seconds between two breathers at least.")]
        public float breatherCooldown = 75f;
        [Tooltip("Hits within the window that count as struggling.")]
        public int struggleHits = 3;
        public float hitWindow = 20f;
        [Range(0f, 1f)] public float struggleLight = 0.3f;
        [Range(0f, 1f)] public float cruiseLight = 0.75f;
        public float cruiseQuiet = 40f;

        /// <summary>The beat now (Breather while one runs).</summary>
        public Beat Beat { get; private set; }
        /// <summary>The script's beat for where the boat is, breather or not.</summary>
        public Beat ScriptedBeat { get; private set; }

        public bool AllowEncounters
        {
            get
            {
                if (Beat == Beat.Arrival || Beat == Beat.Approach || Beat == Beat.Breather) return false;
                SeaEventDirector events = SeaEventDirector.Instance;
                ActivityDirector activities = ActivityDirector.Instance;
                // A sea event (or a focused activity) is the challenge while it runs.
                ObstacleCourse course = ObstacleCourse.Instance;
                return (events == null || !events.HoldsEncounters) && (activities == null || !activities.HoldsEncounters)
                    && (course == null || !course.HoldsEncounters);
            }
        }
        public bool TeachOnly { get { return Beat == Beat.Teach; } }
        public float EncounterGapMul
        {
            get
            {
                float k = Beat == Beat.Hunt ? huntGap : Beat == Beat.Swarm ? swarmGap : 1f;
                ActivityDirector activities = ActivityDirector.Instance;
                if (activities != null) k *= activities.EncounterGapMul;
                return Cruising ? k * cruisingGap : k;
            }
        }
        /// <summary>One more hunter may strike at once in the swarm (not in Lantern Bay).</summary>
        public int ExtraStrikers { get { VoyageDirector v = VoyageDirector.Instance; return Beat == Beat.Swarm && v != null && v.Stage > 0 ? 1 : 0; } }

        /// <summary>How tense the moment is, 0..1 (the music follows it).</summary>
        public float Intensity { get; private set; }

        public bool Struggling
        {
            get
            {
                LightMeter light = Meter;
                return recentHits >= struggleHits || (light != null && light.Value < struggleLight);
            }
        }

        public bool Cruising
        {
            get
            {
                GameManager game = GameManager.Instance;
                LightMeter light = Meter;
                return light != null && game != null && game.RunTime > 30f
                    && light.Value > cruiseLight && Time.time - lastHit > cruiseQuiet;
            }
        }

        static LightMeter Meter { get { GameManager g = GameManager.Instance; return g != null ? g.lightMeter : null; } }

        int lastStage = -1;
        float breatherUntil = -1f, lastBreather = -999f, lastHit = -999f;
        readonly float[] hitTimes = new float[8];
        int hitCount, recentHits;
        LightMeter subscribed;

        void Awake() { Instance = this; }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (subscribed != null) subscribed.OnDamaged -= HandleHit;
        }

        void OnEnable() { GameManager.OnRunStarted += ResetPacing; GameManager.OnRevived += ResetPacing; }
        void OnDisable() { GameManager.OnRunStarted -= ResetPacing; GameManager.OnRevived -= ResetPacing; }

        void ResetPacing()
        {
            lastStage = -1;
            breatherUntil = -1f; lastBreather = -999f; lastHit = -999f;
            hitCount = 0; recentHits = 0;
            Beat = ScriptedBeat = Beat.Teach;
        }

        void HandleHit(float amount)
        {
            lastHit = Time.time;
            hitTimes[hitCount % hitTimes.Length] = Time.time;
            hitCount++;
        }

        void Update()
        {
            LightMeter meter = Meter;
            if (meter != subscribed)
            {
                if (subscribed != null) subscribed.OnDamaged -= HandleHit;
                subscribed = meter;
                if (subscribed != null) subscribed.OnDamaged += HandleHit;
            }

            GameManager game = GameManager.Instance;
            VoyageDirector voyage = VoyageDirector.Instance;
            bool playing = game != null && game.IsPlaying;
            Intensity = Mathf.MoveTowards(Intensity, playing ? TargetIntensity() : 0f, Time.deltaTime * 0.2f);
            if (!playing || voyage == null) return;

            recentHits = 0;
            for (int i = 0; i < Mathf.Min(hitCount, hitTimes.Length); i++)
                if (Time.time - hitTimes[i] < hitWindow) recentHits++;

            if (voyage.Stage != lastStage)
            {
                lastStage = voyage.Stage;
                breatherUntil = -1f;
            }

            ScriptedBeat = ScriptBeat(voyage);

            bool breathing = Time.time < breatherUntil;
            if (!breathing && Struggling && CanBreathe() && Time.time - lastBreather > breatherCooldown) { StartBreather(); breathing = true; }

            Beat next = breathing ? Beat.Breather : ScriptedBeat;
            if (next != Beat) { Beat = next; Announce(next); }
        }

        /// <summary>Index into the script of the current scripted beat.</summary>
        public int Mark { get; private set; }

        Beat ScriptBeat(VoyageDirector voyage)
        {
            float progress = voyage.ZoneProgress;
            Beat beat = Beat.Teach;
            Mark = 0;
            for (int i = 0; i < script.Length; i++)
                if (progress >= script[i].at) { beat = script[i].beat; Mark = i; }
            // Lantern Bay opens with the intro and its grace period instead of an arrival.
            if (beat == Beat.Arrival && voyage.Stage == 0) beat = Beat.Teach;
            return beat;
        }

        // Breathers only break up the busy beats, and never mid-encounter.
        bool CanBreathe()
        {
            if (ScriptedBeat == Beat.Arrival || ScriptedBeat == Beat.Approach) return false;
            EncounterDirector encounters = EncounterDirector.Instance;
            SeaEventDirector events = SeaEventDirector.Instance;
            return (encounters == null || !encounters.Busy) && (events == null || !events.Busy);
        }

        void StartBreather()
        {
            breatherUntil = Time.time + breatherSeconds;
            lastBreather = Time.time;
            if (OrbSpawner.Instance != null) OrbSpawner.Instance.RequestRewardChain();
        }

        float TargetIntensity()
        {
            switch (Beat)
            {
                case Beat.Arrival: return 0.1f;
                case Beat.Teach: return 0.35f;
                case Beat.Activity: return 0.45f;
                case Beat.SeaEvent: return 0.55f;
                case Beat.Hunt: return 0.75f;
                case Beat.Swarm: return 1f;
                case Beat.Approach: return 0.3f;
                default: return 0.15f;
            }
        }

        void Announce(Beat beat)
        {
            if (OnBeatStarted != null) OnBeatStarted(beat);
            HudView hud = HudView.Instance;
            VoyageDirector voyage = VoyageDirector.Instance;
            // Lantern Bay keeps its beats quiet: its "hunt" is a few dolphins.
            if (hud == null || voyage == null || voyage.Stage == 0) return;
            switch (beat)
            {
                case Beat.Hunt: hud.PopupIfQuiet("The hunters are gathering", 2f); break;
                case Beat.Swarm: hud.PopupIfQuiet("<color=#FF9A7A>The sea is swarming</color>", 1f); break;
                case Beat.Approach: hud.PopupIfQuiet("Calm water ahead", 2f); break;
                case Beat.Breather: hud.PopupIfQuiet("The sea settles for a moment", 2f); break;
            }
        }
    }
}
