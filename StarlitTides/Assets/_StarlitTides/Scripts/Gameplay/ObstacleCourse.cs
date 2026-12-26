// ObstacleCourse: now and then lays the sea out as a designed formation, so
// getting through takes reading ahead and choosing a line. Formation pieces are
// kept to 30-33% of the obstacles of ordinary sailing (counted piece by piece;
// set pieces, sea events, focused activities and bosses aside); the rest is the classic scattered rocks, logs and jellyfish
// of ObstacleSpawner, which stands down around each formation and set piece
// (HoldsFiller).
//
// Formations (each one always leaves a way through, sized from how far the boat
// can really steer between its rows at the zone's speed). No band is ever a wall
// with a single way through: every long stretch gets a narrower side opening, so
// from anywhere a clean line is a short steer away (the designed channel is
// where the orbs, doors and gates are):
//
//   Gate        a band across the lane with one or two main openings
//   ZigZag      walls whose openings swap sides: commit early or get caught
//   Slalom      half-walls from alternate edges, past the middle: weave
//   Fork        a divider splits the lane; one branch is closed at the end, but
//               it holds the orbs and a narrow window in the divider lets a sharp
//               player cut back across just before the dead end
//   Lagoon      a ring of pieces set into a wall: the only way on is in at the
//               front and out of a gap at the back, offset to one side
//   Doors       two pieces slide together and apart inside a wide opening: timing
//   Crossing    rows of drifting pieces sliding across open water
//   Turnstile   a long stone spinning in the opening of a wall
//   Rising      a wide, inviting opening where columns burst up out of the sea as
//               you come (rings mark the spots), leaving one narrow way through
//   Topple      a column or mast at the edge of an opening falls across it as you
//               come (a line of spikes shows where): go for the far side
//   RuneGates   gates whose beams switch on and off, openings on alternate sides
//
// Each zone has its own pieces (ObstacleKit) and its own mix; harder formations
// and narrower openings come with the run's progress. While a creature hunts,
// formations turn light (wide openings, nothing that moves); during sea events,
// activities and bosses only a few loose pieces drift by.
//
// Once per zone a SET PIECE takes over for half a minute: a themed run of rooms
// with its own banner (Old Harbour, Coral Maze, Sunken Temple, Ice Field, Ship
// Graveyard, Temple of the Deep). No hunters join in; getting through without a
// hit pays light, points and XP.
//
// Every run plays differently: at the start each run rolls its own leanings (how much it favours
// each formation, how wild the island bands curve) and the set pieces shuffle their rooms, so the
// course is planned and always fair but never the same twice (a daily voyage's seed fixes it for all).
//
// It also tells the orb chains where the openings are (GuideOrbX), so orbs
// trace a line through the course instead of sitting inside a wall.
// Added at runtime by RunSystems with the voyage.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class ObstacleCourse : MonoBehaviour
    {
        public static ObstacleCourse Instance { get; private set; }
        /// <summary>A set piece begins (its title) and ends (true when cleared without a hit).</summary>
        public static event System.Action<string> OnSetPieceStarted;
        public static event System.Action<bool> OnSetPieceFinished;
        /// <summary>True when the course lays out the rocks (ObstacleSpawner stands down).</summary>
        public static bool Active { get { return Instance != null && Instance.isActiveAndEnabled && Instance.spawner != null; } }

        enum Form { Gate, ZigZag, Slalom, Fork, Lagoon, Doors, Crossing, Turnstile, Rising, Topple, RuneGates, Arch }

        struct Spot
        {
            public float cz, x, yaw;
            public Piece piece;
            public GameObject prefab;      // a scene prefab instead (jellyfish, logs)
            public CourseMotion motion;
            public float a, b, c;
            public bool orb, loose, set;
        }

        struct Block { public float cz, x0, x1, halfZ; }

        class Palette
        {
            public Piece[] round, longs, posts;
            public Piece[] islets = new Piece[0];   // big islands: most of a band's width
            public Piece[] loose = new Piece[0];    // odd things drifting alone between formations (harbour posts, barrels)
            public float isletShare = 0.4f, markerChance = 0.45f;
            public Piece slider = Piece.Rock, toppler = Piece.Rock;
            // the pieces of the temple-style rooms (Rising, Turnstile, RuneGates, Arch)
            public Piece riser = Piece.Column, spinner = Piece.Lintel, gate = Piece.RuneGate, arch = Piece.Arch;
            public bool hasSlider, hasToppler, temple;
            public float longShare = 0.35f;
        }

        class SetPiece
        {
            public string title, hint;
            public Color tint;
            public Form[] rooms;
            public Palette palette;
        }

        readonly List<Spot> queue = new List<Spot>();
        readonly List<Block> blocks = new List<Block>();
        // The ways through each band (its channels, side openings and cracks): nothing that isn't part of the
        // formation may spawn in one (loose pieces, the classic filler, sea-event floes). Same layout as a Block.
        readonly List<Block> openings = new List<Block>();
        // Water kept for something the player is asked to sail to (a gate, a lantern, a beacon): no obstacle may
        // spawn there. Unlike the openings these outlive a dropped formation.
        readonly List<Block> reserved = new List<Block>();
        readonly List<Spot> plan = new List<Spot>();
        float cursor, planUntil, planBase;
        bool planSet;
        Form lastForm = Form.Gate;
        ObstacleSpawner spawner;

        // This run's leanings (rolled in ResetCourse from the run's seed).
        readonly float[] formBias = new float[System.Enum.GetValues(typeof(Form)).Length];
        float bandScale = 1f;

        // The formation being planned.
        Palette pal;
        float d, gapW;
        bool light;
        bool wallPosts = true;   // gate posts at each opening (not where a gate or arch stands in it)

        // Set pieces.
        enum SetState { None, Waiting, Running }
        SetState setState;
        int setStage = -1;
        float setEnd;
        int setHits;
        SetPiece current;

        /// <summary>True while the set piece is waiting to start or running: no new hunters then.</summary>
        public bool HoldsEncounters { get { return setState != SetState.None; } }
        public bool InSetPiece { get { return setState == SetState.Running; } }

        // Formation pieces stay at most FormationShare of the obstacles spawned this run (the classic
        // scattered rocks, logs and jellyfish of ObstacleSpawner are the rest). The classic filler stands
        // down from FillerLead metres before a formation until FillerTail after it.
        const float FormationShare = 0.33f, FillerLead = 18f, FillerTail = 12f;
        float fillerOffFrom = -1f, fillerOffUntil = -1f;
        int classicPieces, formationPieces;

        /// <summary>Share of this run's obstacles that came from formations (set pieces not counted).</summary>
        public float FormationPieceShare
        {
            get { int all = classicPieces + formationPieces; return all > 0 ? (float)formationPieces / all : 0f; }
        }

        /// <summary>ObstacleSpawner (and the loose pieces between formations) report each classic obstacle here.</summary>
        public void NoteClassic() { if (Counting) classicPieces++; }

        // Only ordinary sailing counts: an event, activity, boss or set piece is its own challenge and
        // keeps formations away, so the rocks it brings would only dilute the share.
        bool Counting
        {
            get
            {
                DifficultyManager difficulty = DifficultyManager.Instance;
                return setState != SetState.Running && !(difficulty != null && difficulty.Calm) && !OthersBusy;
            }
        }

        /// <summary>True while a formation or set piece owns the sea: the classic filler waits.</summary>
        public bool HoldsFiller { get { return setState == SetState.Running || (cursor > fillerOffFrom && cursor < fillerOffUntil); } }

        float SpawnZ { get { return spawner != null ? spawner.spawnZ : 112f; } }
        static float W { get { return PlayArea.ObstacleHalfWidth; } }
        static float Lane { get { return PlayArea.HalfWidth; } }
        static float R(float a, float b) { return GameRandom.Spawn.Range(a, b); }
        static bool Chance(float p) { return GameRandom.Spawn.Value < p; }
        static float Sign() { return GameRandom.Spawn.Value < 0.5f ? -1f : 1f; }

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        void OnEnable()
        {
            GameManager.OnRunStarted += ResetCourse;
            GameManager.OnRevived += HandleRevived;
            BoatController.OnHit += HandleHit;
        }

        void OnDisable()
        {
            GameManager.OnRunStarted -= ResetCourse;
            GameManager.OnRevived -= HandleRevived;
            BoatController.OnHit -= HandleHit;
        }

        void Start()
        {
            spawner = FindAnyObjectByType<ObstacleSpawner>();
            ResetCourse();
        }

        void HandleHit(Obstacle o) { if (setState == SetState.Running) setHits++; }

        void ResetCourse()
        {
            queue.Clear(); blocks.Clear(); openings.Clear(); reserved.Clear();
            cursor = 0f; planUntil = R(35f, 60f);   // the run opens with the classic scattered rocks
            fillerOffFrom = fillerOffUntil = -1f;
            classicPieces = formationPieces = 0;
            setState = SetState.None; setStage = -1; current = null;

            // Each run favours some formations and plays down others (none is ruled out), and has its
            // own coastline character: gentle bands one run, winding ones the next.
            for (int i = 0; i < formBias.Length; i++) formBias[i] = R(0.35f, 1.9f);
            formBias[GameRandom.Spawn.Range(0, formBias.Length)] *= 1.6f;   // this run's signature
            bandScale = R(0.65f, 1.4f);
        }

        // The zone starts over: nothing planned for the water ahead still holds, its set piece included.
        void HandleRevived()
        {
            queue.Clear(); blocks.Clear(); openings.Clear(); reserved.Clear();
            planUntil = cursor + R(35f, 60f);
            fillerOffFrom = fillerOffUntil = -1f;
            setState = SetState.None; setStage = -1; current = null;
        }

        // ------------------------------------------------------------------ the loop

        void Update()
        {
            GameManager game = GameManager.Instance;
            VoyageDirector voyage = VoyageDirector.Instance;
            DifficultyManager difficulty = DifficultyManager.Instance;
            if (spawner == null || game == null || voyage == null || !game.IsPlaying) return;

            float metres = DifficultyManager.MetresThisFrame;
            cursor += metres;
            SpawnDue();
            for (int i = blocks.Count - 1; i >= 0; i--)
                if (blocks[i].cz < cursor - SpawnZ - 40f) blocks.RemoveAt(i);
            for (int i = openings.Count - 1; i >= 0; i--)
                if (openings[i].cz < cursor - SpawnZ - 40f) openings.RemoveAt(i);
            for (int i = reserved.Count - 1; i >= 0; i--)
                if (reserved[i].cz < cursor - SpawnZ - 40f) reserved.RemoveAt(i);

            bool calm = difficulty != null && difficulty.Calm;
            UpdateSetPiece(voyage, calm);
            if (calm)
            {
                if (setState != SetState.Running) DropPending();
                planUntil = Mathf.Max(planUntil, cursor + 6f);
                return;
            }

            float filler = difficulty != null ? difficulty.FillerScale : 1f;
            // A big hunt just started: don't send the rest of a heavy formation into it.
            if (filler < 0.5f && setState != SetState.Running) DropPending();

            if (setState != SetState.Running && cursor >= planUntil) PlanNext(voyage, difficulty, filler);
        }

        void SpawnDue()
        {
            int n = 0;
            while (n < queue.Count && queue[n].cz <= cursor) n++;
            for (int i = 0; i < n; i++) SpawnSpot(queue[i]);
            if (n > 0) queue.RemoveRange(0, n);
        }

        void SpawnSpot(Spot s)
        {
            Vector3 p = new Vector3(s.x, 0f, SpawnZ - (cursor - s.cz));
            if (s.orb)
            {
                OrbSpawner orbs = OrbSpawner.Instance;
                if (orbs == null || orbs.orbPrefab == null || OrbSpawner.ActiveOrbs() >= orbs.maxActiveOrbs) return;
                GameObject go = PoolManager.Spawn(orbs.orbPrefab, p, Quaternion.identity);
                Orb orb = go != null ? go.GetComponent<Orb>() : null;
                if (orb == null) return;
                orb.lightValue = DifficultyManager.Instance != null ? DifficultyManager.Instance.OrbValue : 0.04f;
                orbs.NoteBonusOrbs(1f);
                return;
            }
            GameObject prefab = s.prefab != null ? s.prefab : ObstacleKit.Template(s.piece);
            if (prefab == null) return;
            if (s.loose && !IsFair(p, prefab)) return;
            GameObject spawned = PoolManager.Spawn(prefab, p, Quaternion.Euler(0f, s.yaw, 0f));
            if (spawned != null && !s.set)
            {
                if (!s.loose) formationPieces++;
                else if (Counting) classicPieces++;
            }
            CourseObstacle piece = spawned != null ? spawned.GetComponent<CourseObstacle>() : null;
            if (piece != null && s.motion != CourseMotion.None) piece.Configure(s.motion, s.a, s.b, s.c);
        }

        void DropPending()
        {
            bool dropped = false;
            for (int i = queue.Count - 1; i >= 0; i--)
                if (!queue[i].set) { queue.RemoveAt(i); dropped = true; }
            if (!dropped) return;
            fillerOffUntil = Mathf.Min(fillerOffUntil, cursor);   // the classic rocks take over again
            for (int i = blocks.Count - 1; i >= 0; i--)
                if (blocks[i].cz > cursor) blocks.RemoveAt(i);
            for (int i = openings.Count - 1; i >= 0; i--)
                if (openings[i].cz > cursor) openings.RemoveAt(i);
        }

        /// <summary>Keeps a stretch of water (2 x halfX by 2 x halfZ round p) free: no rock, log or loose piece spawns
        /// in it, and the next formation starts beyond it. Ask before p comes into the spawn row (about 20 m past
        /// SpawnZ): what is already out stays.</summary>
        public void Reserve(Vector3 p, float halfX, float halfZ)
        {
            float cz = Cz(p.z);
            reserved.Add(new Block { cz = cz, x0 = p.x - halfX, x1 = p.x + halfX, halfZ = halfZ });
            planUntil = Mathf.Max(planUntil, cz + halfZ + 6f);
        }

        /// <summary>True if this row of the sea crosses a reserved stretch, wherever it lies across the lane.</summary>
        public bool InReservedRow(float z, float radius)
        {
            float cz = Cz(z);
            foreach (Block b in reserved) if (Mathf.Abs(b.cz - cz) < b.halfZ + radius) return true;
            return false;
        }

        /// <summary>A sea event or gate run begins: the rest of a formation still on its way is called off.</summary>
        public void StandDown() { if (setState != SetState.Running) DropPending(); }

        // ------------------------------------------------------------------ planning

        /// <summary>A sea event, a focused activity or a boss is on: only the classic rocks then.</summary>
        static bool OthersBusy
        {
            get
            {
                return (SeaEventDirector.Instance != null && SeaEventDirector.Instance.Busy)
                    || (ActivityDirector.Instance != null && (ActivityDirector.Instance.HoldsEncounters || ActivityDirector.Instance.NeedsOpenSea))
                    || (BossDirector.Instance != null && BossDirector.Instance.Busy);
            }
        }

        void PlanNext(VoyageDirector voyage, DifficultyManager difficulty, float filler)
        {
            pal = PaletteFor(voyage.ZoneIndex);
            int loop = Mathf.Max(0, voyage.Voyage - 1);
            d = Mathf.Clamp01(Mathf.Clamp01(voyage.Progress / 1.2f) * 0.85f + voyage.ZoneProgress * 0.1f + loop * 0.15f);

            // (An activity that leaves room for hunters leaves room for a light formation too.)
            bool others = OthersBusy;
            if (ActivityDirector.Instance != null && ActivityDirector.Instance.Busy) filler = Mathf.Min(filler, 0.8f);
            float reference = difficulty != null ? difficulty.ReferenceTide : 8f;
            float start = Mathf.Max(planUntil, cursor + 1f);

            if (others || filler < 0.5f)
            {
                // The event, activity, boss or hunt is the challenge: just the classic scattered rocks
                // (thinned by the filler scale as before); look again in a little while.
                planUntil = start + 40f * R(0.8f, 1.2f);
                return;
            }

            light = filler < 0.95f;
            if (light) d = Mathf.Max(0f, d - 0.25f);
            gapW = Mathf.Lerp(7.6f, 4.9f, d) + (light ? 1.6f : 0f);

            Form form = Choose(voyage.Stage, filler);
            int blocksBefore = blocks.Count;
            BeginPlan(start, false);
            float length = Build(form);

            // Keep formation pieces to a third of the obstacles: if this one would push the share past
            // FormationShare, drop it and let the classic rocks run on until there is room for it.
            int pieces = 0, queued = 0;
            foreach (Spot s in plan) if (!s.orb && !s.loose) pieces++;
            foreach (Spot s in queue) if (!s.orb && !s.loose && !s.set) queued++;
            int formationAfter = formationPieces + queued + pieces;
            if (formationAfter > FormationShare * (classicPieces + formationAfter))
            {
                plan.Clear();
                blocks.RemoveRange(blocksBefore, blocks.Count - blocksBefore);
                planUntil = cursor + R(14f, 22f);
                return;
            }
            Commit();
            lastForm = form;

            // The classic scattered rocks stand down around the formation and own the sea again after it.
            fillerOffFrom = start - FillerLead;
            fillerOffUntil = start + length + FillerTail;
            // (Shorter breaks while the share is under 30%, longer ones as it nears the cap.)
            float rest = FormationPieceShare < 0.3f ? R(14f, 24f) : R(25f, 40f);
            if (Chance(0.5f))
            {
                // Now and then one of the zone's pieces drifts by among the classic rocks.
                BeginPlan(start + length, false);
                Loose(R(FillerTail + 10f, FillerTail + rest));
                Commit();
            }
            planUntil = start + length + FillerTail + rest;
        }

        Form Choose(int stage, float filler)
        {
            var options = new List<Form>();
            var weights = new List<float>();
            void Add(Form f, float w) { if (w > 0f && f != lastForm) { options.Add(f); weights.Add(w * formBias[(int)f]); } }

            if (filler < 0.75f)
            {
                Add(Form.Gate, 2f);
                Add(Form.Slalom, 1.5f);
            }
            else
            {
                Add(Form.Gate, d < 0.4f ? 2.2f : 0.8f);
                Add(Form.ZigZag, 1.6f + d * 1.5f);
                Add(Form.Slalom, 1.8f);
                Add(Form.Fork, stage >= 1 || d > 0.08f ? 1.4f : 0.6f);
                Add(Form.Lagoon, 1.3f);
                if (!light)
                {
                    if (pal.hasSlider) Add(Form.Doors, d > 0.12f ? 1.2f + d : 0f);
                    if (pal.hasSlider) Add(Form.Crossing, d > 0.25f ? 0.9f + d : 0f);
                    if (pal.hasToppler) Add(Form.Topple, 1.1f + d * 0.6f);
                    if (pal.temple)
                    {
                        Add(Form.Rising, 1.2f);
                        Add(Form.RuneGates, 1.1f);
                        Add(Form.Turnstile, 1f);
                    }
                }
            }
            if (options.Count == 0) return Form.Gate;
            float total = 0f;
            foreach (float w in weights) total += w;
            float roll = GameRandom.Spawn.Value * total;
            for (int i = 0; i < options.Count; i++)
            {
                roll -= weights[i];
                if (roll <= 0f) return options[i];
            }
            return options[options.Count - 1];
        }

        void BeginPlan(float baseCz, bool set) { plan.Clear(); planBase = baseCz; planSet = set; }

        void Commit()
        {
            foreach (Spot s in plan) queue.Add(s);
            queue.Sort((a, b) => a.cz.CompareTo(b.cz));
            plan.Clear();
        }

        float Build(Form form)
        {
            switch (form)
            {
                case Form.Gate: return BuildGate();
                case Form.ZigZag: return BuildZigZag();
                case Form.Slalom: return BuildSlalom();
                case Form.Fork: return BuildFork();
                case Form.Lagoon: return BuildLagoon();
                case Form.Doors: return BuildDoors();
                case Form.Crossing: return BuildCrossing();
                case Form.Turnstile: return BuildTurnstile();
                case Form.Rising: return BuildRising();
                case Form.Topple: return BuildTopple();
                case Form.RuneGates: return BuildRuneGates();
                case Form.Arch: return BuildArch();
            }
            return 0f;
        }

        // ------------------------------------------------------------------ placing helpers

        /// <summary>Metres of sea between two rows whose openings are 'dx' apart: the time to react and
        /// steer across at the boat's real speed, with slack early in the run and little late.</summary>
        float RowGap(float dx)
        {
            BoatController boat = BoatController.Instance;
            float steer = (boat != null ? boat.lateralSpeed * boat.Handling : 12.5f) * 0.85f;
            float tide = DifficultyManager.Instance != null ? DifficultyManager.Instance.ReferenceTide : 8f;
            return Mathf.Max(14f, tide * (Mathf.Abs(dx) / steer + 0.55f) * Mathf.Lerp(1.45f, 1.1f, d) + 4f);
        }

        float MaxGapX(float width) { return Mathf.Max(0f, Lane - width * 0.5f - 0.8f); }

        void Put(Piece p, float x, float z, float yaw = 0f, CourseMotion m = CourseMotion.None, float a = 0f, float b = 0f, float c = 0f)
        {
            plan.Add(new Spot { cz = planBase + z, x = x, yaw = yaw, piece = p, motion = m, a = a, b = b, c = c, set = planSet });
            // Moving pieces don't steer the orbs (an orb in a gate or turnstile is the lure), nor does the
            // arch, whose opening is the way through.
            if (m == CourseMotion.Slide || m == CourseMotion.Spin || m == CourseMotion.Pulse || ObstacleKit.IsArchway(p)) return;
            float span = ObstacleKit.Span(p);
            float along = Mathf.Abs(Mathf.Cos(yaw * Mathf.Deg2Rad));
            float halfX = ObstacleKit.IsLong(p) || ObstacleKit.IsGateway(p) ? Mathf.Lerp(1.1f, span, along) : span;
            float halfZ = ObstacleKit.IsLong(p) ? Mathf.Lerp(span, 1.1f, along) : ObstacleKit.IsIslet(p) ? span * 0.8f : 1.2f;
            if (m == CourseMotion.Topple)
            {
                float dir = Mathf.Cos(yaw * Mathf.Deg2Rad) >= 0f ? 1f : -1f;
                float far = x + dir * ObstacleKit.FallLength(p);
                AddBlock(z, Mathf.Min(x, far) - 0.7f, Mathf.Max(x, far) + 0.7f, 1.2f);
                return;
            }
            AddBlock(z, x - halfX, x + halfX, halfZ);
        }

        void AddBlock(float z, float x0, float x1, float halfZ)
        {
            blocks.Add(new Block { cz = planBase + z, x0 = x0, x1 = x1, halfZ = halfZ });
        }

        void KeepOpen(float z, float x0, float x1, float halfZ)
        {
            openings.Add(new Block { cz = planBase + z, x0 = x0, x1 = x1, halfZ = halfZ });
        }

        /// <summary>True if something 'radius' across at p would stand in reserved water, or in one of a band's openings
        /// (or just in front of or behind one): only the formation's own pieces may be there.</summary>
        public bool InOpening(Vector3 p, float radius)
        {
            float cz = Cz(p.z);
            foreach (Block b in openings)
                if (Mathf.Abs(b.cz - cz) < b.halfZ + radius && p.x + radius > b.x0 && p.x - radius < b.x1) return true;
            foreach (Block b in reserved)
                if (Mathf.Abs(b.cz - cz) < b.halfZ + radius && p.x + radius > b.x0 && p.x - radius < b.x1) return true;
            return false;
        }

        void OrbAt(float x, float z)
        {
            plan.Add(new Spot { cz = planBase + z, x = Mathf.Clamp(x, -PlayArea.OrbHalfWidth, PlayArea.OrbHalfWidth), orb = true, set = planSet });
        }

        void Loose(float z)
        {
            VoyageDirector v = VoyageDirector.Instance;
            Spot s = new Spot { cz = planBase + z, loose = true, set = planSet, yaw = R(0f, 360f) };
            float roll = GameRandom.Spawn.Value;
            float jelly = v != null ? v.Current.jellyChance : 0f, log = v != null ? v.Current.logChance * 0.6f : 0f;
            if (roll < jelly && spawner.jellyfishPrefabs.Length > 0) s.prefab = spawner.jellyfishPrefabs[GameRandom.Spawn.Range(0, spawner.jellyfishPrefabs.Length)];
            else if (roll < jelly + log) s.piece = FillerLong(v != null ? v.ZoneIndex : 0);
            else if (pal.loose.Length > 0 && Chance(0.5f)) s.piece = Pick(pal.loose);
            else if (pal.islets.Length > 0 && Chance(0.2f)) s.piece = Pick(pal.islets);
            else s.piece = Pick(pal.round);
            s.x = R(-W * 0.92f, W * 0.92f);
            plan.Add(s);
        }

        static Piece Pick(Piece[] set) { return set[GameRandom.Spawn.Range(0, set.Length)]; }

        static Piece Smallest(Piece[] set)
        {
            Piece best = set[0];
            foreach (Piece p in set) if (ObstacleKit.Span(p) < ObstacleKit.Span(best)) best = p;
            return best;
        }

        // The shape of the band being laid: a gentle curve and slant, so a row of islands never reads as a line.
        float bandAmp, bandFreq, bandPhase, bandTilt;

        float BandZ(float x) { return bandAmp * Mathf.Sin(x * bandFreq + bandPhase) + bandTilt * x; }

        /// <summary>A band of islands, reefs or ruins across the lane at z, open only at the given channels
        /// (from, to). It curves and slants, its islands stand at different depths and sizes, and now and
        /// then two of them leave a tight crack between them: a risky shortcut with an orb in it.</summary>
        void Wall(float z, params Vector2[] gaps)
        {
            bandAmp = R(0.8f, 2.2f) * bandScale;
            bandFreq = R(0.08f, 0.16f);
            bandPhase = R(0f, 6.28f);
            bandTilt = R(-0.07f, 0.07f);
            var open = new List<Vector2>(gaps);
            AddSideOpenings(open);
            open.Sort((a, b) => a.x.CompareTo(b.x));
            // Keep every opening clear: as deep as the band wanders (its curve and slant, and islands set in front
            // of or behind it) plus a little in front and behind, so nothing parks just outside the mouth either.
            float wander = Mathf.Abs(bandAmp) + Mathf.Abs(bandTilt) * W + 1.4f;
            foreach (Vector2 g in open) KeepOpen(z, g.x, g.y, wander + 2.5f);
            float x = -W - 1.5f;
            bool first = true;
            foreach (Vector2 g in open)
            {
                Segment(z, x, g.x, wallPosts && !first, wallPosts);
                x = g.y;
                first = false;
            }
            Segment(z, x, W + 1.5f, wallPosts && open.Count > 0, false);
        }

        /// <summary>Longest stretch of band (inside the lane) left without an opening: from anywhere a
        /// boat is never more than half of it from a way through, so no band is a wall.</summary>
        float MaxSolid { get { return Mathf.Lerp(10.5f, 13.5f, d); } }

        /// <summary>Width of a side opening: narrower than the main channel (hard), but always wide
        /// enough for the boat to get through clean.</summary>
        float SideOpening { get { return Mathf.Max(4.4f, gapW * 0.85f); } }

        /// <summary>Cuts extra openings into every long stretch of a band, so a band always has several
        /// ways through: the designed channel (with its orbs, door or gate) and narrower side ones.</summary>
        void AddSideOpenings(List<Vector2> open)
        {
            float w = SideOpening, max = MaxSolid;
            for (int guard = 0; guard < 8; guard++)
            {
                open.Sort((a, b) => a.x.CompareTo(b.x));
                // The longest solid stretch inside the lane.
                float bestA = 0f, bestB = 0f, edge = -Lane;
                for (int i = 0; i <= open.Count; i++)
                {
                    float a = edge, b = i < open.Count ? Mathf.Min(open[i].x, Lane) : Lane;
                    if (b - a > bestB - bestA) { bestA = a; bestB = b; }
                    if (i < open.Count) edge = Mathf.Max(edge, open[i].y);
                }
                if (bestB - bestA <= max) return;
                // Split it somewhere near its middle (never right against the lane edge).
                float lo = Mathf.Max(bestA + 2.5f + w * 0.5f, -MaxGapX(w)), hi = Mathf.Min(bestB - 2.5f - w * 0.5f, MaxGapX(w));
                if (hi < lo) return;
                float mid = (lo + hi) * 0.5f, spread = (hi - lo) * 0.3f;
                open.Add(Opening(R(mid - spread, mid + spread), w));
            }
        }

        /// <summary>Fills [from, to] with islands and their small rocks, near enough that the boat can't
        /// slip between them (apart from the odd crack). A channel is sometimes marked by one natural
        /// marker beside it: a buoy, a sea stack, a lone column.</summary>
        void Segment(float z, float from, float to, bool markLeft, bool markRight)
        {
            if (to - from < 0.6f) return;
            if (markRight && pal.posts.Length > 0 && Chance(pal.markerChance))
            {
                Piece m = Pick(pal.posts);
                float s = ObstacleKit.Span(m);
                if (to - from >= s * 2f) { Put(m, to - s, z + BandZ(to - s) + R(-0.8f, 0.8f), R(0f, 360f)); to -= s * 2f + R(0f, 0.3f); }
            }
            if (markLeft && pal.posts.Length > 0 && Chance(pal.markerChance))
            {
                Piece m = Pick(pal.posts);
                float s = ObstacleKit.Span(m);
                if (to - from >= s * 2f) { Put(m, from + s, z + BandZ(from + s) + R(-0.8f, 0.8f), R(0f, 360f)); from += s * 2f + R(0f, 0.3f); }
            }
            float x = from;
            int guard = 0;
            while (to - x > 0.5f && guard++ < 40)
            {
                float room = to - x;
                Piece p = Pick(pal.round);
                float roll = GameRandom.Spawn.Value;
                if (pal.islets.Length > 0 && roll < pal.isletShare)
                {
                    Piece i = Pick(pal.islets);
                    if (room >= ObstacleKit.Span(i) * 1.6f) p = i;
                }
                else if (pal.longs.Length > 0 && roll < pal.isletShare + pal.longShare)
                {
                    Piece l = Pick(pal.longs);
                    if (room >= ObstacleKit.Span(l) * 2f) p = l;
                }
                float s = ObstacleKit.Span(p);
                if (room < s * 2f)
                {
                    // The end of the stretch: the smallest piece, pushed back against the one before it
                    // so it never pokes out into the channel.
                    p = Smallest(pal.round); s = ObstacleKit.Span(p);
                    if (to - from < s * 2f) break;   // a sliver: leave it open (the channel is just wider)
                }
                float cx = Mathf.Max(from + s, Mathf.Min(x + s, to - s));
                bool longPiece = ObstacleKit.IsLong(p);
                // Long pieces lie at a slant; islands sit a little in front of or behind the band.
                float yaw = longPiece ? (Chance(0.5f) ? 0f : 180f) + R(-28f, 28f) : R(0f, 360f);
                float depth = R(-1.4f, 1.4f) * Mathf.Clamp01(s / 2f + 0.3f);
                float cz = z + BandZ(cx) + depth;
                Put(p, cx, cz, yaw);
                // A big piece gets a small rock or two tucked in beside it (inside its own width).
                if (s >= 2.4f && Chance(0.55f))
                {
                    Piece t = Pick(pal.round);
                    float ts = ObstacleKit.Span(t);
                    float tx = Mathf.Clamp(cx + R(-s * 0.45f, s * 0.45f), from + ts, to - ts);
                    Put(t, tx, cz + Sign() * R(s * 0.75f, s + 0.6f), R(0f, 360f));
                }
                float next = longPiece ? R(-0.6f, 0.2f) : R(-0.3f, 0.35f);   // longs at a slant cover less: overlap them
                if (!light && Chance(Mathf.Lerp(0.12f, 0.22f, d)) && to - (cx + s) > 7f)
                {
                    // A crack between two islands: tight, but the boat fits through clean.
                    next = R(2.4f, 2.8f);
                    KeepOpen(z + BandZ(cx + s + next * 0.5f), cx + s, cx + s + next, 3f);
                    if (Chance(0.6f)) OrbAt(cx + s + next * 0.5f, z + BandZ(cx + s + next * 0.5f));
                }
                x = cx + s + next;
            }
        }

        /// <summary>A long island down the lane at x from z0 to z1 (a divider): islands, reefs and long pieces
        /// turned to lie along it, wandering a little from side to side.</summary>
        void Divider(float x, float z0, float z1)
        {
            float z = z0;
            float wander = R(0f, 6.28f);
            int guard = 0;
            while (z1 - z > 0.5f && guard++ < 30)
            {
                Piece p = Pick(pal.round);
                float roll = GameRandom.Spawn.Value;
                if (pal.islets.Length > 0 && roll < 0.45f)
                {
                    Piece i = Pick(pal.islets);
                    if (z1 - z >= ObstacleKit.Span(i) * 1.6f) p = i;
                }
                else if (pal.longs.Length > 0 && roll < 0.75f)
                {
                    Piece l = Pick(pal.longs);
                    if (z1 - z >= ObstacleKit.Span(l) * 2f) p = l;
                }
                float s = ObstacleKit.Span(p);
                bool longPiece = ObstacleKit.IsLong(p);
                float along = s;
                float cz = Mathf.Min(z + along, z1 - along);
                if (z1 - z < along * 2f) cz = (z + z1) * 0.5f;
                Put(p, x + Mathf.Sin(cz * 0.12f + wander) * 0.9f, cz, longPiece ? 90f + R(-15f, 15f) : R(0f, 360f));
                z = cz + along + R(-0.3f, 0.3f);
            }
        }

        Vector2 Opening(float centre, float width) { return new Vector2(centre - width * 0.5f, centre + width * 0.5f); }

        // ------------------------------------------------------------------ formations

        float BuildGate()
        {
            if (d < 0.35f || light)
            {
                float a = R(-MaxGapX(gapW), -gapW * 0.8f), b = R(gapW * 0.8f, MaxGapX(gapW));
                Wall(0f, Opening(a, gapW), Opening(b, gapW));
            }
            else Wall(0f, Opening(R(-MaxGapX(gapW), MaxGapX(gapW)), gapW));
            return 4f;
        }

        float BuildZigZag()
        {
            int rows = 2 + (d > 0.35f ? 1 : 0) + (d > 0.7f ? 1 : 0);
            float max = MaxGapX(gapW);
            float x = Sign() * R(0.3f, 0.85f) * max, z = 0f;
            Wall(z, Opening(x, gapW));
            for (int i = 1; i < rows; i++)
            {
                float nx = -Mathf.Sign(x) * R(0.3f, 0.9f) * max;
                if (Mathf.Abs(nx - x) < 9f) nx = -Mathf.Sign(x) * Mathf.Min(max, Mathf.Abs(x) + 9f);
                z += RowGap(nx - x);
                Wall(z, Opening(nx, gapW));
                x = nx;
            }
            return z + 4f;
        }

        float BuildSlalom()
        {
            int rows = light ? 2 : 3 + (d > 0.5f ? 1 : 0) + (d > 0.8f ? 1 : 0);
            float side = Sign(), z = 0f, lastTip = 0f;
            for (int i = 0; i < rows; i++)
            {
                float k = R(Mathf.Lerp(1f, 4f, d), Mathf.Lerp(4f, 8f, d)) * (light ? 0.5f : 1f);
                float tip = -side * k;   // the wall reaches past the middle by k
                if (i > 0) z += RowGap(Mathf.Abs(tip - lastTip) + 3f);
                if (side < 0f) Segment(z, -W - 1.2f, tip, false, true);
                else Segment(z, tip, W + 1.2f, true, false);
                lastTip = tip;
                side = -side;
            }
            return z + 4f;
        }

        float BuildFork()
        {
            float c = R(-5f, 5f);
            // The window has to be long enough to steer across the divider (islands up to 6 m wide) at speed.
            float window = Mathf.Max(Mathf.Lerp(9f, 6.5f, d), RowGap(8f) * 0.8f) + (light ? 2f : 0f);
            float length = Mathf.Max(RowGap(14f) * 1.3f + 10f, window + 18f);
            float closed = Sign();
            float edge = closed * (W + 1.2f);
            float winStart = length - 3f - window;
            Divider(c, 0f, winStart);
            Divider(c, length - 3f, length + 1.5f);
            // The dead end, and the orbs that tempt you into it. It keeps one narrow way out near the
            // outer edge, so a player who misses the window can still squeeze through.
            float squeeze = SideOpening;
            float outer = closed * (Lane - squeeze * 0.5f - R(0.8f, 3f));
            Vector2 exit = Opening(outer, squeeze);
            if (closed < 0f) { Segment(length, edge, exit.x, false, true); Segment(length, exit.y, c - 0.8f, true, false); }
            else { Segment(length, c + 0.8f, exit.x, false, true); Segment(length, exit.y, edge, true, false); }
            float lane = (c + closed * Lane) * 0.5f;
            for (int i = 0; i < 3; i++) OrbAt(lane + R(-1f, 1f), Mathf.Lerp(length * 0.25f, winStart - 2f, i / 2f));
            // The open branch isn't a free ride either.
            float openLane = (c - closed * Lane) * 0.5f;
            Put(Pick(pal.round), openLane + R(-2f, 2f), length * 0.5f, R(0f, 360f));
            return length + 4f;
        }

        float BuildLagoon()
        {
            float radius = Mathf.Lerp(6.6f, 5.6f, d);
            float cx = R(-Lane + radius + 2f, Lane - radius - 2f);
            float cz = radius;
            // The ring sits in a wall: through it is the way on (early on, also round the side).
            if (d < 0.3f || light)
            {
                float other = cx > 0f ? R(-MaxGapX(gapW), Mathf.Min(-gapW, cx - radius - gapW * 1.2f)) : R(Mathf.Max(gapW, cx + radius + gapW * 1.2f), MaxGapX(gapW));
                Wall(cz, new Vector2(cx - radius - 0.6f, cx + radius + 0.6f), Opening(other, gapW));
            }
            else Wall(cz, new Vector2(cx - radius - 0.6f, cx + radius + 0.6f));

            float inAngle = -90f + R(-30f, 30f);
            float outSide = Sign();
            float outAngle = 90f + outSide * R(25f, 55f) * (0.6f + d * 0.6f);
            float inHalf = Mathf.Asin(Mathf.Clamp01((gapW * 0.5f + 0.4f) / radius)) * Mathf.Rad2Deg;
            float outHalf = Mathf.Asin(Mathf.Clamp01((gapW * 0.48f + 0.3f) / radius)) * Mathf.Rad2Deg;
            float angle = inAngle + inHalf;
            int guard = 0;
            while (guard++ < 40)
            {
                Piece p = Pick(pal.round);
                float s = ObstacleKit.Span(p);
                float step = (s * 2f + 0.3f) / radius * Mathf.Rad2Deg;
                float a = angle + step * 0.5f;
                if (a > inAngle + 360f - inHalf) break;
                if (Mathf.Abs(Mathf.DeltaAngle(a, outAngle)) < outHalf + step * 0.45f) { angle = outAngle + outHalf; continue; }
                float rad = a * Mathf.Deg2Rad;
                Put(p, cx + Mathf.Cos(rad) * radius, cz + Mathf.Sin(rad) * radius, R(0f, 360f));
                angle += step;
            }
            // Treasure inside, curving from the way in to the way out.
            Vector2 enter = new Vector2(Mathf.Cos(inAngle * Mathf.Deg2Rad), Mathf.Sin(inAngle * Mathf.Deg2Rad)) * (radius - 2f);
            Vector2 exit = new Vector2(Mathf.Cos(outAngle * Mathf.Deg2Rad), Mathf.Sin(outAngle * Mathf.Deg2Rad)) * (radius - 2f);
            for (int i = 0; i < 4; i++)
            {
                float t = i / 3f;
                Vector2 q = Vector2.Lerp(enter, exit, t) * (1f - 0.5f * Mathf.Sin(t * Mathf.PI));
                OrbAt(cx + q.x, cz + q.y);
            }
            return cz + radius + 4f;
        }

        float BuildDoors()
        {
            Piece door = pal.slider;
            float s = ObstacleKit.Span(door);
            float open = Mathf.Lerp(6.5f, 4.8f, d);
            float width = 4f * s + open;
            int rows = d > 0.55f ? 2 : 1;
            float z = 0f, x = 0f;
            for (int i = 0; i < rows; i++)
            {
                float nx = i == 0 ? R(-MaxGapX(width), MaxGapX(width)) : -Mathf.Sign(x) * R(0.2f, 0.8f) * MaxGapX(width);
                if (i > 0) z += RowGap(nx - x) + 2f;
                x = nx;
                Wall(z, Opening(x, width));
                float period = Mathf.Lerp(3.8f, 2.7f, d) * R(0.9f, 1.1f);
                float amp = width * 0.25f - s;
                float phase = R(0f, 1f);
                Put(door, x - width * 0.25f, z, R(-6f, 6f), CourseMotion.Slide, amp, period, phase);
                Put(door, x + width * 0.25f, z, 180f + R(-6f, 6f), CourseMotion.Slide, amp, period, phase + 0.5f);
            }
            return z + 4f;
        }

        float BuildCrossing()
        {
            Piece p = pal.slider;
            int rows = 2 + (d > 0.5f ? 1 : 0);
            int per = d > 0.6f ? 3 : 2;
            float spacing = W * 2f / per;
            float rowGap = Mathf.Lerp(13f, 10f, d) + ObstacleKit.Span(p);
            for (int r = 0; r < rows; r++)
            {
                float period = R(4.2f, 6f) * Mathf.Lerp(1f, 0.8f, d);
                float phase = R(0f, 1f);
                float shift = R(0f, spacing);
                for (int k = 0; k < per; k++)
                {
                    float home = -W + shift + spacing * k;
                    if (home > W) home -= W * 2f;
                    Put(p, home, r * rowGap, R(-8f, 8f), CourseMotion.Slide, spacing * 0.45f, period, phase + (r % 2) * 0.5f);
                }
            }
            return (rows - 1) * rowGap + 4f;
        }

        float BuildTurnstile()
        {
            float s = ObstacleKit.Span(pal.spinner);
            float width = s * 2f + 2.8f;
            int rows = d > 0.65f ? 2 : 1;
            float z = 0f, x = 0f;
            for (int i = 0; i < rows; i++)
            {
                float nx = i == 0 ? R(-MaxGapX(width), MaxGapX(width)) : -Mathf.Sign(x) * R(0.3f, 0.8f) * MaxGapX(width);
                if (i > 0) z += RowGap(nx - x) + 3f;
                x = nx;
                Wall(z, Opening(x, width));
                Put(pal.spinner, x, z, R(0f, 180f), CourseMotion.Spin, Sign() * Mathf.Lerp(55f, 85f, d));
            }
            return z + 5f;
        }

        float BuildRising()
        {
            int rows = d > 0.5f ? 2 : 1;
            float z = 0f, x = 0f;
            for (int i = 0; i < rows; i++)
            {
                float width = Mathf.Lerp(15f, 13f, d);
                float nx = i == 0 ? R(-MaxGapX(width), MaxGapX(width)) : -Mathf.Sign(x) * R(0.2f, 0.7f) * MaxGapX(width);
                if (i > 0) z += RowGap(nx - x) + 4f;
                x = nx;
                Wall(z, Opening(x, width));
                // Columns sleep across the opening except for one narrow way through, wherever it falls.
                float s = ObstacleKit.Span(pal.riser);
                float hole = Mathf.Max(gapW - 0.6f, 4.2f);
                float holeAt = R(x - width * 0.5f + hole * 0.5f, x + width * 0.5f - hole * 0.5f);
                float rise = Mathf.Lerp(2.1f, 1.45f, d);
                for (float px = x - width * 0.5f + s; px <= x + width * 0.5f - s + 0.01f; px += s * 2f + 0.45f)
                {
                    if (Mathf.Abs(px - holeAt) < hole * 0.5f + s) continue;
                    Put(pal.riser, px, z + R(-0.3f, 0.3f), R(0f, 360f), CourseMotion.Rise, rise, 1.5f);
                }
            }
            return z + 4f;
        }

        float BuildTopple()
        {
            Piece t = pal.toppler;
            float fall = ObstacleKit.FallLength(t);
            int rows = d > 0.45f ? 2 : 1;
            float z = 0f, x = 0f;
            float side = Sign();
            for (int i = 0; i < rows; i++)
            {
                float width = fall + gapW + 1.6f;
                float nx = i == 0 ? R(-MaxGapX(width), MaxGapX(width)) : -Mathf.Sign(x) * R(0.25f, 0.8f) * MaxGapX(width);
                if (i > 0) z += RowGap(nx - x) + 4f;
                x = nx;
                Wall(z, Opening(x, width));
                // It stands at one edge of the opening and falls across toward the other.
                float edge = x + side * (width * 0.5f - ObstacleKit.Span(t) - 0.2f);
                float yaw = side > 0f ? 180f : 0f;   // falls along its +X: toward the middle
                Put(t, edge, z, yaw, CourseMotion.Topple, Mathf.Lerp(2.1f, 1.5f, d), 1.1f);
                side = -side;
            }
            return z + 4f;
        }

        float BuildRuneGates()
        {
            int rows = 2 + (d > 0.6f ? 1 : 0);
            float s = ObstacleKit.Span(pal.gate);
            float max = MaxGapX(s * 2f);
            float period = Mathf.Lerp(3.2f, 2.4f, d), on = Mathf.Lerp(0.42f, 0.55f, d);
            float z = 0f, x = Sign() * R(0.2f, 0.8f) * max, phase = R(0f, 1f);
            for (int i = 0; i < rows; i++)
            {
                if (i > 0)
                {
                    float nx = -Mathf.Sign(x) * R(0.2f, 0.85f) * max;
                    z += RowGap(nx - x) + 3f;
                    x = nx;
                    phase += R(0.25f, 0.6f);
                }
                wallPosts = false;
                Wall(z, Opening(x, s * 2f + 0.1f));
                wallPosts = true;
                Put(pal.gate, x, z, 0f, CourseMotion.Pulse, period, on, phase);
            }
            return z + 4f;
        }

        float BuildArch()
        {
            float x = R(-MaxGapX(9f), MaxGapX(9f));
            wallPosts = false;
            Wall(0f, Opening(x, ObstacleKit.Span(pal.arch) * 2f + 0.1f));
            wallPosts = true;
            Put(pal.arch, x, 0f, 0f);
            return 6f;
        }

        // ------------------------------------------------------------------ set pieces

        void UpdateSetPiece(VoyageDirector voyage, bool calm)
        {
            switch (setState)
            {
                case SetState.None:
                    if (calm || setStage == voyage.Stage || voyage.ZoneProgress < 0.44f || voyage.ZoneProgress > 0.52f) return;
                    setState = SetState.Waiting;
                    break;

                case SetState.Waiting:
                    if (voyage.ZoneProgress > 0.54f || calm) { setState = SetState.None; setStage = voyage.Stage; return; }
                    bool busy = (SeaEventDirector.Instance != null && SeaEventDirector.Instance.Busy)
                             || (ActivityDirector.Instance != null && ActivityDirector.Instance.Busy)
                             || (BossDirector.Instance != null && BossDirector.Instance.Busy)
                             || (EncounterDirector.Instance != null && EncounterDirector.Instance.Busy);
                    if (busy) return;
                    StartSetPiece(voyage);
                    break;

                case SetState.Running:
                    BoatController boat = BoatController.Instance;
                    float boatZ = boat != null ? boat.transform.position.z : 0f;
                    if (cursor >= setEnd + SpawnZ - boatZ + 4f) FinishSetPiece();
                    break;
            }
        }

        void StartSetPiece(VoyageDirector voyage)
        {
            setStage = voyage.Stage;
            current = SetPieceFor(voyage.ZoneIndex);
            int loop = Mathf.Max(0, voyage.Voyage - 1);
            d = Mathf.Clamp01(Mathf.Clamp01(voyage.Progress / 1.2f) * 0.85f + 0.08f + loop * 0.15f);
            light = false;
            gapW = Mathf.Lerp(7.2f, 4.9f, d);
            pal = current.palette;

            float budget = Mathf.Min(voyage.ZoneLength * 0.16f, 420f);
            float z = Mathf.Max(planUntil, cursor + 1f) + 26f;   // a beat after the banner
            float begin = z;
            // The rooms come in a new order every run; an Arch that opens or closes the set piece stays put.
            Form[] rooms = (Form[])current.rooms.Clone();
            int first = rooms[0] == Form.Arch ? 1 : 0, last = rooms[rooms.Length - 1] == Form.Arch ? rooms.Length - 2 : rooms.Length - 1;
            for (int i = last; i > first; i--)
            {
                int j = GameRandom.Spawn.Range(first, i + 1);
                Form swap = rooms[i]; rooms[i] = rooms[j]; rooms[j] = swap;
            }
            foreach (Form room in rooms)
            {
                if (z - begin > budget && room != Form.Arch) continue;
                BeginPlan(z, true);
                // Between rooms: time to steer from one room's way out to the next room's nearest way in.
                z += Build(room) + RowGap(MaxSolid * 0.5f + SideOpening) + R(0f, 4f);
                Commit();
            }
            setEnd = z;
            planUntil = z + Mathf.Lerp(40f, 26f, d);
            setHits = 0;
            setState = SetState.Running;
            DropPending();   // only the set piece from here (its own spots stay)

            string hex = ColorUtility.ToHtmlStringRGB(current.tint);
            if (HudView.Instance != null) HudView.Instance.Popup("<color=#" + hex + ">" + current.title.ToUpper() + "</color>");
            if (VoyageHud.Instance != null) VoyageHud.Instance.SetObjective(current.hint, current.tint, 7f);
            if (OnSetPieceStarted != null) OnSetPieceStarted(current.title);
        }

        void FinishSetPiece()
        {
            setState = SetState.None;
            if (current == null) return;
            if (OnSetPieceFinished != null) OnSetPieceFinished(setHits == 0);
            SeaEventDirector.Pay(SeaEventDirector.HitShare(setHits), 0.15f, 1500f, SeaEventDirector.EventXp,
                setHits == 0 ? "<color=#FFD27A>" + current.title.ToUpper() + " CLEARED</color>" : current.title + " passed");
            current = null;
        }

        // ------------------------------------------------------------------ zones

        // Bands are mostly islands and rocks; man-made things (posts, piers, barrels, masts) only mark a channel
        // now and then or drift alone, so the sea never turns into a fence.
        static Palette PaletteFor(int zone)
        {
            switch (Mathf.Clamp(zone, 0, 6))
            {
                case 0: return new Palette { islets = new[] { Piece.Islet }, round = new[] { Piece.Rock, Piece.Rock, Piece.Islet }, longs = new Piece[0], posts = new[] { Piece.Buoy },
                                             loose = new[] { Piece.Piling, Piece.PierWreck, Piece.Buoy }, slider = Piece.Buoy, hasSlider = true, isletShare = 0.45f };
                case 1: return new Palette { islets = new[] { Piece.ReefIslet }, round = new[] { Piece.CoralMound, Piece.CoralFan, Piece.CoralMound }, longs = new[] { Piece.CoralRidge }, posts = new Piece[0],
                                             loose = new[] { Piece.CoralFan, Piece.CoralMound }, longShare = 0.25f, isletShare = 0.35f };
                case 2: return new Palette { islets = new[] { Piece.Islet }, round = new[] { Piece.BrokenColumn, Piece.Barrels, Piece.BrokenColumn }, longs = new[] { Piece.Hull }, posts = new[] { Piece.Mast, Piece.Column },
                                             loose = new[] { Piece.Barrels, Piece.Mast, Piece.Hull }, slider = Piece.Barrels, toppler = Piece.Mast, hasSlider = true, hasToppler = true, longShare = 0.15f, isletShare = 0.4f, markerChance = 0.35f };
                case 3: return new Palette { islets = new[] { Piece.IceIslet }, round = new[] { Piece.Iceberg, Piece.Iceberg }, longs = new[] { Piece.Floe }, posts = new Piece[0],
                                             loose = new[] { Piece.Floe, Piece.Iceberg }, slider = Piece.Floe, hasSlider = true, longShare = 0.25f, isletShare = 0.35f };
                case 4: return new Palette { islets = new[] { Piece.BasaltIslet }, round = new[] { Piece.SeaStack, Piece.Barrels, Piece.SeaStack }, longs = new[] { Piece.Hull }, posts = new[] { Piece.Mast },
                                             loose = new[] { Piece.Barrels, Piece.Mast, Piece.Hull }, slider = Piece.Barrels, toppler = Piece.Mast, hasSlider = true, hasToppler = true, longShare = 0.12f, isletShare = 0.4f, markerChance = 0.3f };
                case 6: return new Palette { islets = new[] { Piece.DenIslet }, round = new[] { Piece.DenRock, Piece.Argonaut, Piece.ArmTip }, longs = new[] { Piece.WrappedHull }, posts = new[] { Piece.ArmTip },
                                             loose = new[] { Piece.Argonaut, Piece.WrappedHull, Piece.ArmTip }, slider = Piece.ArmTip, toppler = Piece.Arm, hasSlider = true, hasToppler = true, temple = true,
                                             riser = Piece.ArmTip, spinner = Piece.SweepArm, gate = Piece.GraspArms, arch = Piece.ArmArch, longShare = 0.15f, isletShare = 0.38f, markerChance = 0.3f };
                default: return new Palette { islets = new[] { Piece.CrystalIslet }, round = new[] { Piece.Crystal, Piece.BrokenColumn, Piece.SeaStack }, longs = new[] { Piece.Lintel }, posts = new[] { Piece.Column },
                                              loose = new[] { Piece.Crystal, Piece.Column, Piece.BrokenColumn }, slider = Piece.Floe, toppler = Piece.Column, hasSlider = true, hasToppler = true, temple = true, longShare = 0.15f, isletShare = 0.35f, markerChance = 0.4f };
            }
        }

        // Every obstacle matches its zone: the classic scattered filler (ObstacleSpawner) draws its "rocks"
        // from FillerSets and its "logs" from FillerLongs. Plain rocks and logs belong to Lantern Bay's
        // harbour only. Small and mid-size pieces: no islands, nothing that moves.
        static readonly Piece[][] FillerSets =
        {
            new[] { Piece.Rock, Piece.Rock, Piece.Buoy, Piece.Piling, Piece.Barrels },                    // Lantern Bay
            new[] { Piece.CoralMound, Piece.CoralFan, Piece.CoralMound, Piece.CoralFan },                 // Glow Reef
            new[] { Piece.BrokenColumn, Piece.Barrels, Piece.Mast, Piece.BrokenColumn, Piece.Column },    // Sunset Channel
            new[] { Piece.Iceberg, Piece.Iceberg, Piece.Iceberg },                                        // Orca Strait
            new[] { Piece.SeaStack, Piece.Barrels, Piece.Mast, Piece.SeaStack },                          // Storm Reach
            new[] { Piece.Crystal, Piece.BrokenColumn, Piece.Column, Piece.Crystal },                     // Aurora Deep
            new[] { Piece.DenRock, Piece.Argonaut, Piece.DenRock, Piece.ArmTip },                         // Kraken Hollow
        };
        static readonly Piece[] FillerLongs = { Piece.Log, Piece.CoralRidge, Piece.Hull, Piece.Floe, Piece.Hull, Piece.Lintel, Piece.WrappedHull };

        /// <summary>A themed piece for the classic filler of a zone.</summary>
        public static Piece FillerPiece(int zone) { return Pick(FillerSets[Mathf.Clamp(zone, 0, FillerSets.Length - 1)]); }
        /// <summary>The zone's long drifting piece, in place of the classic log.</summary>
        public static Piece FillerLong(int zone) { return FillerLongs[Mathf.Clamp(zone, 0, FillerLongs.Length - 1)]; }

        static Palette TemplePalette(bool deep)
        {
            return new Palette
            {
                islets = deep ? new[] { Piece.CrystalIslet, Piece.Islet } : new[] { Piece.Islet },
                round = deep ? new[] { Piece.BrokenColumn, Piece.Crystal, Piece.Crystal } : new[] { Piece.BrokenColumn, Piece.BrokenColumn, Piece.Column },
                longs = new[] { Piece.Lintel }, posts = new[] { Piece.Column }, loose = new[] { Piece.Column, Piece.BrokenColumn },
                toppler = Piece.Column, hasToppler = true, temple = true, longShare = 0.18f, isletShare = 0.35f, markerChance = 0.6f,
            };
        }

        static SetPiece SetPieceFor(int zone)
        {
            switch (Mathf.Clamp(zone, 0, 6))
            {
                case 0: return new SetPiece { title = "Old Harbour", hint = "Thread the old moorings", tint = new Color(1f, 0.78f, 0.45f), palette = PaletteFor(0),
                                              rooms = new[] { Form.Slalom, Form.Doors, Form.Lagoon, Form.ZigZag } };
                case 1: return new SetPiece { title = "Coral Maze", hint = "Find the way through the reef", tint = new Color(1f, 0.55f, 0.85f), palette = PaletteFor(1),
                                              rooms = new[] { Form.Fork, Form.Lagoon, Form.Slalom, Form.ZigZag } };
                case 2: return new SetPiece { title = "Sunken Temple", hint = "Watch the water: the ruins wake as you pass", tint = new Color(1f, 0.82f, 0.5f), palette = TemplePalette(false),
                                              rooms = new[] { Form.Arch, Form.Rising, Form.Topple, Form.Turnstile, Form.RuneGates, Form.Arch } };
                case 3: return new SetPiece { title = "Ice Field", hint = "The floes are moving", tint = new Color(0.7f, 0.9f, 1f), palette = PaletteFor(3),
                                              rooms = new[] { Form.Crossing, Form.ZigZag, Form.Doors, Form.Fork } };
                case 4: return new SetPiece { title = "Ship Graveyard", hint = "Masts are coming down", tint = new Color(1f, 0.6f, 0.45f), palette = PaletteFor(4),
                                              rooms = new[] { Form.Topple, Form.Crossing, Form.Fork, Form.Topple, Form.ZigZag } };
                case 6: return new SetPiece { title = "Forest of Arms", hint = "The arms are waking. Watch the suckers' light", tint = new Color(1f, 0.42f, 0.85f), palette = PaletteFor(6),
                                              rooms = new[] { Form.Arch, Form.Rising, Form.Topple, Form.Turnstile, Form.RuneGates, Form.Doors, Form.Arch } };
                default: return new SetPiece { title = "Temple of the Deep", hint = "The old stones remember the tide", tint = new Color(0.8f, 0.6f, 1f), palette = TemplePalette(true),
                                               rooms = new[] { Form.Arch, Form.RuneGates, Form.Rising, Form.Turnstile, Form.Topple, Form.Lagoon, Form.Arch } };
            }
        }

        // ------------------------------------------------------------------ fairness and orbs

        // A loose piece must not overlap anything and must leave a wide way past (as the old filler did).
        bool IsFair(Vector3 position, GameObject prefab)
        {
            Obstacle o = prefab.GetComponent<Obstacle>();
            float radius = o != null ? o.radius : 1.2f;
            var blocked = new List<Vector2> { new Vector2(position.x - radius, position.x + radius) };
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle other = thing as Obstacle;
                if (other == null) continue;
                Vector3 off = other.transform.position - position;
                if (Mathf.Abs(off.z) < other.radius + radius + 2f && Mathf.Abs(off.x) < other.radius + radius + 0.5f) return false;
                if (Mathf.Abs(off.z) < 8f) blocked.Add(new Vector2(other.transform.position.x - other.radius, other.transform.position.x + other.radius));
            }
            if (Blocked(position, radius + 1.5f)) return false;
            if (InOpening(position, radius + 0.6f)) return false;
            blocked.Sort((a, b) => a.x.CompareTo(b.x));
            float edge = -W - 1f, largest = 0f;
            foreach (Vector2 piece in blocked) { largest = Mathf.Max(largest, piece.x - edge); edge = Mathf.Max(edge, piece.y); }
            largest = Mathf.Max(largest, W + 1f - edge);
            return largest >= 4f;
        }

        float Cz(float worldZ) { return cursor - SpawnZ + worldZ; }

        /// <summary>True if a course piece is (or will be) within 'clearance' of p.</summary>
        public bool Blocked(Vector3 p, float clearance)
        {
            float cz = Cz(p.z);
            foreach (Block b in blocks)
                if (Mathf.Abs(b.cz - cz) < b.halfZ + clearance && p.x > b.x0 - clearance && p.x < b.x1 + clearance) return true;
            return false;
        }

        /// <summary>Moves an orb's x out of a wall into the nearest opening (unchanged if it's clear).</summary>
        public float GuideOrbX(Vector3 p)
        {
            const float clear = 1.2f;
            float cz = Cz(p.z);
            var near = new List<Vector2>();
            foreach (Block b in blocks)
                if (Mathf.Abs(b.cz - cz) < b.halfZ + 1.8f) near.Add(new Vector2(b.x0 - clear, b.x1 + clear));
            if (near.Count == 0) return p.x;
            bool inside = false;
            foreach (Vector2 n in near) if (p.x > n.x && p.x < n.y) { inside = true; break; }
            if (!inside) return p.x;
            float half = PlayArea.OrbHalfWidth;
            float best = p.x, bestDist = float.MaxValue;
            foreach (Vector2 n in near)
                for (int e = 0; e < 2; e++)
                {
                    float x = e == 0 ? n.x - 0.05f : n.y + 0.05f;
                    if (Mathf.Abs(x) > half) continue;
                    bool free = true;
                    foreach (Vector2 m in near) if (x > m.x && x < m.y) { free = false; break; }
                    if (!free) continue;
                    float dist = Mathf.Abs(x - p.x);
                    if (dist < bestDist) { bestDist = dist; best = x; }
                }
            return best;
        }
    }
}
