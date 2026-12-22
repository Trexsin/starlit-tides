// FishSchools: schools of small glowing fish swimming under the sea around the lane.
//
// Each school is a little flock (boids): every fish steers toward the school's
// middle (cohesion), turns with its neighbours (alignment) and keeps a body
// length from them (separation), while the school itself wanders on a slow,
// curving course. They swim in the water, so the tide carries them past.
//
// Fish react the way real ones do:
//   - the boat coming close makes them bolt away from it in a "flash
//     expansion", and their bioluminescence flares (plankton and photophores
//     light up when disturbed);
//   - now and then one leaps clear of the water on a real ballistic arc,
//     splashing out and back in (SplashFx);
//   - the tail beats faster the faster they swim (about 1.4 x speed / length
//     beats a second), and the body wave grows with speed.
//
// Drawn with one instanced draw (Resources/StarlitFish.shader), no GameObjects
// per fish. Added at runtime by RunSystems.

using UnityEngine;

namespace StarlitTides
{
    public class FishSchools : MonoBehaviour
    {
        public static FishSchools Instance { get; private set; }

        const int MaxFish = 128;
        const int MaxSchools = 8;
        const float Gravity = 9.81f;

        struct Fish
        {
            public Vector3 position;
            public Vector3 velocity;      // through the water (the tide is added on top)
            public Quaternion rotation;
            public float length;
            public float phase;           // tail beat
            public float glow;            // startle flash, fades
            public float seed;
            public bool airborne;
            public int school;            // index of its school (-1 = gone)
        }

        struct School
        {
            public bool alive;
            public Vector3 centre;
            public float heading;         // radians, through the water
            public float speed;
            public float depth;           // how far under the surface it swims
            public int first, count;      // its fish in the array
            public float wander;
            public float nextLeap;
            public float startled;        // seconds of panic left
        }

        readonly Fish[] fish = new Fish[MaxFish];
        readonly School[] schools = new School[MaxSchools];
        readonly Matrix4x4[] matrices = new Matrix4x4[MaxFish];
        readonly Vector4[] data = new Vector4[MaxFish];
        int fishCount;

        Mesh mesh;
        Material material;
        MaterialPropertyBlock block;
        bool started;

        void OnEnable() { Instance = this; }
        void OnDisable() { if (Instance == this) Instance = null; }

        void Start()
        {
            Shader shader = Resources.Load<Shader>("StarlitFish");
            if (shader == null || !shader.isSupported) { enabled = false; return; }
            material = new Material(shader) { enableInstancing = true, name = "Fish (runtime)" };
            mesh = BuildFishMesh();
            block = new MaterialPropertyBlock();
            block.SetVectorArray("_FishData", data);
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
            if (mesh != null) Destroy(mesh);
        }

        static float Tide { get { return OceanController.Instance != null ? OceanController.Instance.tideSpeed : 0f; } }
        static float SeaLevel { get { return OceanController.Instance != null ? OceanController.Instance.transform.position.y : 0f; } }

        Vector3 Anchor
        {
            get
            {
                if (BoatController.Instance != null) return BoatController.Instance.transform.position;
                return Vector3.zero;
            }
        }

        int TargetSchools { get { return Shader.IsKeywordEnabled("STARLIT_QUALITY_LOW") ? 3 : 6; } }

