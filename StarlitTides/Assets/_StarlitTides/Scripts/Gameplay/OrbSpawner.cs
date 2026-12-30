// OrbSpawner: places orbs in groups the player can follow.
//
// Orbs come in patterns instead of random dots, so you can "draw" a path
// through them:
//   0 Line    - a straight row
//   1 Arc     - a curve across the lane
//   2 Zigzag  - a weaving trail
//   3 Cluster - a tight bunch
// An orb is skipped if it would land on top of an obstacle.
//
// The voyage sets the orb value, group size and spacing per zone: early on you
// can miss half of them, later you need nearly all of them. There is also a cap
// on how many orbs can be out at once.
//
// Chains: with the voyage, orbs come one at a time in chains of 5-8,
// a fixed gap apart (1.1 s of sailing at the zone's normal speed), each placed
// sideways from the last at a fraction of the distance the boat can really
// steer in that gap. So every orb is reachable, but catching every one (the
// combo, which breaks after 2 s without an orb) takes committed steering while
// dodging. A short calm break follows each chain.
//
// Spacing is measured in metres of sea, not seconds: sailing slowly doesn't
// bring more orbs, it brings the same orbs further apart in time (and the
// light keeps draining by the second). Sailing fast brings them closer
// together in time, which makes the steering harder.
//
// Pacing (tension and release instead of a flat stream):
//   - Each zone sets the chain length, the gap and the break (VoyageDirector):
//     later zones bring more orbs, worth less each, further apart sideways.
//   - The calm rest that opens a zone gets an easy "welcome" chain.
//   - While a creature encounter is on, chains are shorter and breaks longer
//     (the creature is the challenge); when it ends, a long, easy reward chain
//     follows, so surviving the hunt pays out right away.
//   - Catching every orb of a chain (4+) gives a Perfect Chain bonus of one
//     more orb's light.
//   - A gentle safety net: with the light under 25% chains come a little
//     closer together sideways; over 85% a little further apart.
//   - One orb budget: orbs that sea events, bosses and creatures hand out
//     (NoteBonusOrbs) are taken off the next chains, so a busy event doesn't
//     flood the sea on top of the normal chains. Below 30% light the debt is
//     forgiven. Event orbs also stop at a cap (EventOrbCap) on screen. Sea
//     events owe back only a third of theirs and may fill the sea further
//     (SeaEventDebt, SeaEventOrbCap), so an event really does pay.
//   - Dare orbs: about one chain in three ends with an orb only 1.4 m from a
//     rock or log (normally 2.4 m), worth 1.5x light, with rose-gold rings.
//     Never in the welcome chain or a reward chain.
//   - Starburst: a trail of golden orbs falls just ahead of the boat, placed
//     so every one arrives while the double points last (SpawnStarTrail).

using UnityEngine;

namespace StarlitTides
{
    public class OrbSpawner : MonoBehaviour
    {
        public static OrbSpawner Instance { get; private set; }

        public GameObject orbPrefab;
        public float spawnZ = 110f;
        public float orbSpacing = 3.2f;
        [Tooltip("Skip orbs closer than this to an obstacle.")]
        public float obstacleClearance = 2.4f;
        public int prewarmCount = 60;
        [Tooltip("Orb groups scale with the lane width to this power (1 = same density as obstacles).")]
        [Range(0f, 1f)] public float densityPower = 0.75f;

        [Tooltip("Never more orbs than this in the sea at once.")]
        public int maxActiveOrbs = 14;

        [Header("Chains (voyage)")]
        public Vector2Int chainLength = new Vector2Int(5, 8);
        public Vector2 chainBreak = new Vector2(2.6f, 3.6f);
        [Tooltip("Next orb's sideways offset as a fraction of the boat's real reach in the gap.")]
        public Vector2 reachFraction = new Vector2(0.45f, 0.85f);

        [Header("Pacing")]
        [Tooltip("Extra orbs in the reward chain that follows a creature encounter.")]
        public int rewardChainBonus = 3;
        [Tooltip("Perfect Chain bonus, in orbs' worth of light.")]
        public float perfectChainBonus = 1f;
        [Tooltip("XP for catching every orb of a chain.")]
        public float perfectChainXp = 1f;

