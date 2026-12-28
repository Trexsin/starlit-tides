// MoonWell: a dome of bright water that throws the boat aside (Glow Reef).
//
// It does no harm. Whatever sails onto it slides off the side it came on, hard: into an orb if you met it on the
// right side, into the coral if you didn't. It swells slowly before it is touched and rings spread from it, so it
// reads from far off. A dash cuts straight through.

using UnityEngine;

namespace StarlitTides
{
    public class MoonWell : Obstacle
    {
        /// <summary>Radius of the dome (m).</summary>
        public const float Reach = 2.6f;
        const float Throw = 17f, Rest = 1.1f, Low = 0.5f, High = 1.35f;
        const int Around = 48, Heights = 12;

        Transform lens, mist;
        float swell, armedAt;
        float stand, standSpeed;   // how high the water stands, springing back after a throw
        MeshRenderer lensLook;
        static readonly int SwellId = Shader.PropertyToID("_Swell");
        static MaterialPropertyBlock block;
        Mesh[] rings;
        Vector3[] ringVerts;
        readonly float[] ringHeights = new float[Heights];
        MeshRenderer[] ringLook;

        /// <summary>Raised when one throws the boat (+1 right, -1 left).</summary>
        public static event System.Action<float> OnThrow;

        protected override bool TracksApproach { get { return false; } }
        protected override bool UsesWaveTilt { get { return true; } }
        protected override float TiltRadius { get { return 2f; } }

        protected override void Awake()
        {
            base.Awake();
            lens = visual.Find("Lens"); mist = visual.Find("Mist");
            lensLook = lens.GetComponent<MeshRenderer>();
            rings = new Mesh[2];
            ringLook = new MeshRenderer[rings.Length];
            ringVerts = new Vector3[(Around + 1) * 3];
            var uv = new Vector2[ringVerts.Length];
            var tris = new int[Around * 12];
            for (int i = 0; i <= Around; i++) for (int k = 0; k < 3; k++) uv[i * 3 + k] = new Vector2(i / (float)Around, k * 0.5f);
            for (int i = 0, n = 0; i < Around; i++)
                for (int k = 0; k < 2; k++)
                {
                    int a = i * 3 + k;
                    tris[n++] = a; tris[n++] = a + 1; tris[n++] = a + 3;
                    tris[n++] = a + 3; tris[n++] = a + 1; tris[n++] = a + 4;
                }
            for (int r = 0; r < rings.Length; r++)
            {
                rings[r] = new Mesh { name = "Well Ring" };
                rings[r].MarkDynamic();
                rings[r].vertices = ringVerts;
                rings[r].uv = uv;
                rings[r].triangles = tris;
                var normals = new Vector3[ringVerts.Length];
                for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
                rings[r].normals = normals;
                rings[r].bounds = new Bounds(Vector3.zero, new Vector3(14f, 8f, 14f));
                ringLook[r] = PropLook.Child(transform, "Ring", rings[r], ObstacleKit.WellRing);
            }
        }

        protected override void OnSpawned()
        {
            base.OnSpawned();
            transform.rotation = Quaternion.identity;
            swell = stand = standSpeed = 0f;
            armedAt = 0f;
        }

        void OnDestroy() { if (rings != null) foreach (Mesh m in rings) if (m != null) Destroy(m); }

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            BoatController boat = BoatController.Instance;
            if (boat == null) return;
            Vector3 off = boat.transform.position - transform.position; off.y = 0f;
            float d = off.magnitude;
            swell = Mathf.MoveTowards(swell, 0f, dt * 1.5f);
            if (d < Reach && Time.time >= armedAt && !boat.IsDashing && !boat.IsAirborne && GameManager.Instance != null && GameManager.Instance.IsPlaying) Fling(boat, off);

            float breath = 0.5f + 0.5f * Mathf.Sin(Time.time * 1.7f + Seed);
            // It heaves up under whatever it throws, sinks past its rest and quivers to a stop.
            float step = Mathf.Min(dt, 0.04f);
            standSpeed += ((swell > 0.55f ? 1f : 0f) - stand) * 130f * step - standSpeed * 5.5f * step;
            stand += standSpeed * step;
            float h = Mathf.Max(0.2f, Low + 0.2f * breath + High * stand), wide = 1f + 0.03f * breath - 0.07f * stand;
            visual.localRotation = WaveTilt;
            lens.localScale = new Vector3(wide, h, wide);
            if (block == null) block = new MaterialPropertyBlock();
            block.SetFloat(SwellId, Mathf.Clamp01(swell));
            lensLook.SetPropertyBlock(block);
            mist.localScale = new Vector3(1f, 2f + 0.5f * breath + 2.6f * swell, 1f);
            if (transform.position.z < 75f) LayRings();
        }

        void Fling(BoatController boat, Vector3 off)
        {
            armedAt = Time.time + Rest;
            swell = 1f;
            // Off the side it came on; dead centre, the way it was already steering.
            float side = Mathf.Abs(off.x) > 0.25f ? Mathf.Sign(off.x) : boat.Velocity.x < 0f ? -1f : 1f;
            boat.Push(new Vector3(side * Throw, 0f, 0f));
            Vector3 at = transform.position;
            SplashFx.Play(at, 1.3f, 5f, false);
            SplashFx.Spray(boat.transform.position + Vector3.up * 0.2f, new Vector3(side * 6f, 4.5f, SeaEventDirector.Tide * 0.5f), 2.2f, 0.2f, 12);   // the sheet of water that carries it off
            AbilityFx.Motes(at, 14, new Color(0.4f, 1.1f, 1.3f), 2f, 2.6f, 0.34f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.WaveSweep, at, 1f);
            Haptics.Play(Haptics.Kind.Light);
            if (OnThrow != null) OnThrow(side);
        }

        // A smooth curve through b and c.
        static float Curve(float a, float b, float c, float d, float t)
        {
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);
        }

        // Rings of light widen from the dome and fade; they lie on the waves.
        void LayRings()
        {
            Vector3 c = transform.position;
            OceanController ocean = OceanController.Instance;
            for (int r = 0; r < rings.Length; r++)
            {
                float t = Mathf.Repeat(Time.time * 0.38f + Seed + r / (float)rings.Length, 1f);
                float radius = Mathf.Lerp(Reach * 0.9f, Reach * 2f, t), width = (0.5f + 0.5f * swell) * (1f - t) * Mathf.Clamp01(t * 8f);
                for (int k = 0; k < Heights; k++)
                {
                    float a = k / (float)Heights * Mathf.PI * 2f;
                    Vector3 p = new Vector3(c.x + Mathf.Cos(a) * radius, 0f, c.z + Mathf.Sin(a) * radius);
                    ringHeights[k] = (ocean != null ? ocean.GetWaterHeight(p) : 0f) - c.y + 0.12f;
                }
                for (int i = 0; i <= Around; i++)
                {
                    float a = i / (float)Around * Mathf.PI * 2f, q = i / (float)Around * Heights;
                    int k0 = (int)q % Heights;
                    float y = Curve(ringHeights[(k0 + Heights - 1) % Heights], ringHeights[k0], ringHeights[(k0 + 1) % Heights], ringHeights[(k0 + 2) % Heights], q - Mathf.Floor(q));
                    for (int k = 0; k < 3; k++)
                    {
                        float rr = radius + (k - 1) * 0.5f * width;
                        ringVerts[i * 3 + k] = new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr);
                    }
                }
                rings[r].vertices = ringVerts;
            }
        }
    }
}