        void Update()
        {
            if (material == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Vector3 anchor = Anchor;

            if (!started)
            {
                started = true;
                for (int i = 0; i < TargetSchools; i++) SpawnSchool(anchor, true);
            }

            // Recycle schools the tide has carried behind the boat, and fill up to the target.
            int alive = 0;
            for (int s = 0; s < MaxSchools; s++)
            {
                if (!schools[s].alive) continue;
                Vector3 c = schools[s].centre;
                if (c.z < anchor.z - 28f || c.z > anchor.z + 140f || Mathf.Abs(c.x - anchor.x) > 75f) KillSchool(s);
                else alive++;
            }
            if (alive < TargetSchools) SpawnSchool(anchor, false);

            for (int s = 0; s < MaxSchools; s++)
                if (schools[s].alive) StepSchool(s, dt, anchor);

            Draw(anchor);
        }

        // ------------------------------------------------------------------ schools

        void SpawnSchool(Vector3 anchor, bool anywhere)
        {
            int s = -1;
            for (int i = 0; i < MaxSchools; i++) if (!schools[i].alive) { s = i; break; }
            if (s < 0) return;
            int count = Random.Range(8, 17);
            Compact();
            if (fishCount + count > MaxFish) return;

            School school = new School();
            school.alive = true;
            float side = Random.value < 0.5f ? -1f : 1f;
            school.centre = new Vector3(anchor.x + Random.Range(-40f, 40f), 0f,
                                        anchor.z + (anywhere ? Random.Range(-5f, 95f) : Random.Range(70f, 110f)));
            school.depth = Random.Range(1.15f, 1.7f);
            school.centre.y = SeaLevel - school.depth;
            school.heading = Mathf.Atan2(-side * Random.Range(0.3f, 1f), Random.Range(-1f, 1f));
            school.speed = Random.Range(0.8f, 1.6f);
            school.wander = Random.value * 100f;
            school.nextLeap = Time.time + Random.Range(3f, 12f);
            school.first = fishCount;
            school.count = count;

            float length = Random.Range(0.55f, 0.85f);
            float hue = Random.value;
            Vector3 dir = new Vector3(Mathf.Sin(school.heading), 0f, Mathf.Cos(school.heading));
            for (int i = 0; i < count; i++)
            {
                Fish f = new Fish();
                f.position = school.centre + new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(-0.35f, 0.35f), Random.Range(-1.6f, 1.6f));
                f.velocity = dir * school.speed * Random.Range(0.85f, 1.15f);
                f.rotation = Quaternion.LookRotation(dir);
                f.length = length * Random.Range(0.85f, 1.15f);
                f.phase = Random.value * 10f;
                f.seed = Mathf.Repeat(hue + Random.Range(-0.08f, 0.08f), 1f);
                f.school = s;
                fish[fishCount++] = f;
            }
            schools[s] = school;
        }

        void KillSchool(int s)
        {
            School school = schools[s];
            for (int i = school.first; i < school.first + school.count; i++) fish[i].school = -1;
            schools[s].alive = false;
        }

        // Removes the fish of dead schools and closes the gaps.
        void Compact()
        {
            int write = 0;
            for (int read = 0; read < fishCount; read++)
            {
                if (fish[read].school < 0) continue;
                fish[write++] = fish[read];
            }
            fishCount = write;
            // Re-index each school's range.
            for (int s = 0; s < MaxSchools; s++) { schools[s].count = 0; schools[s].first = 0; }
            for (int i = fishCount - 1; i >= 0; i--)
            {
                int s = fish[i].school;
                schools[s].first = i;
                schools[s].count++;
            }
        }