        [Header("Dare orbs")]
        [Range(0f, 1f)] public float dareChance = 0.34f;
        [Tooltip("Gap between a dare orb and the rock it sits beside.")]
        public float dareClearance = 1.4f;
        public float dareLightMul = 1.5f;

        /// <summary>Events stop handing out orbs while this many are already in the sea.</summary>
        public const int EventOrbCap = 11;
        /// <summary>...except sea events, whose orbs are the point of them.</summary>
        public const int SeaEventOrbCap = 20;
        /// <summary>Share of a sea event's orbs that counts as handed out (the rest is extra).</summary>
        public const float SeaEventDebt = 0.35f;
        [Tooltip("Share of each event/creature orb taken off the next chains.")]
        [Range(0f, 1f)] public float bonusDebtShare = 0.8f;
        [Tooltip("Golden orbs in the Starburst trail.")]
        public int starTrailCount = 10;

        float bonusDebt;        // orbs' worth already handed out by events, owed back by the chains

        float metresLeft;   // sea still to pass before the next orb (or group)
        int chainLeft;
        float lastX;
        float lastDir = 1f;
        float chainEase = 1f;   // this chain's sideways spacing multiplier
        bool rewardNext;        // an encounter just ended: the next chain is a reward
        bool dareChain;         // this chain ends in a dare orb (if a rock is in reach)

        // The last few chains (they overlap: a new one starts before the old one reaches the boat).
        struct ChainInfo { public int id, spawned, collected; public bool done; public float value; }
        readonly ChainInfo[] chains = new ChainInfo[4];
        int chainId;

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
            Orb.OnCollected += HandleCollected;
            EncounterDirector.OnEncounterEnded += HandleEncounterEnded;
            GameManager.OnRunStarted += HandleRunStarted;
            GameManager.OnRevived += HandleRunStarted;
        }

        void OnDisable()
        {
            Orb.OnCollected -= HandleCollected;
            EncounterDirector.OnEncounterEnded -= HandleEncounterEnded;
            GameManager.OnRunStarted -= HandleRunStarted;
            GameManager.OnRevived -= HandleRunStarted;
        }

        void HandleRunStarted()
        {
            chainLeft = 0;
            rewardNext = false;
            bonusDebt = 0f;
            metresLeft = 4f;
            for (int i = 0; i < chains.Length; i++) chains[i] = new ChainInfo();
        }

        void HandleEncounterEnded(EncounterKind kind)
        {
            if (kind != EncounterKind.BowRiders) rewardNext = true;
        }

        void HandleCollected(Orb orb)
        {
            if (orb == null || orb.chainId <= 0) return;
            int slot = orb.chainId % chains.Length;
            if (chains[slot].id != orb.chainId) return;
            chains[slot].collected++;
            ChainInfo c = chains[slot];
            if (!c.done || c.collected < c.spawned || c.spawned < 4) return;

            // Every orb of the chain: a bonus of light, a flash on the water.
            GameManager game = GameManager.Instance;
            if (game != null && game.lightMeter != null) game.lightMeter.Add(c.value * perfectChainBonus);
            if (LevelSystem.Instance != null) LevelSystem.Instance.AddXp(perfectChainXp * RunModifiers.XpMul);
            Vector3 p = orb.transform.position;
            if (OceanController.Instance != null) OceanController.Instance.AddRipple(p, 4.5f, 2.6f, 1.2f);
            if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.orbBurst, p);
            if (HudView.Instance != null) HudView.Instance.PopupIfQuiet("Perfect chain!", 3f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayPerfectChain();
            chains[slot].collected = -999;   // only once
        }

        /// <summary>Events, bosses and creatures call this when they hand out orbs (in orbs' worth):
        /// the chains bring that many fewer, so the total stays even.</summary>
        public void NoteBonusOrbs(float orbsWorth)
        {
            bonusDebt = Mathf.Min(8f, bonusDebt + Mathf.Max(0f, orbsWorth) * bonusDebtShare);
        }

