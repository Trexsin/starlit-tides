// SeaEventDirector: runs the zone's sea events.
//
// PacingDirector starts two sea-event beats a zone. One of them (which is random)
// plays an event of the zone's own (Decks below), the other a roaming event
// (Roaming: RoamingEvents.cs), which can turn up in any zone and doesn't repeat
// until all of them have been. Events not met lately, in this run or the ones
// before, come first (not on a Daily Voyage, which is the same for everyone).
// If a creature encounter is still on, the event waits for it (up to 10 s).
// A banner names the event and its prize (SeaPrizes); the objective line says
// what to do, then how it is going.
//
// It also gives events their tools: orbs, glowing props that drift with the sea
// (EventProps: lanterns, spawn motes, fish), ripples, hazards that hit through
// the normal hit rules, ice floes, rewards. Every prop is cleared when the event
// ends or the run stops. Activities (ActivityDirector) use the same tools.
//
// Added at runtime by RunSystems.

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class SeaEventDirector : MonoBehaviour
    {
        public static SeaEventDirector Instance { get; private set; }
        public static event Action<SeaEvent> OnEventStarted;
        public static event Action<SeaEvent> OnEventEnded;

        public const float SpawnZ = 112f;

        [Tooltip("Seconds between the sea's own strikes at the boat while an event runs: at the start (x) to the end of Aurora Deep (y). Follows AttackDirector.Heat.")]
        public Vector2 lashInterval = new Vector2(9f, 2.6f);
        [Tooltip("Light lost to one of those strikes (before the hazard multiplier).")]
        public float lashDamage = 0.11f;
        [Tooltip("Every event and boss hazard (bolts, meteors, lashes, breaches) hits this much harder: at the start (x) to the end of Aurora Deep (y), +0.2 each later voyage.")]
        public Vector2 hazardDamageMul = new Vector2(1f, 2.2f);

        public float HazardDamageMul { get { return Mathf.Lerp(hazardDamageMul.x, hazardDamageMul.y, AttackDirector.Heat) + AttackDirector.Voyages * 0.2f; } }

        public SeaEvent Current { get; private set; }
        public bool Busy { get { return Current != null; } }
        public bool HoldsEncounters { get { return Current != null && Current.HoldsEncounters; } }
        /// <summary>Hits the boat took since the current event started.</summary>
        public int HitsThisEvent { get; private set; }
        /// <summary>Orbs caught since the current event started.</summary>
        public int CaughtThisEvent { get; private set; }
        /// <summary>Hits that still leave the prize within reach: none in the first two zones, one after that.</summary>
        public int HitsAllowed { get { VoyageDirector v = VoyageDirector.Instance; return v != null && v.Stage >= 2 ? 1 : 0; } }
        /// <summary>The prize the current event is played for.</summary>
        public Prize PrizeOffered { get; private set; }

        // Each zone's deck, by zone name. Zones without one run ordinary encounters in the beat.
        static Dictionary<string, Func<SeaEvent>[]> Decks()
        {
            return new Dictionary<string, Func<SeaEvent>[]>
            {
                { "Lantern Bay", new Func<SeaEvent>[] { () => new LanternFestival(), () => new FogRollIn() } },
                { "Glow Reef", new Func<SeaEvent>[] { () => new CoralSpawning(), () => new JellySwarm() } },
                { "Sunset Channel", new Func<SeaEvent>[] { () => new RogueWave(), () => new BaitBall() } },
                { "Orca Strait", new Func<SeaEvent>[] { () => new Whirlpool(), () => new IceFloeMaze() } },
                { "Storm Reach", new Func<SeaEvent>[] { () => new LightningStrikes(), () => new GiantSwells() } },
                { "Aurora Deep", new Func<SeaEvent>[] { () => new MeteorShower(), () => new NewMoon() } },
                { "Kraken Hollow", new Func<SeaEvent>[] { () => new ArgonautDrift(), () => new InkTide(), () => new TheWatcher() } },
            };
        }

        // Events that can turn up in any zone.
        static readonly Func<SeaEvent>[] Roaming =
        {
            () => new ShellGame(), () => new SilverShoal(), () => new LostCalf(), () => new StarGeodes(),
            () => new MoonlitMarket(), () => new LightThief(), () => new CursedTreasure(),
        };

        readonly Dictionary<string, Func<SeaEvent>[]> decks = Decks();
        readonly List<string> met = new List<string>();   // events by type, the latest last
        readonly HashSet<string> metThisRun = new HashSet<string>();
        const string MetKey = "ST_EventsMet";
        int slotStage = -1, slot;
        bool roamingFirst;

        Coroutine running, lashing;
        bool pending;
        float pendingSince;
        int lastBeat = -1;   // stage and script mark of the last sea-event beat handled

        EventProps props;
        public EventProps Props { get { return props; } }

        void Awake() { Instance = this; props = gameObject.AddComponent<EventProps>(); }
        void OnDestroy() { if (Instance == this) Instance = null; }

        void OnEnable()
        {
            PacingDirector.OnBeatStarted += HandleBeat;
            GameManager.OnRunStarted += ResetDirector;
            GameManager.OnRevived += HandleRevived;
            GameManager.OnStateChanged += HandleState;
            BoatController.OnHit += HandleHit;
            Orb.OnCollected += HandleOrb;
        }

        void OnDisable()
        {
            PacingDirector.OnBeatStarted -= HandleBeat;
            GameManager.OnRunStarted -= ResetDirector;
            GameManager.OnRevived -= HandleRevived;
            GameManager.OnStateChanged -= HandleState;
            BoatController.OnHit -= HandleHit;
            Orb.OnCollected -= HandleOrb;
        }

        void Start()
        {
            EncounterDirector e = EncounterDirector.Instance;
            if (e != null && e.moonJelly != null) PoolManager.Prewarm(e.moonJelly, 40);
        }

        void HandleHit(Obstacle o) { if (Busy) HitsThisEvent++; }
        void HandleOrb(Orb orb) { if (Busy) CaughtThisEvent++; }

        void ResetDirector()
        {
            StopEvent();
            StopAllCoroutines();   // (a prize still on its way)
            SeaPrizes.Clear();
            met.Clear();
            metThisRun.Clear();
            if (!DailyVoyage.IsDailyRun) met.AddRange(PlayerPrefs.GetString(MetKey, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            slotStage = -1;
            pending = false; lastBeat = -1;
        }

        // The zone's events come round again (what was met this run is remembered).
        void HandleRevived()
        {
            StopEvent();
            slotStage = -1;
            pending = false; lastBeat = -1;
        }

        void HandleState(GameState state)
        {
            if (state != GameState.Playing && state != GameState.Paused && state != GameState.LevelUp) { StopEvent(); pending = false; }
        }

        void HandleBeat(Beat beat)
        {
            VoyageDirector v = VoyageDirector.Instance;
            if (beat != Beat.SeaEvent || v == null) return;
            int key = v.Stage * 100 + (PacingDirector.Instance != null ? PacingDirector.Instance.Mark : 0);
            if (key == lastBeat) return;
            lastBeat = key;   // one event per sea-event beat (not again when a breather ends)
            pending = true;
            pendingSince = Time.time;
        }

        void Update()
        {
            GameManager game = GameManager.Instance;
            SeaPrizes.Tick(transform, game != null && game.IsPlaying);
            ShowProgress();
            if (!pending || game == null || !game.IsPlaying || Busy) return;

            // Let a running encounter finish first.
            EncounterDirector enc = EncounterDirector.Instance;
            if (enc != null && enc.Busy && Time.time - pendingSince < 10f) return;
            // ...and a set piece of the obstacle course.
            ObstacleCourse course = ObstacleCourse.Instance;
            if (course != null && course.HoldsEncounters && Time.time - pendingSince < 40f) return;
            pending = false;
            SeaEvent e = Draw();
            if (e != null) Begin(e);
        }

        SeaEvent Draw()
        {
            VoyageDirector v = VoyageDirector.Instance;
            if (v == null) return null;
            if (v.Stage != slotStage) { slotStage = v.Stage; slot = 0; roamingFirst = GameRandom.Encounter.Value < 0.5f; }
            bool roam = slot++ % 2 == 0 == roamingFirst;
            Func<SeaEvent>[] deck;
            if (roam || !decks.TryGetValue(v.Current.name, out deck) || deck.Length == 0) deck = Roaming;

            // Never met before comes first. After that, one of the half met longest ago, at random, so the order is
            // never the same twice; and nothing roaming comes twice in a run until all of them have been.
            var choice = new List<KeyValuePair<int, SeaEvent>>();
            foreach (Func<SeaEvent> make in deck)
            {
                SeaEvent e = make();
                if (deck == Roaming && e.FromStage > v.Stage) continue;
                choice.Add(new KeyValuePair<int, SeaEvent>(met.IndexOf(e.GetType().Name), e));
            }
            if (choice.Count == 0) return null;
            if (deck == Roaming)
            {
                if (choice.TrueForAll(c => metThisRun.Contains(c.Value.GetType().Name))) metThisRun.Clear();
                choice.RemoveAll(c => metThisRun.Contains(c.Value.GetType().Name));
            }
            choice.Sort((a, b) => a.Key.CompareTo(b.Key));   // (few enough that equal ones may fall in any order)
            int fresh = choice.FindAll(c => c.Key < 0).Count;
            SeaEvent best = choice[GameRandom.Encounter.Range(0, fresh > 0 ? fresh : (choice.Count + 1) / 2)].Value;
            string name = best.GetType().Name;
            metThisRun.Add(name);
            met.Remove(name);
            met.Add(name);
            if (!DailyVoyage.IsDailyRun) PlayerPrefs.SetString(MetKey, string.Join(",", met));
            return best;
        }

        string progressShown;
        float progressFrom, progressNext;

        // Once the hint has been read, the objective line says how the event is going and what it is for.
        void ShowProgress()
        {
            if (Current == null || Time.time < progressFrom || Time.time < progressNext || VoyageHud.Instance == null) return;
            progressNext = Time.time + 0.15f;
            string text = Current.Progress(this);
            if (string.IsNullOrEmpty(text) || text == progressShown) return;
            progressShown = text;
            VoyageHud.Instance.SetObjective(Current.Title.ToUpper() + "  •  " + text + (PrizeOffered != Prize.None ? "  •  PRIZE: " + SeaPrizes.Coloured(PrizeOffered) : ""), Current.Tint);
        }

        /// <summary>The event was done well: its prize follows its pay a moment later.</summary>
        public void WinPrize() { WinPrize(PrizeOffered); }
        public void WinPrize(Prize p) { if (p != Prize.None) StartCoroutine(GiveSoon(p)); }

        static IEnumerator GiveSoon(Prize p)
        {
            yield return Wait(1.5f);
            GameManager game = GameManager.Instance;
            // (the card screen or a pause can be up by now)
            while (game != null && (game.State == GameState.LevelUp || game.State == GameState.Paused)) yield return null;
            SeaPrizes.Give(p);
        }

        void Begin(SeaEvent e)
        {
            Current = e;
            HitsThisEvent = 0;
            CaughtThisEvent = 0;
            PrizeOffered = SeaPrizes.Offered(e.Prize);
            progressShown = null;
            progressFrom = Time.time + 5f;
            if (ObstacleCourse.Instance != null) ObstacleCourse.Instance.StandDown();   // the event has the sea to itself
            if (HudView.Instance != null) HudView.Instance.Popup("<color=#" + ColorUtility.ToHtmlStringRGB(e.Tint) + ">" + e.Title.ToUpper() + "</color>"
                                                                       + (PrizeOffered != Prize.None ? "  <size=55%>for " + SeaPrizes.Coloured(PrizeOffered) + "</size>" : ""));
            if (VoyageHud.Instance != null) VoyageHud.Instance.SetObjective(e.Hint, e.Tint, 7f);
            if (OnEventStarted != null) OnEventStarted(e);
            running = StartCoroutine(Wrap(e));
            lashing = StartCoroutine(Lash(e));
        }

        // Whatever the event is, the sea itself keeps striking at the boat while it runs.
        // Not in Lantern Bay on the first voyage: that zone teaches.
        IEnumerator Lash(SeaEvent e)
        {
            VoyageDirector v = VoyageDirector.Instance;
            if (v == null || (v.Stage == 0 && v.Voyage <= 1) || !e.SeaLashes) yield break;
            yield return Wait(4f);
            Color hot = Hot(e.Tint);
            while (Current == e)
            {
                float k = AttackDirector.Heat;
                yield return Wait(Mathf.Lerp(lashInterval.x, lashInterval.y, k) * Mathf.Pow(0.88f, AttackDirector.Voyages) * GameRandom.Encounter.Range(0.8f, 1.2f));
                GameManager game = GameManager.Instance;
                if (Current != e || game == null || !game.IsPlaying) continue;
                float warn = BossDirector.Telegraph * 1.2f + 0.3f;
                StartCoroutine(Slam(props, AimX(warn), 2.6f, hot, warn, lashDamage, () => Current == e));
                // Further on, more and more often a second lash where you'd dodge to.
                if (GameRandom.Encounter.Value < Mathf.Clamp01((k - 0.4f) * 0.9f + AttackDirector.Voyages * 0.2f))
                {
                    yield return Wait(0.4f);
                    if (Current == e) StartCoroutine(Slam(props, AimX(warn, AttackDirector.AimMode.Read), 2.6f, hot, warn, lashDamage, () => Current == e));
                }
            }
        }

        IEnumerator Wrap(SeaEvent e)
        {
            yield return e.Run(this);
            running = null;
            Finish();
        }

        void Finish()
        {
            SeaEvent e = Current;
            if (e == null) return;
            if (lashing != null) StopCoroutine(lashing);
            lashing = null;
            e.Cleanup(this);
            props.Clear();
            Current = null;
            if (VoyageHud.Instance != null) VoyageHud.Instance.SetObjective("");
            if (OnEventEnded != null) OnEventEnded(e);
        }

        void StopEvent()
        {
            if (running != null) StopCoroutine(running);
            running = null;
            Finish();
        }

        /// <summary>Starts one of a zone's events now (testing): its own first, then the roaming ones.</summary>
        public void DebugStart(string zone, int index)
        {
            Func<SeaEvent>[] deck;
            if (!decks.TryGetValue(zone, out deck)) return;
            StopEvent();
            pending = false;
            int i = Mathf.Abs(index) % (deck.Length + Roaming.Length);
            Begin(i < deck.Length ? deck[i]() : Roaming[i - deck.Length]());
        }

        /// <summary>How many events DebugStart can start in a zone, the roaming ones included.</summary>
        public int DebugCount(string zone) { Func<SeaEvent>[] deck; return decks.TryGetValue(zone, out deck) ? deck.Length + Roaming.Length : 0; }

        // ------------------------------------------------------------------ helpers for events

        public static float Tide { get { return OceanController.Instance != null ? Mathf.Max(3f, OceanController.Instance.tideSpeed) : 8f; } }
        public static float BoatX { get { return BoatController.Instance != null ? BoatController.Instance.transform.position.x : 0f; } }
        public static float BoatZ { get { return BoatController.Instance != null ? BoatController.Instance.transform.position.z : 0f; } }
        public static float Lane { get { return PlayArea.ObstacleHalfWidth; } }
        public static float OrbLane { get { return PlayArea.OrbHalfWidth; } }

        /// <summary>An orb worth valueMul of the zone's orb value (hidden ones need revealing).</summary>
        public Orb SpawnOrb(Vector3 p, float valueMul = 1f, bool hidden = false)
        {
            OrbSpawner spawner = OrbSpawner.Instance;
            if (spawner == null || spawner.orbPrefab == null) return null;
            // One orb budget: no more once the sea is full, and the chains bring fewer to make up for it. A sea event's
            // orbs are mostly extra, though: they are what it pays.
            if (OrbSpawner.ActiveOrbs() >= (Busy ? OrbSpawner.SeaEventOrbCap : OrbSpawner.EventOrbCap)) return null;
            spawner.NoteBonusOrbs(Busy ? valueMul * OrbSpawner.SeaEventDebt : valueMul);
            p.x = Mathf.Clamp(p.x, -OrbLane, OrbLane);
            p.y = 0f;
            GameObject go = PoolManager.Spawn(spawner.orbPrefab, p, Quaternion.identity);
            Orb orb = go != null ? go.GetComponent<Orb>() : null;
            if (orb == null) return null;
            float value = DifficultyManager.Instance != null ? DifficultyManager.Instance.OrbValue : 0.1f;
            orb.lightValue = value * valueMul;
            if (hidden) orb.SetHidden(true);
            return orb;
        }

        public static T Spawn<T>(GameObject prefab, Vector3 p) where T : Component
        {
            if (prefab == null) return null;
            GameObject go = PoolManager.Spawn(prefab, p, Quaternion.identity);
            return go != null ? go.GetComponent<T>() : null;
        }

        // Glowing props (EventProps), cleared when the event ends.
        public EventProps.Prop Glow(Vector3 position, Color color, float size, float life, Vector3 velocity = default(Vector3), float core = 1f, float rim = 0.8f,
                                    PropShape form = PropShape.Orb)
        { return props.Glow(position, color, size, life, velocity, core, rim, form); }
        public EventProps.Prop Column(Vector3 basePosition, Color color, float radius, float height, float life) { return props.Column(basePosition, color, radius, height, life); }
        public List<EventProps.Prop> Ring(Vector3 centre, float radius, Color color, float life, int count = 12) { return props.Ring(centre, radius, color, life, count); }
        public void Kill(EventProps.Prop p) { props.Kill(p); }

        /// <summary>A creature's body, 'length' metres long, with its own behaviour and colliders off, for an event to move.</summary>
        public EventProps.Prop Creature(GameObject prefab, float length, Vector3 at, float lift)
        {
            if (prefab == null) return null;
            SeaCreature c = prefab.GetComponent<SeaCreature>();
            GameObject go = Instantiate(prefab, at, Quaternion.identity);
            foreach (DriftingObject o in go.GetComponentsInChildren<DriftingObject>(true)) o.enabled = false;
            foreach (Collider o in go.GetComponentsInChildren<Collider>(true)) o.enabled = false;
            foreach (ParticleSystem o in go.GetComponentsInChildren<ParticleSystem>(true)) o.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            go.transform.localScale = prefab.transform.localScale * (length / Mathf.Max(0.5f, c != null ? c.bodyLength : 6f));
            SwimWake wake = go.GetComponent<SwimWake>();
            if (wake != null) wake.Setup(length);
            go.SetActive(true);
            return props.Adopt(go, lift, false);
        }

        // ---- hazards that hit the boat through the normal hit rules (shield, dash, invulnerability) ----
        GameObject templates;
        GameObject hazardTemplate, floeTemplate;

        Transform Templates()
        {
            if (templates == null) { templates = new GameObject("Event Templates"); templates.SetActive(false); templates.transform.SetParent(transform, false); }
            return templates.transform;
        }

        static GameObject RockPrefab()
        {
            ObstacleSpawner spawner = FindAnyObjectByType<ObstacleSpawner>();
            return spawner != null && spawner.rockPrefabs != null && spawner.rockPrefabs.Length > 0 ? spawner.rockPrefabs[0] : null;
        }

        /// <summary>Hits the boat if it is within radius of p (a lightning bolt, a meteor). True if it hit.</summary>
        public bool StrikeAt(Vector3 p, float radius, float damage)
        {
            BoatController boat = BoatController.Instance;
            if (boat == null) return false;
            Vector3 off = boat.transform.position - p; off.y = 0f;
            if (off.magnitude > radius) return false;
            if (hazardTemplate == null)
            {
                GameObject rock = RockPrefab();
                if (rock == null) return false;
                hazardTemplate = Instantiate(rock, Templates());
                hazardTemplate.name = "Event Hazard";
                foreach (Renderer r in hazardTemplate.GetComponentsInChildren<Renderer>()) r.enabled = false;
                foreach (Collider c in hazardTemplate.GetComponentsInChildren<Collider>()) c.enabled = false;
                hazardTemplate.SetActive(false);
            }
            GameObject go = PoolManager.Spawn(hazardTemplate, new Vector3(p.x, 0f, p.z), Quaternion.identity);
            Obstacle o = go != null ? go.GetComponent<Obstacle>() : null;
            if (o == null) return false;
            o.lightDamage = damage * HazardDamageMul;
            bool was = boat.IsInvulnerable;
            boat.TakeHit(o);
            StartCoroutine(DespawnSoon(go));
            return !was;
        }

        IEnumerator DespawnSoon(GameObject go)
        {
            yield return null;
            if (go != null) PoolManager.Despawn(go);
        }

        /// <summary>A flat floe of sea ice: a rock reshaped into a wide slab with an icy material.</summary>
        public GameObject FloeTemplate()
        {
            if (floeTemplate != null) return floeTemplate;
            GameObject rock = RockPrefab();
            if (rock == null) return null;
            floeTemplate = Instantiate(rock, Templates());
            floeTemplate.name = "Ice Floe";
            // (Renderer bounds are empty while inactive, so measure the meshes.)
            Vector3 size = Vector3.zero;
            foreach (MeshFilter mf in floeTemplate.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) size = Vector3.Max(size, Vector3.Scale(mf.sharedMesh.bounds.size, mf.transform.lossyScale));
            foreach (Renderer r in floeTemplate.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    Material ice = new Material(mats[i]);
                    if (ice.HasProperty("_BaseColor")) ice.SetColor("_BaseColor", new Color(0.72f, 0.86f, 0.97f));
                    if (ice.HasProperty("_EmissionColor")) ice.SetColor("_EmissionColor", new Color(0.06f, 0.18f, 0.3f));
                    if (ice.HasProperty("_RimColor")) ice.SetColor("_RimColor", new Color(0.85f, 0.97f, 1f));
                    mats[i] = ice;
                }
                r.sharedMaterials = mats;
            }
            // About 5 m wide, 3.5 m long and low in the water.
            if (size.x <= 0f) size = Vector3.one * 2f;
            floeTemplate.transform.localScale = new Vector3(5f / Mathf.Max(0.3f, size.x), 0.7f / Mathf.Max(0.3f, size.y), 3.5f / Mathf.Max(0.3f, size.z));
            Obstacle o = floeTemplate.GetComponent<Obstacle>();
            if (o != null) { o.radius = 2.5f; o.rollSpeed = 0f; o.spinSpeed = 0f; }
            floeTemplate.SetActive(false);
            return floeTemplate;
        }

        public static void Ripple(Vector3 p, float radius, float strength, float life)
        {
            if (OceanController.Instance != null) OceanController.Instance.AddRipple(p, radius, strength, life);
        }

        public static void Burst(Vector3 p)
        {
            VfxLibrary v = VfxLibrary.Instance;
            if (v != null && v.orbBurst != null) v.Play(v.orbBurst, p);
        }

        /// <summary>XP for coming through a sea event or set piece without a hit, as a share of a level.</summary>
        public const float EventXp = 0.2f;

        /// <summary>How much of the full reward is left after this many hits: a hit costs some of it, never all.</summary>
        public static float HitShare(int hits) { return hits <= 0 ? 1f : hits == 1 ? 0.6f : hits == 2 ? 0.4f : 0.25f; }

        /// <summary>Pays 'share' of a reward (light, points, XP as a share of a level) and says what it came to.</summary>
        public static void Pay(float share, float light, float points, float xp, string message)
        {
            light *= share; xp *= share;
            ActivityDirector.BonusXp(xp);
            Reward(light, Mathf.Round(points * share / 10f) * 10f, message + "  <color=#FFD27A>+" + Mathf.RoundToInt(light * 100f) + "% light" + (xp > 0f ? ", bonus XP" : "") + "</color>");
        }

        /// <summary>The end of a sea event you had to survive: all of the reward without a hit ('clean' says so), part of it after some.</summary>
        public void PaySurvived(float light, float points, string clean)
        {
            if (HitsThisEvent <= HitsAllowed) WinPrize();
            Pay(HitShare(HitsThisEvent), light, points, EventXp, HitsThisEvent == 0 ? clean : (Current != null ? Current.Title : "Event") + " survived");
        }

        /// <summary>The end of a sea event about gathering light: pays by the orbs caught, in full (and with the prize) from its Gather.</summary>
        public void PayCaught(float light, float points)
        {
            if (CaughtThisEvent <= 0 || Current == null) return;
            int full = Mathf.Max(1, Current.Gather);
            if (CaughtThisEvent >= full) WinPrize();
            Pay(Mathf.Clamp01(CaughtThisEvent / (float)full), light, points, EventXp, CaughtThisEvent + (CaughtThisEvent == 1 ? " orb caught" : " orbs caught"));
        }

        /// <summary>A reward: light, points and a line on screen.</summary>
        public static void Reward(float light, float points, string message)
        {
            GameManager game = GameManager.Instance;
            if (game != null && game.lightMeter != null && light > 0f) game.lightMeter.Add(light);
            if (ScoreManager.Instance != null && points > 0f) ScoreManager.Instance.AddBonus(points);
            if (HudView.Instance != null) HudView.Instance.Popup(message);
        }

        /// <summary>A glow colour bright enough to read on the night sea.</summary>
        public static Color Hot(Color c) { return new Color(c.r * 2.4f, c.g * 2.4f, c.b * 2.4f, 1f); }

        /// <summary>Where on the lane (x) to aim a strike that lands in 'seconds'.</summary>
        public static float AimX(float seconds, AttackDirector.AimMode mode = AttackDirector.AimMode.Lead)
        {
            AttackDirector a = AttackDirector.Instance;
            return a != null ? a.Aim(seconds, mode).x : BoatX;
        }

        /// <summary>Seconds a star takes to fall from the sky onto its ring once it lets go.</summary>
        public const float StarFallTime = 0.28f;

        /// <summary>The colour of every attack path on the water (rings, lines, sucker lights): danger red.</summary>
        public static readonly Color Danger = new Color(3.2f, 0.3f, 0.2f);
        /// <summary>An attack path that has locked (it won't follow the boat any more): a hotter red (still red, not white, under bloom).</summary>
        public static readonly Color DangerLocked = new Color(4.6f, 0.75f, 0.42f);

        /// <summary>A ring lights up on the water ahead in lane position x and drifts in to the boat's row;
        /// when it arrives, the water inside it erupts. Sailing forward into the ring sets it off early, so it
        /// can't be passed by going through it. With 'skyHeight' a star hangs above the ring and drops onto it
        /// in the last moments (StarFallTime). Stops quietly if 'live' turns false.</summary>
        public static IEnumerator Slam(EventProps props, float x, float radius, Color color, float warn, float damage, Func<bool> live, float skyHeight = 0f)
        {
            Vector3 at = new Vector3(Mathf.Clamp(x, -Lane, Lane), 0f, BoatZ + Tide * warn);
            props.Ring(at, radius, Danger, warn + 0.15f, 12);
            props.Glow(at + Vector3.up * 0.3f, Danger, 0.8f, warn + 0.15f, Vector3.zero, 1.6f, 0.5f, PropShape.Shard);
            float fall = skyHeight > 0f ? StarFallTime : 0f;
            EventProps.Prop star = null;
            if (skyHeight > 0f) star = props.Glow(at + Vector3.up * skyHeight, color, 1.1f, 0f, Vector3.zero, 2f, 0.6f, PropShape.Star);
            float start = Time.time, fallAt = -1f;
            while (true)
            {
                if (live != null && !live()) { props.Kill(star); yield break; }
                float el = Time.time - start, dt = Time.deltaTime;
                at.z -= Tide * dt;
                if (fallAt < 0f)
                {
                    bool due = el >= warn - fall;
                    if (!due && el > warn * 0.35f)
                    {
                        // The boat has sailed into the ring (or will have by the time the star lands). Only once it
                        // is really inside: going off while the boat was still just short of the edge meant a ring
                        // drifting in on a boat that sat still always burst a little in front of it and missed.
                        Vector3 lands = new Vector3(at.x, 0f, at.z - Tide * fall), b = new Vector3(BoatX, 0f, BoatZ);
                        due = (b - lands).magnitude <= radius - 0.3f;
                    }
                    if (due)
                    {
                        fallAt = el;
                        if (star != null && star.Alive)
                        {
                            if (AudioManager.Instance != null) AudioManager.Instance.PlayStrikeFall(at);
                            star.size = 2.1f;
                            star.velocity = Vector3.down * (star.t.position.y / fall);
                        }
                    }
                }
                float left = fallAt >= 0f ? fallAt + fall - el : warn - el;
                if (fallAt >= 0f && left <= 0f) break;
                if (AttackDirector.Instance != null) AttackDirector.Instance.Warn(at, Mathf.Clamp01(el / warn), left, radius + 0.2f);
                yield return null;
            }
            props.Kill(star);
            GameManager game = GameManager.Instance;
            if ((live != null && !live()) || game == null || !game.IsPlaying) yield break;
            props.Column(at, color, radius * 0.45f, skyHeight > 0f ? 9f : 3.5f, 0.5f);
            Ripple(at, radius * 2.2f, 2.5f, 0.9f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayStrikeImpact(at);
            if (Instance != null) Instance.StrikeAt(at, radius + SlamHull, damage);
        }

        /// <summary>A ring's strike reaches this much past its drawn edge (the boat's hull, not just its centre, counts).</summary>
        const float SlamHull = 0.3f;

        /// <summary>A row of stars across the lane, all but a gap (gap = its middle x, gapWidth its width). 'stagger' seconds
        /// between neighbours makes the row land as a sweep (towards +x, or -x with a negative sweep) instead of all at once.</summary>
        public static void StarRow(EventProps props, float gap, float gapWidth, float radius, Color color, float warn, float stagger, float sweep,
                                   float damage, Func<bool> live)
        {
            if (Instance == null) return;
            float step = radius * 1.8f;
            int n = Mathf.FloorToInt((2f * Lane) / step) + 1;
            for (int i = 0; i < n; i++)
            {
                float x = -Lane + i * step;
                if (Mathf.Abs(x - gap) <= gapWidth * 0.5f + radius) continue;
                float order = sweep >= 0f ? i : n - 1 - i;
                Instance.StartCoroutine(Slam(props, x, radius, color, warn + order * stagger, damage, live, 28f));
            }
            float z = BoatZ + Tide * (warn + stagger * n * 0.5f);
            props.Column(new Vector3(gap - gapWidth * 0.5f, 0f, z), new Color(2.4f, 1.9f, 0.6f), 0.25f, 3f, warn + stagger * n + 0.3f);
            props.Column(new Vector3(gap + gapWidth * 0.5f, 0f, z), new Color(2.4f, 1.9f, 0.6f), 0.25f, 3f, warn + stagger * n + 0.3f);
        }

        /// <summary>Waits a number of seconds of play.</summary>
        public static IEnumerator Wait(float seconds) { yield return new WaitForSeconds(seconds); }
    }
}