        void StepSchool(int s, float dt, Vector3 anchor)
        {
            School school = schools[s];
            Vector3 tide = Vector3.back * Tide;
            float t = Time.time;

            // The school wanders on a slow curve, and turns away from the boat when it is near.
            school.heading += (Mathf.PerlinNoise(school.wander, t * 0.12f) - 0.5f) * 1.6f * dt;
            Vector3 toBoat = anchor - school.centre; toBoat.y = 0f;
            float boatDist = toBoat.magnitude;
            if (boatDist < 9f)
            {
                float away = Mathf.Atan2(-toBoat.x, -toBoat.z);
                school.heading = Mathf.LerpAngle(school.heading * Mathf.Rad2Deg, away * Mathf.Rad2Deg, 2.5f * dt) * Mathf.Deg2Rad;
                if (boatDist < 5f && school.startled <= 0f) school.startled = 1.6f;
            }
            school.startled = Mathf.Max(0f, school.startled - dt);
            float cruise = school.speed * (school.startled > 0f ? 2.6f : 1f);
            Vector3 dir = new Vector3(Mathf.Sin(school.heading), 0f, Mathf.Cos(school.heading));
            Vector3 schoolVel = dir * cruise;

            // The centre follows the fish (so a scattered school regroups where it ended up).
            Vector3 mean = Vector3.zero;
            int underwater = 0;
            int end = school.first + school.count;
            for (int i = school.first; i < end; i++)
                if (!fish[i].airborne) { mean += fish[i].position; underwater++; }
            if (underwater > 0) mean /= underwater; else mean = school.centre;
            school.centre = Vector3.Lerp(school.centre + (schoolVel + tide) * dt, mean + (schoolVel + tide) * dt, 0.15f);
            float targetY = SeaLevel - school.depth;

            // A leap now and then, most often while the boat scares them.
            bool leapNow = t >= school.nextLeap && Mathf.Abs(school.centre.x - anchor.x) < 45f
                           && school.centre.z > anchor.z + 4f && school.centre.z < anchor.z + 70f;
            if (school.startled > 0f && Random.value < 0.9f * dt) leapNow = true;
            if (leapNow && school.count > 0)
            {
                school.nextLeap = t + Random.Range(5f, 14f);
                int pick = school.first + Random.Range(0, school.count);
                if (!fish[pick].airborne)
                {
                    Leap(pick, dir);   // decoration only: seen, never heard
                }
            }

            float sea = SeaLevel;
            OceanController ocean = OceanController.Instance;
            for (int i = school.first; i < end; i++)
            {
                Fish f = fish[i];
                if (f.airborne)
                {
                    StepAirborne(ref f, dt, tide, ocean);
                    fish[i] = f;
                    continue;
                }

                // Boids: cohesion, alignment, depth keeping.
                Vector3 acc = (mean - f.position) * 0.9f;
                acc += (schoolVel - f.velocity) * 1.4f;
                acc.y += (targetY - f.position.y) * 2.5f;
                // Separation from the neighbours.
                for (int j = school.first; j < end; j++)
                {
                    if (j == i) continue;
                    Vector3 d = f.position - fish[j].position;
                    float d2 = d.sqrMagnitude;
                    float space = f.length * 1.2f;
                    if (d2 < space * space && d2 > 1e-5f) acc += d / d2 * 0.18f;
                }
                // The boat: bolt away if it comes close, and light up.
                Vector3 fromBoat = f.position - anchor; fromBoat.y = 0f;
                float fd = fromBoat.magnitude;
                if (fd < 4.5f && fd > 0.01f)
                {
                    acc += fromBoat / fd * (16f * (1f - fd / 4.5f));
                    f.glow = Mathf.Max(f.glow, 1f - fd / 6f);
                }
                if (school.startled > 0f) f.glow = Mathf.Max(f.glow, 0.45f);

                f.velocity += acc * dt;
                float maxSpeed = school.startled > 0f ? 4.6f : cruise * 1.6f + 0.4f;
                float speed = f.velocity.magnitude;
                if (speed > maxSpeed) f.velocity *= maxSpeed / speed;
                else if (speed < 0.45f) f.velocity = (speed > 0.01f ? f.velocity / speed : dir) * 0.45f;
                f.position += (f.velocity + tide) * dt;
                if (f.position.y > sea - 0.6f) f.velocity.y = Mathf.Min(f.velocity.y, -1.4f);   // dive back under (leaps are separate)

                Vector3 look = f.velocity;
                look.y = Mathf.Clamp(look.y, -0.35f * look.magnitude, 0.35f * look.magnitude);
                if (look.sqrMagnitude > 1e-4f)
                    f.rotation = Quaternion.Slerp(f.rotation, Quaternion.LookRotation(look), 1f - Mathf.Exp(-7f * dt));
                f.glow = Mathf.Max(0f, f.glow - dt * 0.9f);
                f.phase += Mathf.PI * 2f * (1.1f + 1.4f * f.velocity.magnitude / Mathf.Max(f.length, 0.1f)) * dt;
                fish[i] = f;
            }
            schools[s] = school;
        }

        // Launch from just under the surface, up at 45-65 degrees.
        void Leap(int i, Vector3 dir)
        {
            Fish f = fish[i];
            float launch = Random.Range(4.2f, 5.8f);
            float elevation = Random.Range(45f, 65f) * Mathf.Deg2Rad;
            Vector3 flat = Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * dir;
            f.velocity = flat * (Mathf.Cos(elevation) * launch) + Vector3.up * (Mathf.Sin(elevation) * launch);
            OceanController ocean = OceanController.Instance;
            float water = ocean != null ? ocean.GetWaterHeight(f.position) : SeaLevel;
            f.position.y = water - 0.05f;
            f.airborne = true;
            f.glow = 1f;
            fish[i] = f;
            SplashFx.Play(f.position, 0.22f, launch * 0.6f, false);
        }