        /// <summary>Starburst: golden orbs just ahead of the boat in a gentle weave, spaced in time so
        /// every one reaches the boat before the double points run out.</summary>
        public void SpawnStarTrail(float seconds)
        {
            BoatController boat = BoatController.Instance;
            if (orbPrefab == null || boat == null) return;
            float tide = Mathf.Max(4f, OceanController.Instance != null ? OceanController.Instance.tideSpeed : Reference());
            Vector3 b = boat.transform.position;
            float half = PlayArea.OrbHalfWidth;
            float steer = boat.lateralSpeed * boat.Handling;
            float value = (DifficultyManager.Instance != null ? DifficultyManager.Instance.OrbValue : 0.1f) * 0.5f;
            int count = Mathf.Max(4, starTrailCount);
            float first = 1.1f, last = Mathf.Max(first + 1.5f, seconds - 0.6f);
            float x = b.x, dir = b.x > 0f ? -1f : 1f;
            for (int i = 0; i < count; i++)
            {
                float t = Mathf.Lerp(first, last, i / (float)(count - 1));
                if (i > 0)
                {
                    // Half of what the boat can steer between two orbs: an easy, flowing weave.
                    float gap = (last - first) / (count - 1);
                    x += dir * steer * gap * GameRandom.Spawn.Range(0.25f, 0.45f);
                    if (Mathf.Abs(x) > half * 0.85f) { dir = -dir; x = Mathf.Clamp(x, -half * 0.85f, half * 0.85f); }
                    if (GameRandom.Spawn.Value < 0.2f) dir = -dir;
                }
                Vector3 p = new Vector3(x, 0f, b.z + tide * t);
                GameObject spawned = PoolManager.Spawn(orbPrefab, p, Quaternion.identity);
                Orb orb = spawned != null ? spawned.GetComponent<Orb>() : null;
                if (orb == null) continue;
                orb.lightValue = value;
                orb.SetGolden(true);
                AbilityFx.Flare(p + Vector3.up * 0.9f, 1.8f, new Color(2.4f, 1.7f, 0.6f), 0.45f);   // each one lands as a spark of starlight
            }
        }

        /// <summary>Makes the next chain a long, easy reward chain (a breather in the pacing).</summary>
        public void RequestRewardChain() { rewardNext = true; }

        /// <summary>Orbs a stunned creature leaves behind: scattered a little ahead of it so the
        /// boat can sail through them, each worth half a normal orb's light.</summary>
        public void SpawnDrop(Vector3 at, int count)
        {
            if (orbPrefab == null) return;
            float value = DifficultyManager.Instance != null ? DifficultyManager.Instance.OrbValue * 0.5f : 0.06f;
            count = Mathf.Min(count, Mathf.Max(0, EventOrbCap + 2 - ActiveOrbs()));
            NoteBonusOrbs(count * 0.5f);
            for (int i = 0; i < count; i++)
            {
                Vector3 p = at + new Vector3(UnityEngine.Random.Range(-2.2f, 2.2f), 0f, 3f + i * 2.4f + UnityEngine.Random.Range(0f, 1.2f));
                p.x = Mathf.Clamp(p.x, -PlayArea.OrbHalfWidth, PlayArea.OrbHalfWidth);
                p.y = 0f;
                GameObject spawned = PoolManager.Spawn(orbPrefab, p, Quaternion.identity);
                Orb orb = spawned != null ? spawned.GetComponent<Orb>() : null;
                if (orb == null) continue;
                orb.lightValue = value;
                orb.xpValue = 0.5f;
            }
        }

        /// <summary>From the Ashes: orbs strewn ahead of the boat so that they reach it one after another, from
        /// 'first' to 'last' seconds from now. They pay for a rebirth, so they come whatever else is afloat.</summary>
        public void SpawnEmbers(int count, float first, float last)
        {
            BoatController boat = BoatController.Instance;
            if (orbPrefab == null || boat == null) return;
            float value = DifficultyManager.Instance != null ? DifficultyManager.Instance.OrbValue * 0.5f : 0.06f;
            float tide = OceanController.Instance != null ? OceanController.Instance.tideSpeed : 8f;
            NoteBonusOrbs(count * 0.5f);
            Vector3 b = boat.transform.position;
            float x = b.x;
            for (int i = 0; i < count; i++)
            {
                x = Mathf.Clamp(x + UnityEngine.Random.Range(-5f, 5f), -PlayArea.OrbHalfWidth, PlayArea.OrbHalfWidth);
                Vector3 p = new Vector3(x, 0f, b.z + tide * Mathf.Lerp(first, last, count > 1 ? i / (count - 1f) : 0f));
                GameObject spawned = PoolManager.Spawn(orbPrefab, p, Quaternion.identity);
                Orb orb = spawned != null ? spawned.GetComponent<Orb>() : null;
                if (orb == null) continue;
                orb.lightValue = value;
                orb.xpValue = 0.5f;
                AbilityFx.Flare(p + Vector3.up * 0.9f, 2f, new Color(3f, 0.5f, 0.22f), 0.45f);
            }
        }

