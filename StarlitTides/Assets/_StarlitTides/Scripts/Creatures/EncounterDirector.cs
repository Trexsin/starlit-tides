// EncounterDirector: plans the sea creatures.
//
// Rather than rolling a random creature on every obstacle spawn (which piles
// animals into the lane), creatures come as encounters, one at a time, chosen
// from the current zone's list (VoyageDirector), with calm gaps between them:
//
// The creatures attack hit-and-run, each with a pattern based on the real
// animal (SeaCreature.Hunting.cs, Jellyfish): 1 to 3 telegraphed attempts,
// then they leave. The AttackDirector keeps attacks from piling up.
//
//   BowRiders       two dolphins ride the bow wave, then one leap each across
//                   your path (gentle: Lantern Bay's teachers)
//   JellyBloom      a field of moon jellies drifting on one current; a jelly
//                   you pass close to pulses once and stings
//   LionsMane       a lion's mane slows as it nears and drops its tentacle net
//   TurtleSurfacing turtles surface to breathe in your path (bubbles first)
//   DolphinPod      a pod porpoises across the lane ahead, timed to your path
//   MantaGlide      a manta's shadow slides into your path; it breaches and
//                   belly-flops on the marked spot
//   OrcaHunt        a pod circles ahead (carousel) and takes turns to ram;
//                   later on, tail slaps too
//   OrcaWaveWash    a pod lines up, dives together, and a wave shoves the boat
//                   toward the nearest rock
//   HumpbackLunge   a bubble net appears ahead where you're heading; the whale
//                   lunges up through it as you arrive
//   GiantWhale      the giant glowing whale event (WhaleEvent)
//
// Kraken Hollow's octopuses (Octopus.cs, built in code and pooled):
//   Ringlets        blue-ringed octopuses lurking half-sunk, stalking your
//                   course; one flares its rings and pounces, webbing over you
//   DeepReacher     a den's arm rises, leans at you along a red path, lashes
//                   out and, if it touches, coils round the boat and drags it
//   Inkjets         two or three wait at the lane edge, jet at a red-marked
//                   spot and web over it, leaving ink clouds (later, decoys)
//   Mimics          "orbs" beside the chains that unfurl and leap on you
//   Dumbos          a friendly flock flapping ahead, leaving a trail of orbs
//
// The newcomers, one per zone (WildLife.cs; laid out in EncounterDirector.Wild.cs): moon terns, moon wells, flying
// fish, the frozen ship, storm oarfish, glass squid and black smokers.
//
// The PacingDirector decides when encounters may start: none in the arrival
// and approach beats or a breather, only the zone's signature creature (the
// first in its list) in the teach beat, and shorter gaps in the hunt and swarm
// beats. After that beat the zone's newcomer (the second in its list) comes
// first, so every run meets it; otherwise they are picked by weight. An encounter lasts until
// its hunters have used their strikes and left. Big encounters thin out the
// filler rocks and logs (DifficultyManager.FillerScale).

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public partial class EncounterDirector : MonoBehaviour
    {
        public static EncounterDirector Instance { get; private set; }
        /// <summary>Raised when an encounter's creatures have all gone (the orb spawner answers with a reward chain).</summary>
        public static event System.Action<EncounterKind> OnEncounterEnded;

        [Header("Creatures (life-size prefabs)")]
        public GameObject moonJelly;
        public GameObject lionsMane;
        public GameObject turtle;
        public GameObject dolphin;
        public GameObject manta;
        public GameObject orcaMale;
        public GameObject orcaFemale;
        public GameObject humpback;
        public WhaleEvent giantWhale;

        [Header("Placement")]
        public float spawnZ = 112f;
        [Tooltip("Seconds after a zone's rest ends before its first encounter.")]
        public float firstEncounterDelay = 1.5f;

        [Header("Orca wave-wash")]
        public float washSpeed = 7f;
        [Tooltip("Sideways speed the wave gives the boat (it fades out over ~0.5 s: about 6 m of shove).")]
        public float washPush = 12f;

        public bool Busy { get { return running != null; } }

        /// <summary>Starts an encounter now (testing and diagnostics).</summary>
        public void DebugStart(EncounterKind kind)
        {
            VoyageDirector voyage = VoyageDirector.Instance;
            if (voyage == null) return;
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(Run(kind, voyage));
        }
        public EncounterKind? CurrentEncounter { get; private set; }

        Coroutine running;
        float timer;
        int lastStage = -1;
        int encountersThisZone;
        bool newcomerShown;
        EncounterKind? lastPicked;   // never the same encounter twice running
        bool giantWhaleUsed;
        readonly HashSet<string> tipsShown = new HashSet<string>();

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            GameManager.OnRunStarted += ResetDirector;
            GameManager.OnRevived += HandleRevived;
            GameManager.OnStateChanged += HandleState;
        }

        void OnDisable()
        {
            GameManager.OnRunStarted -= ResetDirector;
            GameManager.OnRevived -= HandleRevived;
            GameManager.OnStateChanged -= HandleState;
        }

        void Start()
        {
            Prewarm(moonJelly, 24); Prewarm(lionsMane, 2); Prewarm(turtle, 3); Prewarm(dolphin, 6);
            Prewarm(manta, 2); Prewarm(orcaMale, 2); Prewarm(orcaFemale, 3); Prewarm(humpback, 2);
            // The giant whale only comes when an encounter calls it.
            if (giantWhale != null) giantWhale.autoSchedule = false;
        }

        static void Prewarm(GameObject prefab, int count) { if (prefab != null) PoolManager.Prewarm(prefab, count); }

        void ResetDirector()
        {
            StopEncounter();
            lastStage = -1;
            giantWhaleUsed = false;
            tipsShown.Clear();
            lastPicked = null;
        }

        void HandleRevived() { StopEncounter(); lastStage = -1; }

        void HandleState(GameState state)
        {
            if (state != GameState.Playing && state != GameState.Paused && state != GameState.LevelUp) StopEncounter();
        }

        /// <summary>A boss is arriving: whatever creatures were still to come are called off.</summary>
        public void GiveWay()
        {
            if (running == null) return;
            StopEncounter();
            timer = firstEncounterDelay;
        }

        void StopEncounter()
        {
            if (running != null) StopCoroutine(running);
            running = null;
            CurrentEncounter = null;
            if (DifficultyManager.Instance != null) DifficultyManager.Instance.FillerScale = 1f;
        }

        void Update()
        {
            VoyageDirector voyage = VoyageDirector.Instance;
            GameManager game = GameManager.Instance;
            if (voyage == null || game == null || !game.IsPlaying) return;

            if (voyage.Stage != lastStage)
            {
                lastStage = voyage.Stage;
                // Built once, a little at a time, while the zone before is still on.
                if (HasOctopuses(voyage.Upcoming) || HasOctopuses(voyage.Current)) OctopusCreatures.Prewarm();
                PrewarmWild(voyage.Upcoming); PrewarmWild(voyage.Current);
                encountersThisZone = 0;
                newcomerShown = false;
                giantWhaleUsed = false;
                PacingDirector beats = PacingDirector.Instance;
                timer = (voyage.Stage == 0 ? game.gracePeriod + 6f : beats != null ? 0f : voyage.restDuration) + firstEncounterDelay;
            }

            if (running != null || game.InGracePeriod) return;
            PacingDirector pacing = PacingDirector.Instance;
            // Held between beats: the first encounter after a calm beat comes a moment after it ends.
            if (pacing != null && !pacing.AllowEncounters) { timer = Mathf.Max(timer, firstEncounterDelay); return; }
            timer -= Time.deltaTime;
            if (timer > 0f) return;

            VoyageDirector.EncounterWeight[] list = voyage.Current.encounters;
            if (list == null || list.Length == 0) { timer = 5f; return; }
            bool teach = pacing != null ? pacing.TeachOnly : encountersThisZone == 0;
            EncounterKind kind = teach ? list[0].kind : !newcomerShown && list.Length > 1 ? list[1].kind : Pick(list);
            if (!teach) newcomerShown = true;
            lastPicked = kind;
            encountersThisZone++;
            running = StartCoroutine(Run(kind, voyage));
        }

        EncounterKind Pick(VoyageDirector.EncounterWeight[] list)
        {
            float total = 0f;
            foreach (var e in list) if (Fits(e.kind, list)) total += e.weight;
            float roll = GameRandom.Encounter.Value * total;
            foreach (var e in list)
            {
                if (!Fits(e.kind, list)) continue;
                roll -= e.weight;
                if (roll <= 0f) return e.kind;
            }
            return list[0].kind;
        }

        bool Fits(EncounterKind kind, VoyageDirector.EncounterWeight[] list) { return Allowed(kind) && (list.Length < 3 || kind != lastPicked); }

        bool Allowed(EncounterKind kind)
        {
            if (kind == EncounterKind.GiantWhale) return giantWhale != null && !giantWhaleUsed && !giantWhale.IsActive;
            return true;
        }

        IEnumerator Run(EncounterKind kind, VoyageDirector voyage)
        {
            CurrentEncounter = kind;
            DifficultyManager difficulty = DifficultyManager.Instance;
            IEnumerator routine = null;
            float filler = 1f;
            switch (kind)
            {
                case EncounterKind.BowRiders: routine = BowRiders(); break;
                case EncounterKind.JellyBloom: routine = JellyBloom(voyage); filler = 0.6f; break;
                case EncounterKind.LionsMane: routine = LionsManes(voyage); filler = 0.8f; break;
                case EncounterKind.TurtleSurfacing: routine = Turtles(voyage); filler = 0.8f; break;
                case EncounterKind.DolphinPod: routine = DolphinPod(voyage); filler = 0.6f; break;
                case EncounterKind.MantaGlide: routine = Mantas(voyage); filler = 0.8f; break;
                case EncounterKind.OrcaHunt: routine = OrcaHunt(voyage); filler = 0.4f; break;
                case EncounterKind.OrcaWaveWash: routine = OrcaWaveWash(voyage); filler = 0.5f; break;
                case EncounterKind.HumpbackLunge: routine = Humpbacks(voyage); filler = 0.4f; break;
                case EncounterKind.GiantWhale: routine = GiantWhale(); filler = 0.3f; break;
                case EncounterKind.Ringlets: routine = Ringlets(voyage); filler = 0.6f; break;
                case EncounterKind.DeepReacher: routine = DeepReachers(voyage); filler = 0.5f; break;
                case EncounterKind.Inkjets: routine = Inkjets(voyage); filler = 0.6f; break;
                case EncounterKind.Mimics: routine = Mimics(voyage); filler = 0.8f; break;
                case EncounterKind.Dumbos: routine = Dumbos(); filler = 0.7f; break;
                default: routine = RunWild(kind, voyage); filler = WildFiller(kind); break;
            }
            if (difficulty != null) difficulty.FillerScale = filler;
            if (routine != null) yield return routine;
            if (difficulty != null) difficulty.FillerScale = 1f;
            if (OnEncounterEnded != null) OnEncounterEnded(kind);
            float pace = PacingDirector.Instance != null ? PacingDirector.Instance.EncounterGapMul : 1f;
            timer = voyage.EncounterGap * GameRandom.Encounter.Range(0.85f, 1.2f) * RunModifiers.EncounterGapMul * pace;
            CurrentEncounter = null;
            running = null;
        }

        // ------------------------------------------------------------------ helpers

        // A short how-to line the first time each kind of hunt happens in a run.
        void Tip(string text)
        {
            if (!tipsShown.Add(text)) return;
            if (HudView.Instance != null) HudView.Instance.Popup(text);
        }

        static float BoatX { get { return BoatController.Instance != null ? BoatController.Instance.transform.position.x : 0f; } }
        static float BoatZ { get { return BoatController.Instance != null ? BoatController.Instance.transform.position.z : 0f; } }
        static float Tide { get { return OceanController.Instance != null ? Mathf.Max(3f, OceanController.Instance.tideSpeed) : 8f; } }
        static float Lane { get { return PlayArea.ObstacleHalfWidth; } }
        static float Side { get { return GameRandom.Encounter.Value < 0.5f ? -1f : 1f; } }

        static int Strikes { get { return AttackDirector.Instance != null ? AttackDirector.Instance.StrikesPerHunter : 2; } }
        static float Telegraph { get { return AttackDirector.Instance != null ? AttackDirector.Instance.TelegraphTime : 1f; } }

        // Waits until every creature of the encounter has gone (or the time runs out).
        static IEnumerator WaitForPod<T>(List<T> pod, float maxSeconds) where T : Component
        {
            float end = Time.time + maxSeconds;
            yield return new WaitForSeconds(1f);
            while (Time.time < end)
            {
                bool any = false;
                foreach (T c in pod) if (c != null && c.gameObject.activeInHierarchy) { any = true; break; }
                if (!any) yield break;
                yield return null;
            }
        }

        static T Spawn<T>(GameObject prefab, Vector3 position) where T : Component
        {
            if (prefab == null) return null;
            GameObject go = PoolManager.Spawn(prefab, position, Quaternion.identity);
            return go != null ? go.GetComponent<T>() : null;
        }

        // ------------------------------------------------------------------ encounters

        IEnumerator BowRiders()
        {
            float side = Side;
            var pod = new List<SeaCreature>();
            for (int i = 0; i < 2; i++)
            {
                // They catch up from behind to ride the bow wave.
                float s = i == 0 ? side : -side;
                Vector3 p = new Vector3(BoatX + s * 9f, 0f, BoatZ - 14f - i * 4f);
                SeaCreature d = Spawn<SeaCreature>(dolphin, p);
                if (d == null) continue;
                d.BeginBowRider(s, i);
                pod.Add(d);
            }
            Tip("Dolphins ride your bow. When one glows, steer off its ring!");
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.DolphinCall, new Vector3(BoatX + side * 5f, 0f, BoatZ), 0.8f);
            yield return WaitForPod(pod, 20f);
        }

        IEnumerator JellyBloom(VoyageDirector voyage)
        {
            // One current for the whole bloom, so the field (and its gaps) slide together.
            float drift = Side * GameRandom.Encounter.Range(0.6f, 1.2f);
            Vector3 current = new Vector3(drift, 0f, 0f);
            int count = Mathf.RoundToInt(Mathf.Lerp(18f, 30f, Mathf.Clamp01(voyage.Progress)));
            float depth = 16f;
            // The field reaches further upstream: it drifts into the lane as it comes.
            float travelTime = (spawnZ - BoatZ) / Tide;
            float upstream = -Mathf.Sign(drift) * Mathf.Abs(drift) * travelTime;
            float minX = -Lane - 2f + Mathf.Min(0f, upstream), maxX = Lane + 2f + Mathf.Max(0f, upstream);
            // One or two clear lanes through the bloom (shifted upstream the same way).
            int gaps = voyage.Progress < 0.6f ? 2 : 1;
            float[] gapX = new float[gaps];
            for (int g = 0; g < gaps; g++) gapX[g] = GameRandom.Encounter.Range(-Lane * 0.7f, Lane * 0.7f) + upstream;
            var placed = new List<Vector3>();
            var bloom = new List<Jellyfish>();
            int tries = 0;
            while (placed.Count < count && tries++ < count * 12)
            {
                Vector3 p = new Vector3(GameRandom.Encounter.Range(minX, maxX), 0f, spawnZ + GameRandom.Encounter.Range(0f, depth));
                bool ok = true;
                foreach (float gx in gapX) if (Mathf.Abs(p.x - gx) < 3.2f) ok = false;
                foreach (Vector3 q in placed) if ((q - p).sqrMagnitude < 2.2f * 2.2f) { ok = false; break; }
                if (!ok) continue;
                placed.Add(p);
                Jellyfish j = Spawn<Jellyfish>(moonJelly, p);
                if (j == null) continue;
                j.BeginDrift(current);
                j.BeginSting();
                bloom.Add(j);
            }
            Tip("Jellies are drawn to your light. When one glows it darts at you: step aside!");
            // The bloom is the encounter until it has drifted past the boat.
            yield return WaitForPod(bloom, (spawnZ + 30f + depth) / Tide + 2f);
        }

        IEnumerator LionsManes(VoyageDirector voyage)
        {
            int count = voyage.Progress > 0.7f ? 2 : 1;
            float drift = 0f;
            var group = new List<Jellyfish>();
            for (int i = 0; i < count; i++)
            {
                float side = i == 0 ? Side : -Mathf.Sign(group.Count > 0 ? group[0].transform.position.x : 1f);
                Vector3 p = new Vector3(side * GameRandom.Encounter.Range(Lane * 0.35f, Lane * 0.7f), 0f, spawnZ + i * 10f);
                Jellyfish j = Spawn<Jellyfish>(lionsMane, p);
                if (j == null) continue;
                j.BeginDrift(new Vector3(drift, 0f, 0f));
                j.BeginLash();
                group.Add(j);
            }
            Tip("A lion's mane! Its glowing tentacles whip across the lane: steer off the line");
            yield return WaitForPod(group, 30f);
        }

        IEnumerator Turtles(VoyageDirector voyage)
        {
            int count = voyage.Stage == 0 ? 1 : GameRandom.Encounter.Range(2, voyage.Progress > 0.6f ? 4 : 3);
            var group = new List<SeaCreature>();
            float side = Side;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = new Vector3(Mathf.Clamp(BoatX + side * (6f + i * 3f), -Lane, Lane), 0f, BoatZ + 30f + i * 6f);
                SeaCreature t = Spawn<SeaCreature>(turtle, p);
                if (t == null) continue;
                t.BeginSurfacer(side, i, Mathf.Max(2, Strikes));
                group.Add(t);
                side = -side;
            }
            Tip("A turtle is under your bow! When its bubbles boil, steer off them");
            yield return WaitForPod(group, 30f);
        }

        IEnumerator DolphinPod(VoyageDirector voyage)
        {
            int count = GameRandom.Encounter.Range(3, Mathf.RoundToInt(Mathf.Lerp(4f, 7f, Mathf.Clamp01(voyage.Progress))));
            float side = Side;
            int passes = Mathf.Min(2, Strikes);
            var pod = new List<SeaCreature>();
            for (int i = 0; i < count; i++)
            {
                // A staggered line out to one side, ahead of the boat.
                float x = side * (Lane + 8f + i * 1.8f);
                float z = BoatZ + 26f + i * 4f;
                SeaCreature d = Spawn<SeaCreature>(dolphin, new Vector3(x, 0f, z));
                if (d == null) continue;
                d.BeginPodPass(side, i, passes);
                pod.Add(d);
            }
            Tip("A dolphin pod is crossing. Slip between the splashes!");
            yield return WaitForPod(pod, 30f);
        }

        IEnumerator Mantas(VoyageDirector voyage)
        {
            int count = voyage.Progress > 0.6f ? 2 : 1;
            var group = new List<SeaCreature>();
            float side = Side;
            for (int i = 0; i < count; i++)
            {
                SeaCreature m = Spawn<SeaCreature>(manta, new Vector3(side * (Lane + 4f), 0f, BoatZ + 40f + i * 10f));
                if (m == null) continue;
                m.BeginBreacher(side, Strikes);
                group.Add(m);
                side = -side;
            }
            Tip("A manta's shadow! It will breach and land on the ring");
            yield return WaitForPod(group, 30f);
        }

        IEnumerator OrcaHunt(VoyageDirector voyage)
        {
            int count = GameRandom.Encounter.Range(2, voyage.Progress > 0.8f ? 5 : 4);
            float side = Side;
            var pod = new List<SeaCreature>();
            for (int i = 0; i < count; i++)
            {
                GameObject prefab = i == 0 ? orcaMale : orcaFemale;
                float s = i % 2 == 0 ? side : -side;
                SeaCreature o = Spawn<SeaCreature>(prefab, new Vector3(s * (Lane + 6f), 0f, BoatZ + 34f + i * 5f));
                if (o == null) continue;
                o.BeginCarousel(s, i / 2, Strikes);
                pod.Add(o);
            }
            if (HudView.Instance != null) HudView.Instance.Popup("Orcas are circling...");
            Tip("When an orca glows and turns, it charges in a straight line. Step aside!");
            if (AudioManager.Instance != null && pod.Count > 0) AudioManager.Instance.PlayCue(AudioManager.SeaCue.OrcaCall, pod[0].transform.position);
            yield return WaitForPod(pod, 40f);
        }

        IEnumerator OrcaWaveWash(VoyageDirector voyage)
        {
            // The pod lines up on the side that lets its wave shove the boat toward the nearest rock.
            float push = NearestHazardSide();
            float side = push != 0f ? -push : Side;
            int count = 3;
            var pod = new List<SeaCreature>();
            for (int i = 0; i < count; i++)
            {
                float x = side * (Lane + 6f);
                float z = BoatZ + 8f + i * 7f;
                SeaCreature o = Spawn<SeaCreature>(i == 1 ? orcaMale : orcaFemale, new Vector3(x, 0f, z));
                if (o == null) continue;
                o.BeginHunt(-side, 999f, 0f, z);   // stalk side by side...
                pod.Add(o);
            }
            if (HudView.Instance != null) HudView.Instance.Popup("The pod lines up...");
            if (AudioManager.Instance != null && pod.Count > 0) AudioManager.Instance.PlayCue(AudioManager.SeaCue.OrcaCall, pod[0].transform.position);
            yield return new WaitForSeconds(1.8f);
            foreach (SeaCreature o in pod) if (o != null && o.isActiveAndEnabled) o.BeginDive();   // ...and dives together
            yield return WashWave(-side, side * (Lane + 6f));
        }

        // -1/+1: which side of the boat the nearest rock or log ahead is on (0 = none).
        static float NearestHazardSide()
        {
            float best = float.MaxValue, sideOf = 0f;
            float bx = BoatX, bz = BoatZ;
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || o.IsCreature) continue;   // rocks and logs only
                Vector3 p = o.transform.position;
                if (p.z < bz || p.z > bz + 30f) continue;
                float d = Mathf.Abs(p.x - bx) + (p.z - bz) * 0.3f;
                if (d < best && Mathf.Abs(p.x - bx) > 1f) { best = d; sideOf = Mathf.Sign(p.x - bx); }
            }
            return sideOf;
        }

        // The wave the diving pod sends across the lane. Its glowing front shoves
        // the boat sideways as it passes (no damage, but it can push you into things).
        IEnumerator WashWave(float dir, float startX)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.WaveSweep, new Vector3(startX, 0f, BoatZ + 10f));
            float x = startX;
            float endX = -startX;
            bool pushed = false;
            float rippleTimer = 0f, splashTimer = 0f;
            OceanController ocean = OceanController.Instance;
            while (dir > 0f ? x < endX : x > endX)
            {
                float dt = Time.deltaTime;
                float prev = x;
                x += dir * washSpeed * 1.5f * dt;
                float boatZ = BoatZ;

                rippleTimer -= dt;
                if (rippleTimer <= 0f && ocean != null)
                {
                    rippleTimer = 0.09f;
                    for (int k = 0; k < 4; k++)
                    {
                        Vector3 p = new Vector3(x + Random.Range(-0.6f, 0.6f), 0f, boatZ - 8f + k * 13f + Random.Range(-3f, 3f));
                        ocean.AddRipple(p, 3.2f, 2.6f, 0.55f);
                    }
                }
                splashTimer -= dt;
                if (splashTimer <= 0f && VfxLibrary.Instance != null)
                {
                    splashTimer = 0.16f;
                    Vector3 p = new Vector3(x, 0f, boatZ + Random.Range(-6f, 34f));
                    if (ocean != null) p.y = ocean.GetWaterHeight(p);
                    VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, p);
                }

                BoatController boat = BoatController.Instance;
                if (!pushed && boat != null)
                {
                    float bx = boat.transform.position.x;
                    if ((prev - bx) * (x - bx) <= 0f)
                    {
                        pushed = true;
                        if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.WaveSweep, boat.transform.position, 0.8f);
                        if (!boat.IsDashing) boat.Push(new Vector3(dir * washPush, 0f, 0f));   // a dash cuts through the wave
                        if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, boat.transform.position);
                    }
                }
                yield return null;
            }
        }

        IEnumerator Humpbacks(VoyageDirector voyage)
        {
            // Humpbacks feed together: net after net goes down ahead of the boat, each one sliding to
            // follow your course before it settles, and the whales lunge up through them in quick
            // succession. Late in the voyage two nets go down at once: one where you're heading, one
            // where you'd dodge to.
            AttackDirector director = AttackDirector.Instance;
            int nets = 3 + (voyage.Progress > 0.85f ? 1 : 0) + Mathf.Max(0, voyage.Voyage - 1);
            bool pairs = voyage.Progress > 0.9f || voyage.Voyage > 1;
            for (int i = 0; i < nets; i++)
            {
                float ring = Telegraph * 1.15f + 0.5f;
                SpawnNet(ring, director != null ? director.PickAim() : AttackDirector.AimMode.Lead, 0f);
                if (pairs && i % 2 == 1)
                    SpawnNet(ring, i % 4 == 1 ? AttackDirector.AimMode.Read : AttackDirector.AimMode.Direct, Side * 7f);
                if (i == 0 && HudView.Instance != null) HudView.Instance.Popup("Humpbacks are bubble-net feeding!");
                yield return new WaitForSeconds(ring * 0.75f + 0.35f);
            }
            yield return new WaitForSeconds(2.5f);
        }

        void SpawnNet(float ring, AttackDirector.AimMode mode, float offsetX)
        {
            AttackDirector director = AttackDirector.Instance;
            float aimX = (director != null ? director.Aim(ring, mode).x : BoatX) + offsetX;
            float x = Mathf.Clamp(aimX, -Lane + 4f, Lane - 4f);
            float z = BoatZ + 1f + Tide * (ring + 0.2f);
            SeaCreature h = Spawn<SeaCreature>(humpback, new Vector3(x, 0f, z));
            if (h != null) h.BeginBubbleNet(ring, mode);
        }

        // ------------------------------------------------------------------ Kraken Hollow

        static bool HasOctopuses(VoyageDirector.Zone zone)
        {
            if (zone == null || zone.encounters == null) return false;
            foreach (var e in zone.encounters) if (IsOctopus(e.kind)) return true;
            return false;
        }

        static Octopus SpawnOctopus(Octopus.Kind kind, Vector3 p)
        {
            GameObject t = OctopusCreatures.Template(kind);
            if (t == null) return null;
            GameObject go = PoolManager.Spawn(t, p, Quaternion.identity);
            return go != null ? go.GetComponent<Octopus>() : null;
        }

        IEnumerator Ringlets(VoyageDirector voyage)
        {
            // Lurkers scattered ahead, half-sunk and dull; each stalks a slightly different line
            // (left of, on, right of the course you hold), so dodging one sideways can feed you to the next.
            int count = GameRandom.Encounter.Range(4, voyage.ZoneProgress > 0.5f || voyage.Voyage > 1 ? 8 : 7);
            var group = new List<Octopus>();
            for (int i = 0; i < count; i++)
            {
                float x = GameRandom.Encounter.Range(-Lane, Lane);
                float z = spawnZ - 20f + i * GameRandom.Encounter.Range(5f, 8f);
                Octopus o = SpawnOctopus(Octopus.Kind.Ringlet, new Vector3(x, 0f, z));
                if (o == null) continue;
                float slot = (i % 3 - 1) * GameRandom.Encounter.Range(2.2f, 3.4f);
                o.BeginRinglet(slot);
                group.Add(o);
            }
            Tip("Ringlets stalk your course. When one flares its blue rings it pounces: leave the red circle!");
            yield return WaitForPod(group, (spawnZ + 40f + count * 8f) / Tide + 4f);
        }

        IEnumerator DeepReachers(VoyageDirector voyage)
        {
            // One den, two from halfway through the zone (or on a later voyage): their slams take turns.
            int dens = voyage.ZoneProgress > 0.5f || voyage.Voyage > 1 ? 2 : 1;
            var arms = new List<Octopus>();
            for (int i = 0; i < dens; i++)
            {
                Octopus o = SpawnOctopus(Octopus.Kind.Reacher, new Vector3(0f, 0f, BoatZ + 60f));
                if (o == null) continue;
                o.BeginReacher(Mathf.Clamp(Strikes, 2, 3), 0.4f + i * 1.6f);
                arms.Add(o);
            }
            if (HudView.Instance != null) HudView.Instance.Popup("Something stirs below...");
            Tip("An arm rises and leans at you: get off the red path, or it grabs you. Dash to tear free!");
            yield return WaitForPod(arms, 40f);
        }

        IEnumerator Inkjets(VoyageDirector voyage)
        {
            int count = GameRandom.Encounter.Range(2, voyage.ZoneProgress > 0.5f || voyage.Voyage > 1 ? 4 : 3);
            float side = Side;
            int jets = Strikes >= 3 ? 2 : 1;
            var pod = new List<Octopus>();
            for (int i = 0; i < count; i++)
            {
                float s = i % 2 == 0 ? side : -side;
                Octopus o = SpawnOctopus(Octopus.Kind.Inkjet, new Vector3(s * (PlayArea.HalfWidth + 1.2f), 0f, BoatZ + 42f + i * 6f));
                if (o == null) continue;
                o.BeginInkjet(s, i, jets);
                pod.Add(o);
            }
            Tip("Inkjets jet along the red line and throw their web over the circle. Ink dims your lantern");
            yield return WaitForPod(pod, 35f);
        }

        IEnumerator Mimics(VoyageDirector voyage)
        {
            // Each poses beside a different chain, never in one.
            int count = GameRandom.Encounter.Range(2, 4);
            bool nightEyes = RunModifiers.TelegraphMul > 1.01f;
            var used = new HashSet<int>();
            var group = new List<Octopus>();
            for (int i = 0; i < count; i++)
            {
                Vector3 p;
                if (!BesideChain(used, out p))
                    p = new Vector3(GameRandom.Encounter.Range(-PlayArea.OrbHalfWidth, PlayArea.OrbHalfWidth), 0f, spawnZ);
                Octopus o = SpawnOctopus(Octopus.Kind.Mimic, p);
                if (o != null) { o.BeginMimic(nightEyes); group.Add(o); }
                if (i == 0) Tip("Not every orb is an orb: no sparkle, an odd bob, a hint of magenta...");
                yield return new WaitForSeconds(GameRandom.Encounter.Range(1.6f, 2.6f));
            }
            yield return WaitForPod(group, 20f);
        }

        // A spot about 2.8 m beside an orb of a chain that is still far ahead.
        static bool BesideChain(HashSet<int> used, out Vector3 p)
        {
            p = Vector3.zero;
            float bz = BoatZ;
            float half = PlayArea.OrbHalfWidth;
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Orb orb = thing as Orb;
                if (orb == null || orb.chainId == 0 || used.Contains(orb.chainId) || orb.IsGolden) continue;
                Vector3 o = orb.transform.position;
                if (o.z < bz + 55f || o.z > bz + 115f) continue;
                float s = o.x > 0f ? -1f : 1f;   // the side with more room
                float x = o.x + s * 2.8f;
                if (Mathf.Abs(x) > half) x = o.x - s * 2.8f;
                if (Mathf.Abs(x) > half) continue;
                used.Add(orb.chainId);
                p = new Vector3(x, 0f, o.z + GameRandom.Encounter.Range(-1f, 1f));
                return true;
            }
            return false;
        }

        IEnumerator Dumbos()
        {
            int count = GameRandom.Encounter.Range(4, 7);
            float seconds = GameRandom.Encounter.Range(10f, 13f);
            var flock = new List<Octopus>();
            for (int i = 0; i < count; i++)
            {
                Octopus o = SpawnOctopus(Octopus.Kind.Dumbo, new Vector3(BoatX + GameRandom.Encounter.Range(-3f, 3f), 0f, BoatZ + 45f + i * 2f));
                if (o == null) continue;
                o.BeginDumbo(i, count, seconds);
                flock.Add(o);
            }
            if (HudView.Instance != null) HudView.Instance.Popup("Dumbo octopuses! Follow their trail");
            yield return WaitForPod(flock, seconds + 4f);
        }

        IEnumerator GiantWhale()
        {
            giantWhaleUsed = true;
            if (giantWhale == null) yield break;
            giantWhale.TriggerNow();
            yield return null;
            while (giantWhale.IsActive) yield return null;
        }
    }
}
