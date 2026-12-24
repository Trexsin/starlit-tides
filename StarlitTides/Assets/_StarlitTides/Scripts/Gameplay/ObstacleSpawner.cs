// ObstacleSpawner: sends rocks, logs, jellyfish and sea creatures down the lane.
//
// Obstacles come faster as the difficulty goes up, and jellyfish and logs get
// more common. Two rules keep it fair:
//   - obstacles never overlap each other
//   - there's always a gap wide enough for the boat to get through
// Nothing spawns during the calm grace period at the start of a run, or the
// short rest that opens each zone of the voyage.
//
// With the voyage, rocks and logs are filler spaced in metres of sea (the
// zone's interval in seconds at its normal speed), so their density along the
// voyage doesn't change with the throttle. Sea creatures never come from here:
// the EncounterDirector plans them, one encounter at a time.
// With the voyage, ObstacleCourse now and then lays out a designed formation
// (about a third of the sea); this spawner waits while one passes.
//
// Themed: in the voyage every rock and log is the zone's own piece (rocks, buoys,
// pilings, barrels and logs in Lantern Bay; coral in Glow Reef; ruins, masts and
// wrecks in Sunset Channel; icebergs and floes in Orca Strait; sea stacks and
// wrecks in Storm Reach; crystals and temple stones in Aurora Deep; see
// ObstacleCourse.FillerPiece / FillerLong). And the filler comes in small planned
// groups, not only one piece at a time: a lone piece, a staggered pair, a patch of
// three, or a slanting ridge. Each run rolls its own mix of groups, so no two runs
// scatter the same way.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class ObstacleSpawner : MonoBehaviour
    {
        public GameObject[] rockPrefabs;
        public GameObject[] logPrefabs;
        public GameObject[] jellyfishPrefabs;
        [Tooltip("Manta rays, sea turtles, dolphins (they swim across the lane).")]
        public GameObject[] creaturePrefabs = new GameObject[0];

        public float spawnZ = 112f;
        [Tooltip("The smallest free gap (metres) that must always stay open.")]
        public float minimumGap = 3.2f;
        public int prewarmEach = 10;

        float metresLeft;   // sea still to pass before the next rock or log

        enum Group { Single, Pair, Patch, Ridge }
        // This run's leanings (rolled at the start of each run from the run's seed).
        readonly float[] groupWeights = { 1f, 0.6f, 0.4f, 0.4f };

        void OnEnable() { GameManager.OnRunStarted += RollRunStyle; }
        void OnDisable() { GameManager.OnRunStarted -= RollRunStyle; }

        void RollRunStyle()
        {
            groupWeights[0] = GameRandom.Spawn.Range(1f, 2f);
            groupWeights[1] = GameRandom.Spawn.Range(0.3f, 1.2f);
            groupWeights[2] = GameRandom.Spawn.Range(0.2f, 0.9f);
            groupWeights[3] = GameRandom.Spawn.Range(0.2f, 0.9f);
        }

        void Start()
        {
            foreach (GameObject prefab in rockPrefabs) PoolManager.Prewarm(prefab, prewarmEach);
            foreach (GameObject prefab in logPrefabs) PoolManager.Prewarm(prefab, prewarmEach / 2);
            foreach (GameObject prefab in jellyfishPrefabs) PoolManager.Prewarm(prefab, prewarmEach / 2);
            if (creaturePrefabs != null)
                foreach (GameObject prefab in creaturePrefabs) PoolManager.Prewarm(prefab, 2);
            metresLeft = 8f;
        }

        void Update()
        {
            if (ObstacleCourse.Active && ObstacleCourse.Instance.HoldsFiller) return;   // a formation owns the sea right now
            GameManager game = GameManager.Instance;
            DifficultyManager difficulty = DifficultyManager.Instance;
            if (game != null && (!game.IsPlaying || game.InGracePeriod)) return;
            if (difficulty != null && difficulty.Calm) return;

            metresLeft -= DifficultyManager.MetresThisFrame;
            if (metresLeft > 0f) return;

            float interval = 1.4f;
            if (difficulty != null) interval = difficulty.ObstacleInterval;
            // A wider lane needs more obstacles to stay just as busy (see PlayArea).
            // (The voyage's intervals are already tuned for the wide lane.)
            float density = DifficultyManager.UsesVoyage ? 1f : PlayArea.DensityScale;
            float reference = difficulty != null ? difficulty.ReferenceTide : 8f;
            float step = interval / density * GameRandom.Spawn.Range(0.7f, 1.3f) * reference;
            metresLeft = step;

            GameObject prefab = ChoosePrefab(difficulty);
            if (prefab == null) return;
            Obstacle prefabObstacle = prefab.GetComponent<Obstacle>();
            bool creature = prefabObstacle is SeaCreature;
            bool jelly = System.Array.IndexOf(jellyfishPrefabs, prefab) >= 0;

            // Rocks (and their themed stand-ins) can come as a small group; the next spawn waits as long as
            // the group's pieces would have taken one by one, so the density stays the same.
            Group group = creature || jelly || !DifficultyManager.UsesVoyage ? Group.Single : RollGroup();
            float halfWidth = PlayArea.ObstacleHalfWidth;
            if (group == Group.Single)
            {
                // Sea creatures start near one side of the lane and swim across it.
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    float x = GameRandom.Spawn.Range(-halfWidth, halfWidth);
                    if (creature) x = (GameRandom.Spawn.Value < 0.5f ? -1f : 1f) * GameRandom.Spawn.Range(halfWidth * 0.45f, halfWidth);
                    if (TryPlace(prefab, x, spawnZ + GameRandom.Spawn.Range(0f, 6f))) return;
                }
                return;
            }

            int count = group == Group.Pair ? 2 : 3;
            metresLeft = step * count;
            float side = GameRandom.Spawn.Value < 0.5f ? -1f : 1f;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                float cx = GameRandom.Spawn.Range(-halfWidth * 0.75f, halfWidth * 0.75f);
                float cz = spawnZ + GameRandom.Spawn.Range(0f, 3f);
                if (!TryPlace(prefab, cx, cz)) continue;
                for (int i = 1; i < count; i++)
                {
                    float x, z;
                    switch (group)
                    {
                        case Group.Pair:    // a staggered pair: one a little ahead, off to one side
                            x = cx + side * GameRandom.Spawn.Range(3.6f, 6f);
                            z = cz + GameRandom.Spawn.Range(3f, 7f);
                            break;
                        case Group.Patch:   // a little reef patch around one spot
                            float angle = GameRandom.Spawn.Range(0f, 6.283f);
                            x = cx + Mathf.Cos(angle) * GameRandom.Spawn.Range(2.6f, 3.6f);
                            z = cz + 2f + Mathf.Abs(Mathf.Sin(angle)) * GameRandom.Spawn.Range(2f, 4f);
                            break;
                        default:            // a slanting ridge: each piece a step further across and ahead
                            x = cx + side * i * GameRandom.Spawn.Range(2.3f, 3f);
                            z = cz + i * GameRandom.Spawn.Range(4f, 5.5f);
                            break;
                    }
                    if (Mathf.Abs(x) > halfWidth) continue;
                    TryPlace(group == Group.Pair || GameRandom.Spawn.Value < 0.5f ? ChoosePrefab(difficulty, true) : prefab, x, z);
                }
                return;
            }
        }

        Group RollGroup()
        {
            float total = 0f;
            foreach (float w in groupWeights) total += w;
            float roll = GameRandom.Spawn.Value * total;
            for (int i = 0; i < groupWeights.Length; i++)
            {
                roll -= groupWeights[i];
                if (roll <= 0f) return (Group)i;
            }
            return Group.Single;
        }

        // Spawns the prefab at (x, z) if that's fair; long themed pieces get a random heading.
        bool TryPlace(GameObject prefab, float x, float z)
        {
            if (prefab == null) return false;
            Obstacle prefabObstacle = prefab.GetComponent<Obstacle>();
            float radius = prefabObstacle != null ? prefabObstacle.radius : 1.2f;
            CourseObstacle kitPiece = prefabObstacle as CourseObstacle;
            if (kitPiece != null) radius = Mathf.Max(radius, kitPiece.halfLength, 0.8f);
            Vector3 position = new Vector3(x, 0f, z);
            if (!IsFair(position, radius)) return false;
            // Never in (or just in front of) the opening of a formation's band.
            if (ObstacleCourse.Active && ObstacleCourse.Instance.InOpening(position, radius + 0.6f)) return false;
            // A log that drifts across the lane mustn't end up in a gate or on a lantern either.
            if (ObstacleCourse.Active && prefabObstacle != null && prefabObstacle.sidewaysDrift != Vector2.zero
                && ObstacleCourse.Instance.InReservedRow(z, radius)) return false;
            // Long pieces (wrecks, floes, ridges) drift mostly along the lane, so they never read as a wall.
            float yaw = kitPiece == null ? 0f
                      : kitPiece.halfLength > 1.5f ? 90f + GameRandom.Spawn.Range(-35f, 35f) + (GameRandom.Spawn.Value < 0.5f ? 180f : 0f)
                      : GameRandom.Spawn.Range(0f, 360f);
            Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
            GameObject spawned = PoolManager.Spawn(prefab, position, facing);
            if (spawned != null && ObstacleCourse.Instance != null) ObstacleCourse.Instance.NoteClassic();
            return spawned != null;
        }

        GameObject ChoosePrefab(DifficultyManager difficulty, bool solidOnly = false)
        {
            if (solidOnly) return SolidPrefab();
            float jellyChance = 0.2f;
            float logChance = 0.2f;
            float creatureChance = 0.15f;
            if (difficulty != null)
            {
                jellyChance = difficulty.JellyfishChance;
                logChance = difficulty.LogChance;
                creatureChance = difficulty.CreatureChance;
            }

            float roll = GameRandom.Spawn.Value;
            if (roll < jellyChance && jellyfishPrefabs.Length > 0)
                return jellyfishPrefabs[GameRandom.Spawn.Range(0, jellyfishPrefabs.Length)];
            if (roll < jellyChance + logChance)
            {
                VoyageDirector voyage = VoyageDirector.Instance;
                GameObject themedLog = voyage != null ? ObstacleKit.Template(ObstacleCourse.FillerLong(voyage.ZoneIndex)) : null;
                if (themedLog != null) return themedLog;
                if (logPrefabs.Length > 0) return logPrefabs[GameRandom.Spawn.Range(0, logPrefabs.Length)];
            }
            if (roll < jellyChance + logChance + creatureChance && creaturePrefabs != null && creaturePrefabs.Length > 0)
                return creaturePrefabs[GameRandom.Spawn.Range(0, creaturePrefabs.Length)];
            return SolidPrefab();
        }

        // In the voyage, one of the zone's own pieces; a plain rock otherwise.
        GameObject SolidPrefab()
        {
            VoyageDirector voyage = VoyageDirector.Instance;
            if (DifficultyManager.UsesVoyage && voyage != null)
            {
                GameObject themed = ObstacleKit.Template(ObstacleCourse.FillerPiece(voyage.ZoneIndex));
                if (themed != null) return themed;
            }
            if (rockPrefabs.Length > 0)
                return rockPrefabs[GameRandom.Spawn.Range(0, rockPrefabs.Length)];
            return null;
        }

        // A position is fair if it doesn't overlap another obstacle and the boat
        // can still get past everything in this "row" of the lane.
        bool IsFair(Vector3 position, float radius)
        {
            // Each blocked piece of the row is stored as (from x, to x).
            List<Vector2> blocked = new List<Vector2>();
            blocked.Add(new Vector2(position.x - radius, position.x + radius));

            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle other = thing as Obstacle;
                if (other == null) continue;

                Vector3 offset = other.transform.position - position;
                bool tooCloseInZ = Mathf.Abs(offset.z) < other.radius + radius + 2f;
                bool tooCloseInX = Mathf.Abs(offset.x) < other.radius + radius + 0.5f;
                if (tooCloseInZ && tooCloseInX) return false;   // they would overlap

                // Obstacles within 8 m ahead/behind count as the same row.
                if (Mathf.Abs(offset.z) < 8f)
                {
                    float otherX = other.transform.position.x;
                    blocked.Add(new Vector2(otherX - other.radius, otherX + other.radius));
                }
            }

            return LargestGap(blocked) >= minimumGap;
        }

        // Walks across the lane from left to right and finds the widest free space.
        float LargestGap(List<Vector2> blocked)
        {
            blocked.Sort((a, b) => a.x.CompareTo(b.x));

            float halfWidth = PlayArea.ObstacleHalfWidth;
            float edge = -halfWidth - 1f;   // right edge of everything blocked so far
            float largest = 0f;
            foreach (Vector2 piece in blocked)
            {
                largest = Mathf.Max(largest, piece.x - edge);
                edge = Mathf.Max(edge, piece.y);
            }
            largest = Mathf.Max(largest, halfWidth + 1f - edge);
            return largest;
        }
    }
}
