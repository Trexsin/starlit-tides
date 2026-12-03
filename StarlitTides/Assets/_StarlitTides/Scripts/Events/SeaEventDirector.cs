// SeaEventDirector: runs the zone's sea events.
//
// Each zone has a deck of events (see Decks below). When PacingDirector starts
// the sea-event beat, the next card of the zone's deck is drawn (shuffled per
// run, so a zone visited again on a later voyage gets the other event) and run,
// once per zone visit. If a creature encounter is still on, the event waits for
// it (up to 10 s). A banner names the event and the progress bar's objective
// line says what to do.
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

        public SeaEvent Current { get; private set; }
        public bool Busy { get { return Current != null; } }
        public bool HoldsEncounters { get { return Current != null && Current.HoldsEncounters; } }
        /// <summary>Hits the boat took since the current event started.</summary>
        public int HitsThisEvent { get; private set; }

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
            };
        }

        readonly Dictionary<string, Func<SeaEvent>[]> decks = Decks();
        readonly Dictionary<string, List<int>> order = new Dictionary<string, List<int>>();
        readonly Dictionary<string, int> drawn = new Dictionary<string, int>();

        Coroutine running;
        bool pending;
        float pendingSince;
        int lastStage = -1;

        EventProps props;

        void Awake() { Instance = this; props = gameObject.AddComponent<EventProps>(); }
        void OnDestroy() { if (Instance == this) Instance = null; }

        void OnEnable()
        {
            PacingDirector.OnBeatStarted += HandleBeat;
            GameManager.OnRunStarted += ResetDirector;
            GameManager.OnStateChanged += HandleState;
            BoatController.OnHit += HandleHit;
        }

        void OnDisable()
        {
            PacingDirector.OnBeatStarted -= HandleBeat;
            GameManager.OnRunStarted -= ResetDirector;
            GameManager.OnStateChanged -= HandleState;
            BoatController.OnHit -= HandleHit;
        }

        void Start()
        {
            EncounterDirector e = EncounterDirector.Instance;
            if (e != null && e.moonJelly != null) PoolManager.Prewarm(e.moonJelly, 40);
        }

        void HandleHit(Obstacle o) { if (Busy) HitsThisEvent++; }

        void ResetDirector()
        {
            StopEvent();
            order.Clear(); drawn.Clear();
            pending = false; lastStage = -1;
        }

        void HandleState(GameState state)
        {
            if (state != GameState.Playing && state != GameState.Paused && state != GameState.LevelUp) { StopEvent(); pending = false; }
        }

        void HandleBeat(Beat beat)
        {
            VoyageDirector v = VoyageDirector.Instance;
            if (beat != Beat.SeaEvent || v == null || v.Stage == lastStage) return;
            lastStage = v.Stage;   // one event per zone visit
            pending = true;
            pendingSince = Time.time;
        }

        void Update()
        {
            GameManager game = GameManager.Instance;
            if (!pending || game == null || !game.IsPlaying || Busy) return;

            // Let a running encounter finish first.
            EncounterDirector enc = EncounterDirector.Instance;
            if (enc != null && enc.Busy && Time.time - pendingSince < 10f) return;
            pending = false;
            SeaEvent e = Draw();
            if (e != null) Begin(e);
        }

        SeaEvent Draw()
        {
            VoyageDirector v = VoyageDirector.Instance;
            if (v == null) return null;
            string zone = v.Current.name;
            Func<SeaEvent>[] deck;
            if (!decks.TryGetValue(zone, out deck) || deck.Length == 0) return null;
            List<int> o;
            if (!order.TryGetValue(zone, out o))
            {
                o = new List<int>();
                for (int i = 0; i < deck.Length; i++) o.Insert(GameRandom.Encounter.Range(0, o.Count + 1), i);
                order[zone] = o;
            }
            int n; drawn.TryGetValue(zone, out n);
            drawn[zone] = n + 1;
            return deck[o[n % o.Count]]();
        }

        void Begin(SeaEvent e)
        {
            Current = e;
            HitsThisEvent = 0;
            if (HudView.Instance != null) HudView.Instance.Popup("<color=#" + ColorUtility.ToHtmlStringRGB(e.Tint) + ">" + e.Title.ToUpper() + "</color>");
            if (VoyageHud.Instance != null) VoyageHud.Instance.SetObjective(e.Hint, e.Tint, 7f);
            if (OnEventStarted != null) OnEventStarted(e);
            running = StartCoroutine(Wrap(e));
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
            e.Cleanup(this);
            props.Clear();
            Current = null;
            if (OnEventEnded != null) OnEventEnded(e);
        }

        void StopEvent()
        {
            if (running != null) StopCoroutine(running);
            running = null;
            Finish();
        }

        /// <summary>Starts one of a zone's events now (testing).</summary>
        public void DebugStart(string zone, int index)
        {
            Func<SeaEvent>[] deck;
            if (!decks.TryGetValue(zone, out deck)) return;
            StopEvent();
            pending = false;
            Begin(deck[Mathf.Clamp(index, 0, deck.Length - 1)]());
        }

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
        public EventProps.Prop Glow(Vector3 position, Color color, float size, float life, Vector3 velocity = default(Vector3), float core = 1f, float rim = 0.8f)
        { return props.Glow(position, color, size, life, velocity, core, rim); }
        public EventProps.Prop Column(Vector3 basePosition, Color color, float radius, float height, float life) { return props.Column(basePosition, color, radius, height, life); }
        public List<EventProps.Prop> Ring(Vector3 centre, float radius, Color color, float life, int count = 12) { return props.Ring(centre, radius, color, life, count); }
        public void Kill(EventProps.Prop p) { props.Kill(p); }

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
            o.lightDamage = damage;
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

        /// <summary>A reward for coming through cleanly: light, points and a line on screen.</summary>
        public static void Reward(float light, float points, string message)
        {
            GameManager game = GameManager.Instance;
            if (game != null && game.lightMeter != null && light > 0f) game.lightMeter.Add(light);
            if (ScoreManager.Instance != null && points > 0f) ScoreManager.Instance.AddBonus(points);
            if (HudView.Instance != null) HudView.Instance.Popup(message);
        }

        /// <summary>Waits a number of seconds of play.</summary>
        public static IEnumerator Wait(float seconds) { yield return new WaitForSeconds(seconds); }
    }
}
