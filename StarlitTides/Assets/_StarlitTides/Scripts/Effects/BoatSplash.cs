// BoatSplash: the boat's wake, spray and splashes.
//
// The wake is one continuous sheet lying on the water behind the boat, the
// way a real wake is one disturbed patch of sea with a shape inside it:
//
//   - every 0.35 m the boat moves through the water a "station" is laid at the
//     bow: a centre, the direction across the path, and the time
//   - each station drifts back with the water and rides the waves; its width
//     grows as the Kelvin arms spread (19.5 deg each side: speed * tan 19.5)
//     and then eases off, so the V opens and settles into two long lines
//   - the sheet is seven vertices across, each sitting on the waves
//
// StarlitWake.shader draws inside that sheet, in metres so it stays put on
// the water, after aerial photos of real wakes: a long bright centre wash of
// churned water behind the stern, two foamy bow-wave bands close beside it with
// dark water between, marbled foam that thins into veins and specks with
// ragged edges, and a blue bioluminescent glow inside the foam. Narrow on
// purpose: about 1.6 m wide at the boat, about 3 m at its far end.
//
// Where the hull meets the water:
//   - steering hard throws spray off the outside of the bow
//   - the bow cuts the sea: a fan of spray peels off both sides of the bow,
//     stronger the faster the boat goes through the water
//   - wave slaps: when the boat drops into a trough and the water catches it,
//     a burst of spray breaks round the bow

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class BoatSplash : MonoBehaviour
    {
        public BoatController boat;
        [Tooltip("Spray thrown off the outside of hard turns.")]
        public ParticleSystem turnSpray;

        [Header("Wake sheet")]
        [Tooltip("Half-angle of the V (degrees). Kelvin's classic value is 19.47.")]
        public float wakeAngle = 19.47f;
        [Tooltip("Metres the boat moves through the water between stations.")]
        public float stationSpacing = 0.35f;
        [Tooltip("Where the wake starts (m ahead of the boat's centre) and its half width there (the V arms ride just inside the edge).")]
        public float wakeBow = 0.9f, wakeHalfBeam = 0.45f;
        [Tooltip("The arms stop spreading at about this half width (m).")]
        public float wakeMaxSpread = 0.85f;
        [Tooltip("Seconds the wake lasts (short, like a small boat's: the arms fade by the end, the stern stripe sooner).")]
        public float wakeLife = 0.9f;
        [Tooltip("Speed through the water (m/s) at which the wake is at full strength.")]
        public float wakeFullSpeed = 16f;
        [Header("Wake look")]
        public Color foamColor = new Color(0.86f, 0.95f, 1f, 1f);
        [ColorUsage(false, true)] public Color glowColor = new Color(0.12f, 0.75f, 1.0f, 1f);
        [ColorUsage(false, true)] public Color sparkleColor = new Color(1.7f, 1.9f, 2.1f, 1f);   // glitter brightness (each glint has its own tint)

        [Header("Turn spray")]
        public float sprayFromSideSpeed = 6f;
        public float sprayRate = 160f;

        [Header("Bow spray and wave slaps")]
        [Tooltip("Spray drops per second off each side of the bow at full speed.")]
        public float bowSprayRate = 45f;
        [Tooltip("Dropping faster than this (m/s) and then being caught by the water makes a slap.")]
        public float slapDrop = 0.7f;

        struct Station { public Vector3 pos, vel, across; public float born, dist, spread, power; }
        readonly List<Station> stations = new List<Station>();

        const int Across = 7;
        Mesh mesh;
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<Vector2> uv0 = new List<Vector2>(), uv1 = new List<Vector2>();
        readonly List<int> tris = new List<int>();

        float travelled, totalDistance, sprayDebt;
        float bowDebt, fastestDrop, nextSlap;
        bool broken = true;   // the next station starts a new piece of sheet (after a stop)

        void Awake()
        {
            mesh = new Mesh { name = "Boat Wake" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            // The wake lives in world space: keep this object at the origin, unrotated.
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            transform.localScale = Vector3.one;
            MeshRenderer r = GetComponent<MeshRenderer>();
            if (r != null && r.sharedMaterial != null)
            {
                Material m = r.material;   // its own copy: the look is set here, not in the saved material
                m.SetColor("_FoamColor", foamColor);
                m.SetColor("_GlowColor", glowColor);
                m.SetColor("_SparkleColor", sparkleColor);
            }
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        void Update()
        {
            if (boat == null) { boat = BoatController.Instance; if (boat == null) return; }
            float dt = Time.deltaTime;
            float now = Time.time;
            GameManager game = GameManager.Instance;
            bool alive = game == null || game.State != GameState.GameOver;

            float tide = OceanController.Instance != null ? OceanController.Instance.tideSpeed : 6f;
            Vector3 v = boat.Velocity + boat.ExternalVelocity;
            Vector3 waterVel = new Vector3(0f, 0f, -tide);
            // Relative to the water (which flows toward -Z), the boat moves along this path.
            Vector3 throughWater = new Vector3(v.x, 0f, tide + v.z);
            float speed = throughWater.magnitude;
            Vector3 pos = boat.transform.position;
            Vector3 dir = speed > 0.01f ? throughWater / speed : Vector3.forward;

            bool grounded = OceanController.Instance == null || Mathf.Abs(pos.y - OceanController.Instance.GetWaterHeight(pos)) < 0.8f;
            if (alive && grounded && speed > 0.5f && dt > 0f)
            {
                // The bow points where the boat goes; lay the stations from there.
                Transform t = boat.visual != null ? boat.visual : boat.transform;
                Vector3 fwd = t.forward; fwd.y = 0f;
                fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : dir;
                Vector3 across = new Vector3(fwd.z, 0f, -fwd.x);
                float power = Mathf.Clamp01(speed / wakeFullSpeed) * 0.55f + 0.45f;
                float spread = speed * Mathf.Tan(wakeAngle * Mathf.Deg2Rad);
                Vector3 bow = pos + fwd * wakeBow;

                travelled += speed * dt;
                int guard = 0;
                while (travelled >= stationSpacing && guard++ < 16)
                {
                    travelled -= stationSpacing;
                    totalDistance += stationSpacing;
                    float back = travelled / speed;   // how long ago this station should have been laid
                    stations.Add(new Station
                    {
                        pos = bow + (waterVel - new Vector3(v.x, 0f, v.z)) * back, vel = waterVel, across = across,
                        born = now - back, dist = totalDistance, spread = spread, power = broken ? 0f : power,
                    });
                    broken = false;
                }
                UpdateTurnSpray(v, pos, dir, waterVel, dt);
                UpdateBowSpray(speed, waterVel, dt);
            }
            else if (!broken)
            {
                // No new wake: end the sheet softly so it doesn't join across the gap.
                travelled = 0f;
                broken = true;
                if (stations.Count > 0) { Station last = stations[stations.Count - 1]; last.power = 0f; stations[stations.Count - 1] = last; }
            }
            if (alive) UpdateSlap(now);

            Age(dt, now);
            BuildMesh(now);
        }

        // Moves every station with the water, drops the old ones.
        void Age(float dt, float now)
        {
            int dead = 0;
            for (int i = 0; i < stations.Count; i++)
            {
                Station p = stations[i];
                if (now - p.born > wakeLife) { dead = i + 1; continue; }
                p.pos += p.vel * dt;
                stations[i] = p;
            }
            if (dead > 0) stations.RemoveRange(0, Mathf.Min(dead, stations.Count));
        }

        // Half width of the sheet at an age: the arms spread at their Kelvin speed, then ease off.
        float HalfWidth(Station p, float age)
        {
            float grow = wakeMaxSpread * (1f - Mathf.Exp(-age * p.spread / wakeMaxSpread));
            return wakeHalfBeam + grow;
        }

        void BuildMesh(float now)
        {
            verts.Clear(); colors.Clear(); uv0.Clear(); uv1.Clear(); tris.Clear();
            OceanController ocean = OceanController.Instance;
            int count = stations.Count;
            for (int i = 0; i < count; i++)
            {
                Station p = stations[i];
                float age = Mathf.Max(0f, now - p.born);
                float w = HalfWidth(p, age);
                // Join neighbours smoothly through turns: average the across direction with the path.
                Vector3 side = p.across;
                if (i > 0 && i < count - 1)
                {
                    Vector3 tangent = stations[i + 1].pos - stations[i - 1].pos; tangent.y = 0f;
                    if (tangent.sqrMagnitude > 1e-4f)
                    {
                        Vector3 n = new Vector3(tangent.z, 0f, -tangent.x).normalized;
                        if (Vector3.Dot(n, side) < 0f) n = -n;
                        side = Vector3.Slerp(side, n, 0.6f);
                    }
                }
                // Fade in at the bow (the newest stations) and at a broken end.
                float newest = Mathf.Clamp01((count - 1 - i) / 3f);
                float a = p.power * Mathf.Lerp(0.25f, 1f, newest);
                Color col = new Color(1f, 1f, 1f, a);
                for (int k = 0; k < Across; k++)
                {
                    float u = k / (Across - 1f) * 2f - 1f;    // -1 .. 1 across
                    Vector3 q = p.pos + side * (u * w);
                    q.y = (ocean != null ? ocean.GetWaterHeight(q) : 0f) + 0.07f;
                    verts.Add(q);
                    colors.Add(col);
                    uv0.Add(new Vector2(p.dist, u));
                    uv1.Add(new Vector2(age / wakeLife, w));
                }
            }
            for (int i = 0; i < count - 1; i++)
            {
                if (stations[i].power <= 0f && stations[i + 1].power <= 0f) continue;   // a gap between two pieces
                int r0 = i * Across, r1 = (i + 1) * Across;
                for (int k = 0; k < Across - 1; k++)
                {
                    tris.Add(r0 + k); tris.Add(r1 + k); tris.Add(r0 + k + 1);
                    tris.Add(r0 + k + 1); tris.Add(r1 + k); tris.Add(r1 + k + 1);
                }
            }
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(boat != null ? boat.transform.position : Vector3.zero, new Vector3(140f, 30f, 140f));
        }

        void UpdateTurnSpray(Vector3 v, Vector3 pos, Vector3 dir, Vector3 waterVel, float dt)
        {
            if (turnSpray == null || Mathf.Abs(v.x) <= sprayFromSideSpeed) return;
            float side = Mathf.Sign(v.x);
            sprayDebt += (Mathf.Abs(v.x) - sprayFromSideSpeed) / sprayFromSideSpeed * sprayRate * dt;
            while (sprayDebt >= 1f)
            {
                sprayDebt -= 1f;
                var e = new ParticleSystem.EmitParams();
                e.position = pos + Vector3.right * side * 0.55f + dir * Random.Range(0.2f, 1.3f) + Vector3.up * 0.15f;   // off the bow, outside the turn
                e.velocity = waterVel * 0.6f + new Vector3(side * Random.Range(2f, 4.5f), Random.Range(2f, 4f), Random.Range(-1f, 1f));
                e.startSize = Random.Range(0.05f, 0.14f);
                e.startLifetime = Random.Range(0.4f, 0.75f);
                e.applyShapeToPosition = false;
                turnSpray.Emit(e, 1);
            }
        }

        // A point on the hull in the boat model's space (it turns and tilts with the boat).
        Vector3 Hull(float x, float y, float z)
        {
            Transform t = boat.visual != null ? boat.visual : boat.transform;
            return t.TransformPoint(new Vector3(x, y, z));
        }

        void UpdateBowSpray(float speed, Vector3 waterVel, float dt)
        {
            if (turnSpray == null) return;
            float k = Mathf.Clamp01((speed - 4f) / 14f);
            if (k <= 0f) return;
            Transform t = boat.visual != null ? boat.visual : boat.transform;
            Vector3 fwd = t.forward, right = t.right;
            bowDebt += bowSprayRate * k * 2f * dt;
            while (bowDebt >= 1f)
            {
                bowDebt -= 1f;
                float side = Random.value < 0.5f ? -1f : 1f;
                var e = new ParticleSystem.EmitParams();
                e.position = Hull(side * Random.Range(0.12f, 0.3f), 0.2f, Random.Range(0.9f, 1.35f));
                e.velocity = waterVel * 0.45f + right * side * Random.Range(1f, 2.6f) * (0.6f + k)
                             + Vector3.up * Random.Range(1.1f, 2.4f) * (0.5f + k) + fwd * Random.Range(0f, 0.8f);
                e.startSize = Random.Range(0.04f, 0.1f);
                e.startLifetime = Random.Range(0.3f, 0.55f);
                e.applyShapeToPosition = false;
                turnSpray.Emit(e, 1);
            }
        }

        // The boat dropped into a trough and the water caught it: spray and light round the bow.
        void UpdateSlap(float now)
        {
            float heave = boat.HeaveVelocity;
            if (heave < fastestDrop) fastestDrop = heave;
            if (heave < -0.05f) return;
            float drop = -fastestDrop;
            fastestDrop = 0f;
            if (drop < slapDrop || now < nextSlap || turnSpray == null) return;
            nextSlap = now + 0.45f;
            float k = Mathf.Clamp01((drop - slapDrop) / 1.5f);
            // Seen, not heard: the hull's water loop carries the sound of the boat in the sea, and the splash
            // recordings belong to the animals (a dolphin's splash on every wave sounded wrong).
            Transform t = boat.visual != null ? boat.visual : boat.transform;
            Vector3 right = t.right;
            int n = Mathf.RoundToInt(Mathf.Lerp(10f, 32f, k));
            for (int i = 0; i < n; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                var e = new ParticleSystem.EmitParams();
                e.position = Hull(side * Random.Range(0.15f, 0.42f), 0.15f, Random.Range(-0.3f, 1.3f));
                e.velocity = right * side * Random.Range(1.2f, 3.2f) * (0.7f + k) + Vector3.up * Random.Range(1.5f, 3.6f) * (0.6f + k)
                             + Vector3.back * Random.Range(0.5f, 2f);
                e.startSize = Random.Range(0.05f, 0.14f);
                e.startLifetime = Random.Range(0.45f, 0.8f);
                e.applyShapeToPosition = false;
                turnSpray.Emit(e, 1);
            }
        }
    }
}
