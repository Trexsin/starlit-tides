// OrbPlacement: keeps orbs (and the golden star pickup) out of rocks, logs and course pieces.
//
// Orbs come from many places (chains, course spots, sea events, bosses, creature drops, the star trail) and the rocks
// come from others, in either order, so neither side can check alone. All of them call in here instead:
//   - an orb that spawns touching a solid obstacle, or inside a course piece that is planned but not out yet,
//     moves to the nearest clear spot (Settle)
//   - an obstacle that spawns on top of orbs already out moves them the same way (MakeRoom)
//   - things keep moving after that (logs drift across, masts come down, a whirlpool turns), so every orb still well
//     ahead of the boat looks again a few times a second and glides clear if something is on it (Crowded, Orb.Tick).
//     Logs and sliding pieces are judged by where they will be when the boat gets there, not by where they are now
//   - gates, lanterns and beacons aren't orbs: they ask for a clear place before they appear (ClearX)
//
// "Touching" means the boat couldn't take the orb without a good chance of hitting the obstacle. It is measured from the
// obstacle's real colliders, so an orb beside a long wreck, or between the posts of a gate, is left where it is; the boat also
// needs a short straight run in and out, so one right behind a rock counts as touching. Dare
// orbs sit 1.4 m clear of their rock on purpose, which is outside this too.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public static class OrbPlacement
    {
        // Orb centre closer than this to an obstacle's edge: the boat can't take it cleanly.
        const float Touch = 0.9f;
        // Where it is moved to must be at least this clear (a bit more, so it doesn't sit on the edge).
        const float Clear = 1.3f;
        // The boat's run in and out of an orb: this far before and after it (m), with this much room to each side.
        const float LaneReach = 2.4f, LaneSide = 0.65f;
        // Closer than this (seconds) it is certain enough where a sliding piece will be when the boat arrives.
        const float SlideSure = 3f;
        // Obstacles further than this along the lane can't matter (the longest reach is a fallen mast, about 7 m).
        const float NearZ = 12f;
        static readonly Vector2[] steps = Steps();   // sideways and ahead, nearest first
        static readonly List<Orb> crowded = new List<Orb>();
        static readonly float[] phases = new float[8];

        static Vector2[] Steps()
        {
            var list = new List<Vector2>();
            foreach (float ahead in new[] { 0f, 2.5f, 5f, 8f })
                for (int i = 0; i <= 14; i++)
                {
                    if (i == 0 && ahead == 0f) continue;
                    list.Add(new Vector2(i * 1.2f, ahead));
                    if (i > 0) list.Add(new Vector2(-i * 1.2f, ahead));
                }
            // Sideways is the smaller change to a chain than further on.
            list.Sort((a, b) => (Mathf.Abs(a.x) + a.y * 1.5f).CompareTo(Mathf.Abs(b.x) + b.y * 1.5f));
            return list.ToArray();
        }

        /// <summary>A rock, log or course piece the boat can hit (not creatures, jellyfish, waves or the invisible
        /// hazard a strike uses for a moment). A column still asleep under the water counts: it will come up.</summary>
        public static bool Solid(Obstacle o)
        {
            if (o == null || !o.isActiveAndEnabled || o.IsCreature) return false;
            if (o.type != ObstacleType.Rock && o.type != ObstacleType.Log) return false;
            if (o is WhaleWave || o is BossBody) return false;
            CourseObstacle piece = o as CourseObstacle;
            if (piece != null) return true;
            foreach (Collider c in o.Shapes) if (c != null && c.enabled) return true;
            return false;
        }

        // ------------------------------------------------------------------ distances

        /// <summary>Metres from p to the obstacle's edge on the water (negative inside it) when the boat gets to p: a log
        /// is measured where it will have drifted to, a piece that slides from side to side where it will be in its
        /// swing (far off, where it is most of the time), a turning one for its whole circle, one that topples for the
        /// ground it will fall on too.</summary>
        static float Gap(Obstacle o, Vector3 p)
        {
            CourseObstacle piece = o as CourseObstacle;
            float seconds = SecondsAway(p);
            p.x -= o.extraDrift.x * seconds;
            if (piece == null) return ShapesGap(o, null, p);
            switch (piece.Motion)
            {
                case CourseMotion.Spin:
                    return Flat(p - o.transform.position).magnitude - Mathf.Max(o.radius, piece.halfLength);
                case CourseMotion.Slide:
                    if (seconds < SlideSure)
                    {
                        float least = float.MaxValue;
                        for (int i = -1; i <= 1; i++)
                            least = Mathf.Min(least, ShapesGap(o, piece, p - Vector3.right * piece.SlideIn(seconds + i * 0.3f)));
                        return least;
                    }
                    for (int i = 0; i < phases.Length; i++)
                        phases[i] = ShapesGap(o, piece, p - Vector3.right * piece.SlideOffset((i + 0.5f) / phases.Length));
                    Array.Sort(phases);
                    return phases[2];   // covered three eighths of the time or more counts as covered
                default:
                    return ShapesGap(o, piece, p);
            }
        }

        // Seconds until the tide has carried this spot to the boat.
        static float SecondsAway(Vector3 p)
        {
            BoatController boat = BoatController.Instance;
            if (boat == null) return 0f;
            float tide = OceanController.Instance != null ? Mathf.Max(3f, OceanController.Instance.tideSpeed) : 8f;
            return Mathf.Max(0f, (p.z - boat.transform.position.z) / tide);
        }

        static float ShapesGap(Obstacle o, CourseObstacle piece, Vector3 p)
        {
            float best = float.MaxValue;
            bool any = false;
            foreach (Collider c in o.Shapes)
            {
                if (c == null) continue;
                if (piece != null)
                {
                    if (c == piece.beamCollider && piece.Motion == CourseMotion.Pulse) continue;   // off half the time: an orb in a gate is the lure
                    if (c == piece.fallenCollider && piece.Motion != CourseMotion.Topple) continue;
                }
                float g;
                if (!ShapeGap(c, p, out g)) continue;
                any = true;
                best = Mathf.Min(best, g);
            }
            return any ? best : Flat(p - o.transform.position).magnitude - o.radius;
        }

        // Worked out from the shape itself, not Physics: a piece that has only just been placed isn't in the physics
        // scene yet, and a column asleep under the water has its colliders off.
        static bool ShapeGap(Collider c, Vector3 p, out float gap)
        {
            gap = 0f;
            Transform t = c.transform;
            Vector3 s = t.lossyScale;
            s = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            SphereCollider ball = c as SphereCollider;
            if (ball != null)
            {
                gap = Flat(p - t.TransformPoint(ball.center)).magnitude - ball.radius * Mathf.Max(s.x, Mathf.Max(s.y, s.z));
                return true;
            }
            CapsuleCollider capsule = c as CapsuleCollider;
            if (capsule != null)
            {
                Vector3 off = Flat(p - t.TransformPoint(capsule.center));
                float r, half = 0f;
                Vector3 axis = Vector3.zero;
                if (capsule.direction == 1) r = capsule.radius * Mathf.Max(s.x, s.z);
                else
                {
                    bool x = capsule.direction == 0;
                    r = capsule.radius * Mathf.Max(s.y, x ? s.z : s.x);
                    half = Mathf.Max(0f, capsule.height * 0.5f * (x ? s.x : s.z) - r);
                    axis = Flat(x ? t.right : t.forward).normalized;
                }
                off -= axis * Mathf.Clamp(Vector3.Dot(off, axis), -half, half);
                gap = off.magnitude - r;
                return true;
            }
            BoxCollider box = c as BoxCollider;
            if (box != null)
            {
                Vector3 off = Flat(p - t.TransformPoint(box.center));
                float dx = Mathf.Abs(Vector3.Dot(off, Flat(t.right).normalized)) - box.size.x * 0.5f * s.x;
                float dz = Mathf.Abs(Vector3.Dot(off, Flat(t.forward).normalized)) - box.size.z * 0.5f * s.z;
                gap = new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dz, 0f)).magnitude + Mathf.Min(Mathf.Max(dx, dz), 0f);
                return true;
            }
            return false;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // ------------------------------------------------------------------ orbs

        /// <summary>The boat fits here: nothing solid (out or planned) within 'margin' metres.</summary>
        static bool IsClear(Vector3 p, float margin, bool lane = true)
        {
            if (Touching(p, margin, lane) != null) return false;
            return !ObstacleCourse.Active || !ObstacleCourse.Instance.Blocked(p, margin - 0.4f);
        }

        /// <summary>An obstacle within 'margin' metres of this spot (null when it's fine). With 'lane', also one just in
        /// front of or behind it: the boat comes in along the lane and can't turn on the spot, so an orb right behind
        /// a wreck is as good as inside it.</summary>
        static Obstacle Touching(Vector3 p, float margin, bool lane = true)
        {
            float side = Mathf.Max(LaneSide, margin - 0.4f);
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || Mathf.Abs(o.transform.position.z - p.z) > NearZ || !Solid(o)) continue;
                float gap = Gap(o, p);
                if (gap < margin) return o;
                if (!lane || gap > LaneReach + side) continue;   // (too far off for the run in or out to touch it)
                for (float dz = -LaneReach; dz <= LaneReach + 0.01f; dz += LaneReach * 0.5f)
                    if (dz != 0f && Gap(o, p + Vector3.forward * dz) < side) return o;
            }
            return null;
        }

        /// <summary>The nearest clear spot to 'p' (sideways first, away from 'from' when given). Returns false (and p
        /// unchanged) if nothing nearby is clear.</summary>
        static bool FindClear(ref Vector3 p, Vector3? from = null)
        {
            float away = from.HasValue && from.Value.x > p.x ? -1f : 1f;
            foreach (Vector2 step in steps)
            {
                Vector3 q = p + new Vector3(step.x * away, 0f, step.y);
                if (Mathf.Abs(q.x) > PlayArea.OrbHalfWidth + 0.01f || !IsClear(q, Clear)) continue;
                p = q;
                return true;
            }
            return false;
        }

        /// <summary>Called by an orb as it spawns: moves it off an obstacle or out of a planned course piece.</summary>
        public static void Settle(Orb orb)
        {
            Vector3 p = orb.transform.position;
            Obstacle hit = Touching(p, Touch);
            bool planned = hit == null && ObstacleCourse.Active && ObstacleCourse.Instance.Blocked(p, 0.6f);
            if (hit == null && !planned) return;
            if (FindClear(ref p, hit != null ? hit.transform.position : (Vector3?)null)) orb.transform.position = p;
        }

        /// <summary>True if something solid is on the orb now; 'move' is then the way to the nearest clear spot.</summary>
        public static bool Crowded(Orb orb, out Vector3 move)
        {
            move = Vector3.zero;
            Vector3 p = orb.transform.position, to = p;
            Obstacle hit = Touching(p, Touch);
            if (hit == null || !FindClear(ref to, hit.transform.position)) return false;
            move = Flat(to - p);
            return true;
        }

        /// <summary>Called by a solid obstacle once it is in place: moves any orbs it landed on.</summary>
        public static void MakeRoom(Obstacle o)
        {
            if (!Solid(o)) return;
            Vector3 c = o.transform.position;
            crowded.Clear();
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Orb orb = thing as Orb;
                if (orb == null || Mathf.Abs(orb.transform.position.z - c.z) > NearZ) continue;
                if (Touching(orb.transform.position, Touch) != null) crowded.Add(orb);
            }
            foreach (Orb orb in crowded)
            {
                Vector3 p = orb.transform.position;
                if (FindClear(ref p, c)) orb.transform.position = p;
            }
            crowded.Clear();
        }

        // ------------------------------------------------------------------ gates, lanterns, beacons

        /// <summary>The x nearest to 'x' (within lo..hi) where a stretch of open water 2 x halfX wide and 2 x halfZ long
        /// is free of anything solid, out or planned. False (and x unchanged) if there is none.</summary>
        public static bool ClearX(ref float x, float z, float halfX, float halfZ, float lo, float hi)
        {
            const float step = 0.8f;
            for (int i = 0; i * step <= hi - lo + step; i++)
                for (int s = 0; s < (i == 0 ? 1 : 2); s++)
                {
                    float q = x + (s == 0 ? i : -i) * step;
                    if (q < lo - 0.01f || q > hi + 0.01f || !AreaClear(new Vector3(q, 0f, z), halfX, halfZ)) continue;
                    x = q;
                    return true;
                }
            return false;
        }

        /// <summary>Where to leave the gap in a row of creatures laid across the lane at z: the x nearest to 'want' where
        /// the boat can sail straight through, with no rock, log or stray jelly in it, and none let in afterwards. It
        /// looks within 'reach' of 'want' first, then the whole of -half..half. 'slide' is how far to each side the gap
        /// may be when the boat gets there (a row riding a current: that depends on the boat's speed).</summary>
        public static float OpenGap(float want, float z, float halfZ, float reach, float half, float slide = 0f)
        {
            const float Room = 2.4f, Least = 1.2f;   // to each side of the middle; the boat is 0.6
            float x = Mathf.Clamp(want, -half, half);
            float near = Mathf.Max(-half, x - reach), far = Mathf.Min(half, x + reach);
            bool open = GapAt(ref x, z, Room + slide, halfZ, near, far) || GapAt(ref x, z, Room, halfZ, near, far)
                     || GapAt(ref x, z, Room, halfZ, -half, half) || GapAt(ref x, z, Least, halfZ, -half, half);
            if (open && ObstacleCourse.Instance != null) ObstacleCourse.Instance.Reserve(new Vector3(x, 0f, z), Room + slide, halfZ);
            return x;
        }

        /// <summary>The same for a row that lands so soon that its gap has to stay within the boat's reach: the clear x nearest
        /// to 'want' within lo..hi ('want' if there is none). 'keep' keeps new rocks out of it too, for a row that comes
        /// in from the spawn row.</summary>
        public static float OpenGapNear(float want, float z, float halfZ, float lo, float hi, bool keep = false)
        {
            float x = Mathf.Clamp(want, lo, hi);
            bool open = GapAt(ref x, z, 2.4f, halfZ, lo, hi) || GapAt(ref x, z, 1.2f, halfZ, lo, hi);
            if (open && keep && ObstacleCourse.Instance != null) ObstacleCourse.Instance.Reserve(new Vector3(x, 0f, z), 2.4f, halfZ);
            return x;
        }

        /// <summary>The same for a wall made of pieces: the slot nearest to 'want' within lo..hi whose middle (first + slot x
        /// width) is clear ('want' if none is). 'open' is how wide the way through is. The wall starts at z and rolls in
        /// 'surge' m/s faster than the tide, so it overtakes rocks: what counts is what lies where it meets the boat.</summary>
        public static int OpenSlot(int want, int lo, int hi, float first, float width, float open, float z, float surge)
        {
            want = Mathf.Clamp(want, lo, hi);
            float tide = SeaEventDirector.Tide, boatZ = SeaEventDirector.BoatZ, meet = boatZ + (z - boatZ) * tide / (tide + surge);
            for (float half = Mathf.Min(2.4f, open * 0.5f - 0.6f); half >= 0.6f; half -= 0.6f)
                for (int i = 0; i <= hi - lo; i++)
                    for (int s = 0; s < (i == 0 ? 1 : 2); s++)
                    {
                        int slot = want + (s == 0 ? i : -i);
                        if (slot < lo || slot > hi) continue;
                        Vector3 p = new Vector3(first + slot * width, 0f, meet);
                        if (!JellyIn(p, half, 4f) && AreaClear(p, half, 4f)) return slot;
                    }
            return want;
        }

        static bool GapAt(ref float x, float z, float halfX, float halfZ, float lo, float hi)
        {
            const float step = 0.8f;
            for (int i = 0; i * step <= hi - lo + step; i++)
                for (int s = 0; s < (i == 0 ? 1 : 2); s++)
                {
                    float q = x + (s == 0 ? i : -i) * step;
                    if (q < lo - 0.01f || q > hi + 0.01f) continue;
                    Vector3 p = new Vector3(q, 0f, z);
                    if (JellyIn(p, halfX, halfZ) || !AreaClear(p, halfX, halfZ)) continue;
                    x = q;
                    return true;
                }
            return false;
        }

        static bool JellyIn(Vector3 centre, float halfX, float halfZ)
        {
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Jellyfish j = thing as Jellyfish;
                if (j == null || !j.isActiveAndEnabled) continue;
                Vector3 off = j.transform.position - centre;
                if (Mathf.Abs(off.x) < halfX + j.radius && Mathf.Abs(off.z) < halfZ + j.radius) return true;
            }
            return false;
        }

        static bool AreaClear(Vector3 centre, float halfX, float halfZ)
        {
            const float grid = 1.5f;
            int nx = Mathf.Max(1, Mathf.CeilToInt(halfX * 2f / grid)), nz = Mathf.Max(1, Mathf.CeilToInt(halfZ * 2f / grid));
            for (int i = 0; i <= nx; i++)
                for (int k = 0; k <= nz; k++)
                {
                    Vector3 p = centre + new Vector3(Mathf.Lerp(-halfX, halfX, i / (float)nx), 0f, Mathf.Lerp(-halfZ, halfZ, k / (float)nz));
                    if (!IsClear(p, 0.7f, false)) return false;
                }
            return true;
        }
    }
}
