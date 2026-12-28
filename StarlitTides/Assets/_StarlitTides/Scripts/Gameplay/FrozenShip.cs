// FrozenShip: a tall ship held in the ice, its main mast about to go (Orca Strait).
//
// From far off the mast already leans the way it will fall. As the ship drifts in it creaks, a line of danger light
// shows where it will land, and it comes down across that side of the lane. Go round by the other side, or put on
// speed and pass under it: there are orbs behind it for whoever does. It falls by where the ship is in the lane,
// not by where the boat is, so sailing well forward really does get you there sooner.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class FrozenShip : Obstacle
    {
        /// <summary>How far the hull lists to port (degrees).</summary>
        public const float List = 9f;
        public const float MastLength = 8.6f;
        /// <summary>How far from the ship's middle the fallen mast reaches.</summary>
        public const float FallReach = 9.4f;
        /// <summary>The crags round it: x, z, height, radius.</summary>
        public static readonly Vector4[] Ice =
        {
            new Vector4(-2.6f, -3f, 3f, 3f), new Vector4(2.4f, -4.6f, 2.2f, 2.8f), new Vector4(-2.4f, 1.6f, 1.7f, 2.8f),
            new Vector4(2.5f, 1.4f, 1.4f, 2.5f), new Vector4(-1.6f, 5f, 2.3f, 2.3f), new Vector4(1.8f, 5.2f, 1.5f, 2.2f),
        };

        const float LaneRow = 4f;          // the row the timing is set for: the middle of where the boat sails
        const float WarnAt = 3.6f, FallAt = 0.98f, FallTime = 0.9f;   // seconds before the mast's line reaches that row

        Transform mast;
        BoxCollider fallen;
        float side = 1f, state, fallenAngle, sinceSnap, sinceLand, nextChip;
        bool marked, snapped, landed;
        Transform ship;
        Quaternion shipRest;
        readonly Octopus.LightLine line = new Octopus.LightLine();   // where the mast will lie
        readonly List<Vector3> path = new List<Vector3>();

        /// <summary>The way the mast falls: +1 right, -1 left.</summary>
        public float Side { get { return side; } }
        public bool Landed { get { return landed; } }

        protected override bool TracksApproach { get { return false; } }

        protected override void Awake()
        {
            // (Colliders before the base class looks for them.)
            foreach (Vector4 c in Ice) Ball(new Vector3(c.x, 0f, c.y), c.w * 0.72f);
            Slab("Hull", new Vector3(0f, 1f, 0f), new Vector3(3.6f, 3.4f, 13.4f));
            fallen = Slab("Fallen Mast", new Vector3(FallReach * 0.5f + 1f, 0.4f, 0.3f), new Vector3(FallReach - 2f, 1.8f, 1.7f));
            fallen.enabled = false;
            base.Awake();
            mast = visual.Find("Ship/Main Mast");
            ship = visual.Find("Ship");
            shipRest = ship.localRotation;
        }

        void Ball(Vector3 at, float r)
        {
            SphereCollider c = new GameObject("Ice").AddComponent<SphereCollider>();
            c.transform.SetParent(transform, false);
            c.center = at; c.radius = r; c.isTrigger = true;
        }

        BoxCollider Slab(string name, Vector3 at, Vector3 size)
        {
            BoxCollider c = new GameObject(name).AddComponent<BoxCollider>();
            c.transform.SetParent(transform, false);
            c.center = at; c.size = size; c.isTrigger = true;
            return c;
        }

        protected override bool PlacedOnSpawn { get { return false; } }

        protected override void OnSpawned()
        {
            base.OnSpawned();
            transform.rotation = Quaternion.identity;
            followWaves = 0.12f;
            state = sinceSnap = sinceLand = nextChip = 0f;
            marked = snapped = landed = false;
            ship.localRotation = shipRest;
            fallen.enabled = false;
            Begin(1f);
            OrbPlacement.MakeRoom(this);
        }

        /// <summary>The mast will fall to the right (+1) or the left (-1).</summary>
        public void Begin(float toSide)
        {
            side = toSide < 0f ? -1f : 1f;
            fallenAngle = 106f + List * side;   // (the hull lists, so the mast has further to go to starboard)
            Vector3 c = fallen.center;
            fallen.center = new Vector3(Mathf.Abs(c.x) * side, c.y, c.z);
            Lean(5f);
            ShowLine(0f);
        }

        void Lean(float degrees) { mast.localRotation = Quaternion.Euler(0f, 0f, -degrees * side); }

        float SecondsToLane { get { return (transform.position.z - LaneRow) / SeaEventDirector.Tide; } }

        protected override void Tick(float dt)
        {
            float t = SecondsToLane;
            if (snapped) Recoil(dt);
            if (landed) return;
            if (t > WarnAt) { Lean(5f + 0.6f * Mathf.Sin(Time.time * 1.1f)); return; }
            if (!marked) Mark();
            ShowLine((WarnAt - t) / 0.7f);
            if (t > FallAt)
            {
                // It gives, a little at a time.
                float k = Mathf.InverseLerp(WarnAt, FallAt, t);
                // In jerks: it holds, cracks and gives, holds again, and each time chips fly from the break.
                float jerk = Mathf.Floor(k * 4f) / 4f + Mathf.SmoothStep(0f, 0.25f, Mathf.Clamp01((k * 4f % 1f) * 4f));
                Lean(5f + 13f * jerk * jerk + Mathf.Sin(Time.time * 34f) * 0.7f * k);
                if (k > nextChip) { nextChip = Mathf.Floor(k * 4f) / 4f + 0.27f; Chips(5, 4f); }
                WarnBoat(t - FallAt + FallTime);
                return;
            }
            if (!snapped) Snap();
            state = Mathf.MoveTowards(state, 1f, dt / FallTime);
            Lean(Mathf.Lerp(18f, fallenAngle, state * state));
            WarnBoat((1f - state) * FallTime);
            if (state >= 1f) Land();
        }

        // A red path on the water where the mast will lie; it runs out from the hull as it gives.
        void ShowLine(float grown)
        {
            if (grown <= 0f) { line.Clear(); return; }
            path.Clear();
            float reach = Mathf.Lerp(2.6f, FallReach + 0.4f, grown);
            for (int i = 0; i <= 8; i++)
            {
                Vector3 p = transform.position + new Vector3(side * Mathf.Lerp(2.6f, reach, i / 8f), 0f, 0.3f);
                p.y = AbilitySystem.WaterHeight(p) + 0.12f;
                path.Add(p);
            }
            line.Show(path, SeaEventDirector.Danger, 0.55f);
        }

        protected override void OnDisable() { line.Clear(); base.OnDisable(); }

        void Mark()
        {
            marked = true;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.ArmRise, transform.position, 0.9f);
        }

        // The sign: only for a boat that would be under it, and how far it is to the open water past its tip.
        void WarnBoat(float seconds)
        {
            BoatController boat = BoatController.Instance;
            if (boat == null || AttackDirector.Instance == null) return;
            Vector3 b = boat.transform.position, p = transform.position;
            float out_ = (b.x - p.x) * side;
            if (out_ < 0f || out_ > FallReach + 1f || b.z > p.z) return;
            float arrive = (p.z - b.z) / SeaEventDirector.Tide;
            AttackDirector.Instance.Warn(new Vector3(b.x, 0f, p.z), 0.4f, Mathf.Max(seconds, arrive), FallReach + 1f - out_);
        }

        Vector3 Break { get { return mast.position; } }

        // Splinters of ice from the break.
        void Chips(int count, float speed)
        {
            SplashFx.Spray(Break, new Vector3(side * speed * 0.6f, speed, 0f), 2.6f, 0.17f, count);
            AbilityFx.Sparks(Break, count, new Color(0.5f, 1.1f, 1.5f), speed, 0.5f, 0.16f);
        }

        void Snap()
        {
            snapped = true;
            sinceSnap = 0f;
            Chips(14, 7f);
            AbilityFx.Flare(Break, 4f, new Color(0.5f, 1.1f, 1.5f), 0.3f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.RingFlash, Break, 0.6f);
        }

        // The hull rolls away as the weight leaves it and rocks back; the mast bounces once or twice on the water it hit.
        void Recoil(float dt)
        {
            sinceSnap += dt;
            float roll = -4.5f * Mathf.Exp(-1.5f * sinceSnap) * Mathf.Sin(sinceSnap * 5f);
            if (landed)
            {
                sinceLand += dt;
                roll += 3.5f * Mathf.Exp(-2.2f * sinceLand) * Mathf.Sin(sinceLand * 7f);
                Lean(fallenAngle - 11f * Mathf.Exp(-3.2f * sinceLand) * Mathf.Abs(Mathf.Sin(sinceLand * 6.5f)));
            }
            else if (state > 0.1f && Time.time > nextChip)
            {
                // Rime streams off the yards on the way down.
                nextChip = Time.time + 0.07f;
                SplashFx.Spray(mast.TransformPoint(new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(3f, MastLength), 0f)), new Vector3(0f, 1.5f, 0f), 1.2f, 0.12f, 2);
            }
            ship.localRotation = Quaternion.Euler(0f, 0f, -roll * side) * shipRest;
        }

        void Land()
        {
            sinceLand = 0f;
            landed = true;
            ShowLine(0f);
            fallen.enabled = true;
            Vector3 tip = transform.position + new Vector3(side * FallReach * 0.7f, 0.5f, 0.3f);
            SplashFx.Spray(tip, new Vector3(side * 2.5f, 7f, 0f), 4f, 0.26f, 16);
            AbilityFx.Sparks(tip, 10, new Color(0.5f, 1.1f, 1.5f), 6f, 0.7f, 0.2f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = transform.position + new Vector3(side * (3.5f + i * 2.6f), 0f, 0.3f);
                p.y = AbilitySystem.WaterHeight(p);
                SplashFx.Play(p, 1.1f, 5.5f, i == 1);
            }
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.Slam, transform.position, 1f);
            if (HitFeedback.Instance != null) HitFeedback.Instance.Rumble(0.22f);
            OrbPlacement.MakeRoom(this);
        }
    }
}