        void Start()
        {
            PoolManager.Prewarm(orbPrefab, prewarmCount);
            metresLeft = 4f;
        }

        void Update()
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) return;
            DifficultyManager difficulty = DifficultyManager.Instance;
            if (difficulty != null && difficulty.OrbGap > 0f) { UpdateChain(difficulty); return; }

            metresLeft -= DifficultyManager.MetresThisFrame;
            if (metresLeft > 0f) return;

            float interval = 2.2f;
            if (DifficultyManager.Instance != null) interval = DifficultyManager.Instance.OrbGroupInterval;
            // A wider lane gets more orb groups, but a little less than obstacles:
            // groups are long trails, so they already cover more of the sea.
            // (The voyage's numbers are tuned for the wide lane already.)
            float density = DifficultyManager.UsesVoyage ? 1f : Mathf.Pow(PlayArea.DensityScale, densityPower);
            metresLeft = interval / density * GameRandom.Spawn.Range(0.85f, 1.15f) * Reference();
            if (ActiveOrbs() >= maxActiveOrbs) return;

            SpawnGroup();
        }

        void SpawnGroup()
        {
            int pattern = GameRandom.Spawn.Range(0, 4);
            Vector2Int range = DifficultyManager.Instance != null ? DifficultyManager.Instance.OrbsPerGroup : new Vector2Int(4, 7);
            int count = GameRandom.Spawn.Range(range.x, range.y + 1);
            float value = DifficultyManager.Instance != null ? DifficultyManager.Instance.OrbValue : -1f;
            float halfWidth = PlayArea.OrbHalfWidth;
            float startX = GameRandom.Spawn.Range(-halfWidth, halfWidth);

            for (int i = 0; i < count; i++)
            {
                float t = 0f;   // 0 for the first orb, 1 for the last
                if (count > 1) t = i / (float)(count - 1);

                float x = startX;
                float z = spawnZ + i * orbSpacing;

                if (pattern == 1)
                {
                    // Arc: smoothly move from startX across toward the other side.
                    float smooth = t * t * (3f - 2f * t);
                    x = Mathf.Lerp(startX, -startX * 0.8f, smooth);
                }
                else if (pattern == 2)
                {
                    // Zigzag: alternate left and right.
                    x = startX + (i % 2 == 0 ? -1.6f : 1.6f);
                }
                else if (pattern == 3)
                {
                    // Cluster: random spots close together.
                    x = startX + GameRandom.Spawn.Range(-1.4f, 1.4f);
                    z = spawnZ + GameRandom.Spawn.Range(0f, 4f);
                }

                x = Mathf.Clamp(x, -halfWidth, halfWidth);
                Vector3 position = new Vector3(x, 0f, z);
                if (IsNearObstacle(position)) continue;

                GameObject spawned = PoolManager.Spawn(orbPrefab, position, Quaternion.identity);
                Orb orb = spawned != null ? spawned.GetComponent<Orb>() : null;
                if (orb != null && value > 0f) orb.lightValue = value;
            }
        }

        static float Reference()
        {
            return DifficultyManager.Instance != null ? DifficultyManager.Instance.ReferenceTide : 8f;
        }

        void UpdateChain(DifficultyManager difficulty)
        {
            metresLeft -= DifficultyManager.MetresThisFrame;
            if (metresLeft > 0f) return;
            float gap = difficulty.OrbGap;   // seconds apart at the zone's normal speed
            Vector2Int lengths = difficulty.OrbChain ?? chainLength;
            Vector2 breaks = difficulty.OrbBreak ?? chainBreak;
            EncounterDirector encounters = EncounterDirector.Instance;
            bool hunted = encounters != null && encounters.Busy && encounters.CurrentEncounter != EncounterKind.BowRiders;

            if (chainLeft <= 0)
            {
                // A new chain starts somewhere new, after a calm break.
                int length = GameRandom.Spawn.Range(lengths.x, lengths.y + 1);
                chainEase = SafetyNet();
                VoyageDirector voyage = VoyageDirector.Instance;
                dareChain = !rewardNext && (voyage == null || !voyage.InRest) && GameRandom.Spawn.Value < dareChance;
                if (rewardNext)
                {
                    // Survived a hunt: a long, easy chain.
                    rewardNext = false;
                    length += rewardChainBonus;
                    chainEase *= 0.65f;
                }
                else if (voyage != null && voyage.InRest)
                {
                    chainEase *= 0.6f;   // the welcome chain of a new zone
                }
                else if (hunted)
                {
                    length = Mathf.Max(3, length - 1);   // the creature is the challenge
                }

                // Pay back orbs that events already handed out (forgiven when the light runs low).
                if (LightShare() < 0.3f) bonusDebt = 0f;
                int owed = Mathf.Min(Mathf.FloorToInt(bonusDebt), length);
                if (owed > 0)
                {
                    bonusDebt -= owed;
                    length -= owed;
                    if (length < 2)
                    {
                        // Nothing worth a chain left: skip it, just a calm break.
                        bonusDebt = Mathf.Max(0f, bonusDebt - length);
                        metresLeft = GameRandom.Spawn.Range(breaks.x, breaks.y) * Reference();
                        return;
                    }
                }

                chainLeft = length;
                chainId++;
                chains[chainId % chains.Length] = new ChainInfo { id = chainId, value = difficulty.OrbValue };
                lastX = GameRandom.Spawn.Range(-PlayArea.OrbHalfWidth * 0.6f, PlayArea.OrbHalfWidth * 0.6f);
                lastDir = GameRandom.Spawn.Value < 0.5f ? -1f : 1f;
                SpawnChainOrb(lastX, difficulty.OrbValue);
                chainLeft--;
                metresLeft = gap * GameRandom.Spawn.Range(0.95f, 1.05f) * Reference();
                return;
            }

            // How far the boat can really move sideways in the gap at the zone's normal speed:
            // its steering speed (a little faster on fast tides, less in a rough sea; BoatController),
            // minus ~0.3 s to turn around. Sailing faster than normal leaves less time, so catching
            // chains at full throttle is harder: part of the speed trade-off.
            BoatController boat = BoatController.Instance;
            float tide = Reference();
            float steer = (boat != null ? boat.lateralSpeed * boat.Handling : 12.5f) * (1f + Mathf.Clamp01((tide - 8f) / 14f) * 0.3f);
            float reach = steer * Mathf.Max(0.2f, gap - 0.3f);
            // Mostly zig-zag (it forces a full reversal each time), sometimes a long run one way.
            if (GameRandom.Spawn.Value < 0.7f) lastDir = -lastDir;
            // (Per zone: orbs close together early, far apart late.)
            Vector2 frac = (DifficultyManager.UsesVoyage ? difficulty.OrbReach : reachFraction) * chainEase;
            float x = lastX + lastDir * reach * GameRandom.Spawn.Range(frac.x, frac.y);
            float half = PlayArea.OrbHalfWidth;
            if (Mathf.Abs(x) > half)
            {
                lastDir = -lastDir;
                x = lastX + lastDir * reach * GameRandom.Spawn.Range(frac.x, frac.y);
            }
            lastX = Mathf.Clamp(x, -half, half);
            if (!(chainLeft == 1 && dareChain && SpawnDareOrb(reach, difficulty.OrbValue)))
                SpawnChainOrb(lastX, difficulty.OrbValue);
            chainLeft--;
            if (chainLeft > 0)
            {
                metresLeft = gap * GameRandom.Spawn.Range(0.95f, 1.05f) * Reference();
            }
            else
            {
                chains[chainId % chains.Length].done = true;
                float rest = GameRandom.Spawn.Range(breaks.x, breaks.y) * (hunted ? 1.3f : 1f);
                metresLeft = rest * Reference();
            }
        }

        static float LightShare()
        {
            GameManager game = GameManager.Instance;
            if (game == null || game.lightMeter == null) return 1f;
            return game.lightMeter.Value / Mathf.Max(0.01f, game.lightMeter.MaxValue);
        }

        // Light under 25%: orbs a little closer together sideways. Over 85%: a little further apart.
        static float SafetyNet()
        {
            GameManager game = GameManager.Instance;
            if (game == null || game.lightMeter == null) return 1f;
            float light = game.lightMeter.Value / Mathf.Max(0.01f, game.lightMeter.MaxValue);
            if (light < 0.25f) return 0.8f;
            if (light > 0.85f) return 1.08f;
            return 1f;
        }

        void SpawnChainOrb(float x, float value)
        {
            if (ActiveOrbs() >= maxActiveOrbs) return;
            Vector3 position = new Vector3(x, 0f, spawnZ);
            // Through an obstacle course the chain follows the openings.
            if (ObstacleCourse.Active)
            {
                position.x = ObstacleCourse.Instance.GuideOrbX(position);
                lastX = position.x;
            }
            // Never skip a chain orb (that would break the chain): nudge it off an obstacle instead.
            for (int nudge = 0; nudge < 4 && IsNearObstacle(position); nudge++)
                position.z += obstacleClearance + 1.5f;
            GameObject spawned = PoolManager.Spawn(orbPrefab, position, Quaternion.identity);
            Orb orb = spawned != null ? spawned.GetComponent<Orb>() : null;
            if (orb == null) return;
            if (value > 0f) orb.lightValue = value;
            orb.chainId = chainId;
            chains[chainId % chains.Length].spawned++;
        }

        // The chain's last orb, set just beside a rock or log in reach of the previous orb.
        bool SpawnDareOrb(float reach, float value)
        {
            if (ActiveOrbs() >= maxActiveOrbs) return false;
            Obstacle best = null;
            float bestScore = float.MaxValue;
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || o.IsCreature || !o.gameObject.activeInHierarchy) continue;   // rocks and logs only, never creatures
                Vector3 p = o.transform.position;
                float dz = p.z - spawnZ;
                if (dz < -10f || dz > 6f) continue;
                float dx = Mathf.Abs(p.x - lastX);
                if (dx > reach * 1.1f + o.radius) continue;
                float score = dx + Mathf.Abs(dz) * 0.5f;
                if (score < bestScore) { bestScore = score; best = o; }
            }
            if (best == null) return false;
            Vector3 rock = best.transform.position;
            float side = lastX <= rock.x ? -1f : 1f;
            float half = PlayArea.OrbHalfWidth;
            float x = rock.x + side * (best.radius + dareClearance);
            if (Mathf.Abs(x) > half) x = rock.x - side * (best.radius + dareClearance);
            if (Mathf.Abs(x) > half) return false;
            Vector3 position = new Vector3(x, 0f, rock.z);
            if (ObstacleCourse.Active && ObstacleCourse.Instance.Blocked(position, 0.9f)) return false;   // beside a rock, not inside the next one
            GameObject spawned = PoolManager.Spawn(orbPrefab, position, Quaternion.identity);
            Orb orb = spawned != null ? spawned.GetComponent<Orb>() : null;
            if (orb == null) return false;
            orb.lightValue = value * dareLightMul;
            orb.SetDare(true);
            orb.chainId = chainId;
            chains[chainId % chains.Length].spawned++;
            lastX = x;
            return true;
        }

        public static int ActiveOrbs()
        {
            int n = 0;
            foreach (DriftingObject thing in DriftingObject.Active)
                if (thing is Orb) n++;
            return n;
        }

        bool IsNearObstacle(Vector3 position)
        {
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle obstacle = thing as Obstacle;
                if (obstacle == null) continue;

                Vector3 offset = obstacle.transform.position - position;
                offset.y = 0f;
                if (offset.magnitude < obstacle.radius + obstacleClearance) return true;
            }
            return false;
        }
    }
}
