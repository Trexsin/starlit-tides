// Activity: an optional challenge with a reward.
// ActivityDirector: offers two per zone.
//
// When PacingDirector reaches one of the zone's activity beats, a beacon (a pillar of
// light with a ring on the water) appears ahead, coloured by the activity, and
// the progress bar names it. Sail into the beacon to take the challenge on;
// sail past and it's gone. Lantern Bay always opens with Lantern Gates
// (the tutorial); after that activities come from a shuffled deck, so a run sees
// each before any repeats.
//
//   Lantern Gates   sail through 7 floating gates
//   Hold the Light  stay inside a drifting moon ring while it charges
//   Lost Lanterns   relight paper lanterns; they follow you; bring them home
//   Marked Hunter   three gold-marked hunters: stun them or outlast them
//
// The full reward is light, points and a third of a level, and a prize that the
// beacon names (SeaPrizes), so there is a reason to steer for it. Activities use the same tools
// as sea events (SeaEventDirector's helpers, their own EventProps).
//
// Added at runtime by RunSystems.

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public abstract class Activity
    {
        public abstract string Title { get; }
        /// <summary>What the beacon promises.</summary>
        public abstract string Offer { get; }
        public abstract Color Tint { get; }
        /// <summary>No creature encounters start while it runs.</summary>
        public virtual bool HoldsEncounters { get { return false; } }
        /// <summary>No formations (walls of islands, sliding doors) are laid while this is true: the challenge needs a
        /// clear way to sail.</summary>
        public virtual bool NeedsOpenSea { get { return false; } }
        /// <summary>Encounter gaps multiplier while it runs (below 1 = more creatures).</summary>
        public virtual float EncounterGapMul { get { return 1f; } }

        public abstract IEnumerator Run(ActivityDirector d);
        public virtual void Cleanup(ActivityDirector d) { }
    }

    public class ActivityDirector : MonoBehaviour
    {
        public static ActivityDirector Instance { get; private set; }
        public static event Action<Activity> OnActivityStarted;
        public static event Action<Activity, bool> OnActivityEnded;

        [Tooltip("How close (metres) the boat must come to the beacon to start the activity.")]
        public float beaconRadius = 4.5f;

        public Activity Current { get; private set; }
        public Activity Offered { get; private set; }
        public bool Busy { get { return Current != null; } }
        public bool HoldsEncounters { get { return Current != null && Current.HoldsEncounters; } }
        public bool NeedsOpenSea { get { return Current != null && Current.NeedsOpenSea; } }
        public float EncounterGapMul { get { return Current != null ? Current.EncounterGapMul : 1f; } }
        /// <summary>Set by the activity before it ends: did the player succeed?</summary>
        public bool Succeeded { get; set; }
        /// <summary>What the beacon promises on top of the pay, for an activity that succeeds.</summary>
        public Prize PrizeOffered { get; private set; }
        static readonly Prize[] Prizes = { Prize.Ward, Prize.Starburst, Prize.Bright, Prize.Calm, Prize.Recharge, Prize.Fill };

        static readonly Func<Activity>[] Deck =
        {
            () => new LanternGates(), () => new HoldTheLight(), () => new LostLanterns(), () => new MarkedHunter(),
        };

        readonly List<int> order = new List<int>();
        int drawn;
        int lastBeat = -1;   // stage and script mark of the last activity beat handled
        Coroutine running;
        EventProps props;

        // the beacon on offer
        Vector3 beaconPos;
        EventProps.Prop beaconColumn;
        List<EventProps.Prop> beaconRing;

        void Awake() { Instance = this; props = gameObject.AddComponent<EventProps>(); }
        void OnDestroy() { if (Instance == this) Instance = null; }

        void OnEnable()
        {
            PacingDirector.OnBeatStarted += HandleBeat;
            GameManager.OnRunStarted += ResetDirector;
            GameManager.OnRevived += HandleRevived;
            GameManager.OnStateChanged += HandleState;
        }

        void OnDisable()
        {
            PacingDirector.OnBeatStarted -= HandleBeat;
            GameManager.OnRunStarted -= ResetDirector;
            GameManager.OnRevived -= HandleRevived;
            GameManager.OnStateChanged -= HandleState;
        }

        void ResetDirector()
        {
            StopActivity();
            ClearOffer();
            order.Clear(); drawn = 0; lastBeat = -1;
        }

        void HandleRevived() { StopActivity(); ClearOffer(); lastBeat = -1; }

        void HandleState(GameState state)
        {
            if (state != GameState.Playing && state != GameState.Paused && state != GameState.LevelUp) { StopActivity(); ClearOffer(); }
        }

        void HandleBeat(Beat beat)
        {
            VoyageDirector v = VoyageDirector.Instance;
            if (beat != Beat.Activity || v == null || Busy || Offered != null) return;
            int key = v.Stage * 100 + (PacingDirector.Instance != null ? PacingDirector.Instance.Mark : 0);
            if (key == lastBeat) return;
            bool firstOfZone = lastBeat / 100 != v.Stage || lastBeat < 0;
            lastBeat = key;
            MakeOffer(Draw(v.Stage, firstOfZone));
        }

        Activity Draw(int stage, bool firstOfZone)
        {
            if (stage == 0 && firstOfZone) return new LanternGates();   // the tutorial
            if (order.Count == 0)
                for (int i = 0; i < Deck.Length; i++) order.Insert(GameRandom.Encounter.Range(0, order.Count + 1), i);
            Activity a = Deck[order[drawn % order.Count]]();
            drawn++;
            return a;
        }

        void MakeOffer(Activity a)
        {
            Offered = a;
            PrizeOffered = SeaPrizes.Offered(Prizes[GameRandom.Encounter.Range(0, Prizes.Length)]);
            float half = SeaEventDirector.Lane * 0.5f, x = GameRandom.Encounter.Range(-half, half);
            beaconPos = new Vector3(OpenWater(x, SeaEventDirector.SpawnZ, 2.5f, 4f, -half * 1.4f, half * 1.4f), 0f, SeaEventDirector.SpawnZ);
            Color c = a.Tint;
            beaconColumn = props.Column(beaconPos, new Color(c.r * 1.6f, c.g * 1.6f, c.b * 1.6f), 0.55f, 16f, 0f);
            beaconRing = props.Ring(beaconPos, beaconRadius - 0.5f, new Color(c.r * 2f, c.g * 2f, c.b * 2f), 0f, 14);
            if (VoyageHud.Instance != null) VoyageHud.Instance.SetActivity(a.Title.ToUpper() + " AHEAD  •  sail into the beacon  •  PRIZE: " + SeaPrizes.Coloured(PrizeOffered), c);
        }

        void ClearOffer()
        {
            if (beaconColumn != null) props.Kill(beaconColumn);
            if (beaconRing != null) foreach (var p in beaconRing) props.Kill(p);
            beaconColumn = null; beaconRing = null;
            if (Offered != null && !Busy && VoyageHud.Instance != null) VoyageHud.Instance.SetActivity("", Color.white);
            Offered = null;
        }

        void Update()
        {
            GameManager game = GameManager.Instance;
            if (Offered == null || game == null || !game.IsPlaying) return;
            beaconPos += Vector3.back * SeaEventDirector.Tide * Time.deltaTime;   // (the props drift the same way)
            Vector3 off = beaconPos - new Vector3(SeaEventDirector.BoatX, 0f, SeaEventDirector.BoatZ);
            if (off.magnitude < beaconRadius) { Activity a = Offered; ClearOffer(); Begin(a); return; }
            if (off.z < -6f) ClearOffer();   // sailed past: maybe next zone
        }

        void Begin(Activity a)
        {
            Current = a;
            Succeeded = false;
            if (a.NeedsOpenSea && ObstacleCourse.Instance != null) ObstacleCourse.Instance.StandDown();
            SeaEventDirector.Burst(new Vector3(SeaEventDirector.BoatX, 0.5f, SeaEventDirector.BoatZ));
            if (HudView.Instance != null) HudView.Instance.Popup("<color=#" + ColorUtility.ToHtmlStringRGB(a.Tint) + ">" + a.Title.ToUpper() + "</color>");
            if (OnActivityStarted != null) OnActivityStarted(a);
            running = StartCoroutine(Wrap(a));
        }

        IEnumerator Wrap(Activity a)
        {
            yield return a.Run(this);
            running = null;
            Finish();
        }

        void Finish()
        {
            Activity a = Current;
            if (a == null) return;
            a.Cleanup(this);
            props.Clear();
            Current = null;
            if (Succeeded && PrizeOffered != Prize.None && SeaEventDirector.Instance != null) SeaEventDirector.Instance.WinPrize(PrizeOffered);
            PrizeOffered = Prize.None;
            if (VoyageHud.Instance != null) VoyageHud.Instance.SetActivity("", Color.white);
            if (OnActivityEnded != null) OnActivityEnded(a, Succeeded);
        }

        void StopActivity()
        {
            if (running != null) StopCoroutine(running);
            running = null;
            Finish();
        }

        /// <summary>Starts an activity now (testing): 0 gates, 1 hold, 2 lanterns, 3 hunter.</summary>
        public void DebugStart(int index)
        {
            StopActivity();
            ClearOffer();
            Begin(Deck[Mathf.Clamp(index, 0, Deck.Length - 1)]());
        }

        /// <summary>Puts a beacon ahead now (testing).</summary>
        public void DebugOffer(int index)
        {
            StopActivity();
            ClearOffer();
            MakeOffer(Deck[Mathf.Clamp(index, 0, Deck.Length - 1)]());
        }

        public Vector3 BeaconPosition { get { return beaconPos; } }

        // ------------------------------------------------------------------ tools

        public EventProps Props { get { return props; } }

        public void Status(string text, Color color)
        {
            if (VoyageHud.Instance != null) VoyageHud.Instance.SetActivity(text, color);
        }

        /// <summary>A place across the lane for something to sail to, as near to x as there is open water for it (within
        /// lo..hi), and keeps that water free of obstacles from now on.</summary>
        public static float OpenWater(float x, float z, float halfX, float halfZ, float lo, float hi)
        {
            OrbPlacement.ClearX(ref x, z, halfX, halfZ, lo, hi);
            if (ObstacleCourse.Instance != null) ObstacleCourse.Instance.Reserve(new Vector3(x, 0f, z), halfX + 0.6f, halfZ + 1f);
            return x;
        }

        /// <summary>A share of the XP the current level needs (0.25 = a quarter of a level).</summary>
        public static void BonusXp(float share)
        {
            LevelSystem levels = LevelSystem.Instance;
            if (levels != null) levels.AddXp(levels.XpToNext * share);
        }

        /// <summary>XP share for completing an activity in full.</summary>
        public const float ActivityXp = 0.35f;
    }
}