        // A real ballistic arc: only gravity (and the tide carrying the scene past).
        void StepAirborne(ref Fish f, float dt, Vector3 tide, OceanController ocean)
        {
            f.velocity.y -= Gravity * dt;
            f.position += (f.velocity + tide) * dt;
            f.rotation = Quaternion.LookRotation(f.velocity.normalized);
            f.phase += Mathf.PI * 2f * 9f * dt;   // thrashing
            float water = ocean != null ? ocean.GetWaterHeight(f.position) : SeaLevel;
            if (f.velocity.y < 0f && f.position.y < water)
            {
                SplashFx.Play(new Vector3(f.position.x, water, f.position.z), 0.32f, -f.velocity.y);
                f.airborne = false;
                f.velocity *= 0.45f;
                f.glow = 1f;
            }
        }

        // ------------------------------------------------------------------ drawing

        void Draw(Vector3 anchor)
        {
            int n = 0;
            for (int i = 0; i < fishCount; i++)
            {
                Fish f = fish[i];
                if (f.school < 0) continue;
                matrices[n] = Matrix4x4.TRS(f.position, f.rotation, Vector3.one * f.length);
                float speed = f.velocity.magnitude;
                data[n] = new Vector4(f.phase, Mathf.Clamp(0.6f + speed * 0.18f, 0.6f, 1.4f) * (f.airborne ? 1.3f : 1f), f.glow, f.seed);
                n++;
            }
            if (n == 0) return;
            block.SetVectorArray("_FishData", data);
            RenderParams rp = new RenderParams(material)
            {
                matProps = block,
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows = false,
                worldBounds = new Bounds(anchor + Vector3.forward * 40f, new Vector3(220f, 40f, 320f)),
                layer = gameObject.layer,
            };
            Graphics.RenderMeshInstanced(rp, mesh, 0, matrices, n);
        }

        // A slim fish 1 unit long, head at +Z: a lofted body (taller than wide), a forked
        // tail and a small dorsal fin. uv.x runs nose (0) to tail tip (1); uv.y = 1 on fins.
        static Mesh BuildFishMesh()
        {
            const int rings = 14, sides = 10;
            const float noseZ = 0.5f, tailBaseZ = -0.3f;
            var verts = new System.Collections.Generic.List<Vector3>();
            var normals = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();

            float maxH = 0f;
            for (int r = 0; r < rings; r++)
            {
                float t = r / (float)(rings - 1);
                float z = Mathf.Lerp(noseZ, tailBaseZ, t);
                float h = 0.24f * Mathf.Pow(t, 0.45f) * Mathf.Pow(1f - t, 0.9f) + 0.014f;
                float w = h * 0.46f;
                maxH = Mathf.Max(maxH, h);
                for (int k = 0; k < sides; k++)
                {
                    float a = k / (float)sides * Mathf.PI * 2f;
                    float cx = Mathf.Cos(a), cy = Mathf.Sin(a);
                    verts.Add(new Vector3(cx * w, cy * h, z));
                    normals.Add(new Vector3(cx / Mathf.Max(w, 0.001f), cy / Mathf.Max(h, 0.001f), (r == 0 ? 2f : 0f)).normalized);
                    uvs.Add(new Vector2(noseZ - z, 0f));
                }
            }
            for (int r = 0; r < rings - 1; r++)
                for (int k = 0; k < sides; k++)
                {
                    int a = r * sides + k, b = r * sides + (k + 1) % sides;
                    int c = a + sides, d = b + sides;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }

            void Fin(Vector3 p0, Vector3 p1, Vector3 p2)
            {
                int i = verts.Count;
                foreach (Vector3 p in new[] { p0, p1, p2 })
                {
                    verts.Add(p);
                    normals.Add(Vector3.right);
                    uvs.Add(new Vector2(noseZ - p.z, 1f));
                }
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }
            // Forked tail.
            Vector3 top = new Vector3(0f, 0.022f, tailBaseZ + 0.01f), bottom = new Vector3(0f, -0.022f, tailBaseZ + 0.01f);
            Vector3 fork = new Vector3(0f, 0f, -0.41f);
            Fin(top, new Vector3(0f, 0.135f, -0.5f), fork);
            Fin(top, fork, bottom);
            Fin(bottom, fork, new Vector3(0f, -0.125f, -0.5f));
            // Dorsal fin.
            Fin(new Vector3(0f, maxH * 0.92f, 0.16f), new Vector3(0f, maxH + 0.075f, 0.03f), new Vector3(0f, maxH * 0.78f, -0.08f));

            Mesh m = new Mesh { name = "Fish" };
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
