// OrbPlacement: keeps orbs (and the golden star pickup) out of rocks, logs and course pieces.
//
// Orbs come from many places (chains, course spots, sea events, bosses, creature drops, the star trail) and the rocks
// come from others, in either order, so neither side can check alone. Both ends call in here instead:
//   - an orb that spawns touching a solid obstacle, or inside a course piece that is planned but not out yet,
//     moves to the nearest clear spot (sideways first, away from the obstacle, then a little further on)
//   - an obstacle that spawns on top of orbs already out moves them the same way
// "Touching" means the boat couldn't take the orb without hitting the obstacle. Dare orbs sit 1.4 m clear of their
// rock on purpose, which is outside this, so they stay where they are.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public static class OrbPlacement
    {
        // Orb centre closer than radius + Touch to an obstacle's centre: the boat can't take it cleanly.
        const float Touch = 1.0f;
        // Where it is moved to must be at least this clear (a bit more, so it doesn't sit on the edge).
        const float Clear = 1.4f;
        static readonly float[] SideSteps = { 1.2f, 2.4f, 3.6f, 4.8f, 6f };
        static readonly float[] AheadSteps = { 0f, 2.5f, 5f };
        static readonly List<Collider> colliders = new List<Collider>();
        static readonly List<Orb> crowded = new List<Orb>();

        /// <summary>A rock, log or course piece the boat can hit (not creatures, jellyfish, waves or the invisible
        /// hazard a strike uses for a moment).</summary>
        public static bool Solid(Obstacle o)
        {
            if (o == null || !o.isActiveAndEnabled || o.IsCreature) return false;
            if (o.type != ObstacleType.Rock && o.type != ObstacleType.Log) return false;
            if (o is WhaleWave || o is BossBody) return false;
            o.GetComponentsInChildren(false, colliders);
            foreach (Collider c in colliders) if (c.enabled) return true;
            return false;
        }

        static float Reach(Obstacle o)
        {
            CourseObstacle piece = o as CourseObstacle;
            return piece != null ? Mathf.Max(o.radius, piece.halfLength) : o.radius;
        }

        static bool IsClear(Vector3 p, float margin)
        {
            if (Mathf.Abs(p.x) > PlayArea.OrbHalfWidth + 0.01f) return false;
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || !Solid(o)) continue;
                Vector3 off = o.transform.position - p; off.y = 0f;
                if (off.magnitude < Reach(o) + margin) return false;
            }
            // Course pieces that are planned but not spawned yet.
            if (ObstacleCourse.Active && ObstacleCourse.Instance.Blocked(p, margin - 0.4f)) return false;
            return true;
        }

        /// <summary>The obstacle this spot is touching, if any (null when it's fine).</summary>
        static Obstacle Touching(Vector3 p)
        {
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || !Solid(o)) continue;
                Vector3 off = o.transform.position - p; off.y = 0f;
                if (off.magnitude < Reach(o) + Touch) return o;
            }
            return null;
        }

        /// <summary>The nearest clear spot to 'p': sideways first (away from 'from' when given), then a little further on.
        /// Returns false (and p unchanged) if nothing nearby is clear.</summary>
        public static bool FindClear(ref Vector3 p, Vector3? from = null)
        {
            float away = from.HasValue && from.Value.x > p.x ? -1f : 1f;
            foreach (float ahead in AheadSteps)
            {
                Vector3 basePos = p + new Vector3(0f, 0f, ahead);
                if (ahead > 0f && IsClear(basePos, Clear)) { p = basePos; return true; }
                foreach (float step in SideSteps)
                    for (int s = 0; s < 2; s++)
                    {
                        Vector3 q = basePos + new Vector3((s == 0 ? away : -away) * step, 0f, 0f);
                        if (IsClear(q, Clear)) { p = q; return true; }
                    }
            }
            return false;
        }

        /// <summary>Called by an orb as it spawns: moves it off an obstacle or out of a planned course piece.</summary>
        public static void Settle(Orb orb)
        {
            Vector3 p = orb.transform.position;
            Obstacle hit = Touching(p);
            bool planned = hit == null && ObstacleCourse.Active && ObstacleCourse.Instance.Blocked(p, 0.6f);
            if (hit == null && !planned) return;
            if (FindClear(ref p, hit != null ? hit.transform.position : (Vector3?)null)) orb.transform.position = p;
        }

        /// <summary>Called by a solid obstacle as it spawns: moves any orbs it landed on.</summary>
        public static void MakeRoom(Obstacle o)
        {
            if (!Solid(o)) return;
            Vector3 c = o.transform.position;
            float reach = Reach(o) + Touch;
            crowded.Clear();
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Orb orb = thing as Orb;
                if (orb == null) continue;
                Vector3 off = orb.transform.position - c; off.y = 0f;
                if (off.magnitude < reach) crowded.Add(orb);
            }
            foreach (Orb orb in crowded)
            {
                Vector3 p = orb.transform.position;
                if (FindClear(ref p, c)) orb.transform.position = p;
            }
            crowded.Clear();
        }
    }
}
