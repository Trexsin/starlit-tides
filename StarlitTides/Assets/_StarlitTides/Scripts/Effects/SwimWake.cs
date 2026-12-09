// SwimWake: the wake of a big animal swimming at the surface (orcas, whales, dolphins, the bosses).
//
// What a swimmer leaves on the sea, after photographs and the physics of it:
//   - the back and dorsal fin cut the surface and push a narrow V of water out each side (the Kelvin angle),
//     which settles and fades behind it
//   - the water streams past an animal that holds its place against the tide, so its wake lies along the
//     current, not behind it on the screen
//   - each fluke beat sheds a vortex that smooths and stirs the water in a patch behind the tail (a
//     "flukeprint"): the wake swells and thins in time with the beat, a patch every stroke
//   - nothing at all when it swims deep (a body under about two radii leaves no mark) or is in the air
//   - a light spray off the head when it is fast and right at the surface
//
// It reuses the boat's wake sheet and shader (StarlitWake), scaled to the animal. It works from the object's own
// movement, so it needs nothing from the creature: add it, tell it the body length.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class SwimWake : MonoBehaviour
    {
        public float length = 6f;

        struct Station { public Vector3 pos, across; public float born, dist, spread, power; }
        readonly List<Station> stations = new List<Station>();

        const int Across = 5;
        static Material shared;
        static readonly List<SwimWake> all = new List<SwimWake>();
        Mesh mesh;
        GameObject sheet;
        MeshRenderer sheetRenderer;
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<Vector2> uv0 = new List<Vector2>(), uv1 = new List<Vector2>();
        readonly List<int> tris = new List<int>();

        Vector3 lastPos;
        bool hasLast, broken = true;
        float travelled, totalDistance, beat, nextSpray, lastTurn;

        float Radius { get { return length * 0.14f; } }
        float Life { get { return 1.5f + length * 0.12f; } }
        float Spacing { get { return Mathf.Clamp(length * 0.12f, 0.6f, 1.6f); } }

        public void Setup(float bodyLength) { length = Mathf.Max(1f, bodyLength); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { shared = null; all.Clear(); }

        void OnEnable()
        {
            hasLast = false; broken = true;
            stations.Clear();
            if (!all.Contains(this)) all.Add(this);
        }

        void OnDisable()
        {
            all.Remove(this);
            if (sheetRenderer != null) sheetRenderer.enabled = false;
        }

        void OnDestroy()
        {
            all.Remove(this);
            if (mesh != null) Destroy(mesh);
            if (sheet != null) Destroy(sheet);
        }

        static Material GetMaterial()
        {
            if (shared != null) return shared;
            BoatSplash boat = FindFirstObjectByType<BoatSplash>();
            MeshRenderer r = boat != null ? boat.GetComponent<MeshRenderer>() : null;
            Shader shader = Shader.Find("StarlitTides/Wake");
            Material source = r != null && r.sharedMaterial != null ? r.sharedMaterial : (shader != null ? new Material(shader) : null);
            if (source == null) return null;
            shared = new Material(source) { name = "Swim Wake" };
            shared.SetColor("_FoamColor", new Color(0.8f, 0.92f, 1f, 1f));
            shared.SetColor("_GlowColor", new Color(0.1f, 0.6f, 1.1f, 1f));
            shared.SetColor("_SparkleColor", new Color(1.1f, 1.3f, 1.5f, 1f));
            return shared;
        }

        void EnsureSheet()
        {
            if (sheet != null) return;
            Material m = GetMaterial();
            if (m == null) return;
            sheet = new GameObject("Swim Wake");
            sheet.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            mesh = new Mesh { name = "Swim Wake" };
            mesh.MarkDynamic();
            sheet.AddComponent<MeshFilter>().sharedMesh = mesh;
            sheetRenderer = sheet.AddComponent<MeshRenderer>();
            sheetRenderer.sharedMaterial = m;
            sheetRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sheetRenderer.receiveShadows = false;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime, now = Time.time;
            if (dt <= 0f) return;
            OceanController ocean = OceanController.Instance;
            GameManager game = GameManager.Instance;
            bool playing = game == null || game.State != GameState.GameOver;
            Vector3 pos = transform.position;
            float tide = ocean != null ? ocean.tideSpeed : 6f;
            Vector3 waterVel = new Vector3(0f, 0f, -tide);

            Vector3 v = hasLast ? (pos - lastPos) / dt : Vector3.zero;
            if (hasLast && (pos - lastPos).sqrMagnitude > 900f) { hasLast = false; v = Vector3.zero; broken = true; }
            lastPos = pos;
            bool moved = hasLast;
            hasLast = true;

            // How much of the body is at the surface: full when it floats at the top, none below two radii or in the air.
            float surface = ocean != null ? ocean.GetWaterHeight(pos) : 0f;
            float under = surface - pos.y;   // + = centre below the surface
            float r = Radius;
            float at = under < -r * 0.6f ? 0f : 1f - Mathf.SmoothStep(r * 0.4f, r * 3.2f, under);

            Vector3 through = new Vector3(v.x, 0f, v.z - waterVel.z);
            float speed = through.magnitude;
            bool laying = playing && moved && at > 0.05f && speed > 1.5f;

            if (laying)
            {
                Vector3 fwd = transform.forward; fwd.y = 0f;
                fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : through / speed;
                Vector3 across = new Vector3(fwd.z, 0f, -fwd.x);
                float spread = speed * Mathf.Tan(19.47f * Mathf.Deg2Rad);
                Vector3 bow = pos + fwd * (length * 0.3f);
                beat += Mathf.Clamp(0.8f * speed / length, 0.4f, 1.7f) * 2f * Mathf.PI * dt;   // the flukes' stroke
                float fast = Mathf.Clamp01(speed / 14f);

                travelled += speed * dt;
                int guard = 0;
                while (travelled >= Spacing && guard++ < 12)
                {
                    travelled -= Spacing;
                    totalDistance += Spacing;
                    float back = travelled / speed;
                    // A patch of stirred water for each stroke: the wake swells and thins with the beat.
                    float stroke = 0.72f + 0.28f * Mathf.Cos(beat - back * 4f);
                    stations.Add(new Station
                    {
                        pos = bow + (waterVel - new Vector3(v.x, 0f, v.z)) * back, across = across, born = now - back,
                        dist = totalDistance, spread = spread, power = broken ? 0f : Mathf.Clamp01((0.55f + 0.45f * fast) * (0.35f + 0.65f * at) * stroke * 1.2f),
                    });
                    broken = false;
                }
                Throw(pos, fwd, across, speed, at, surface, now);
            }
            else if (!broken)
            {
                travelled = 0f;
                broken = true;
                if (stations.Count > 0) { Station last = stations[stations.Count - 1]; last.power = 0f; stations[stations.Count - 1] = last; }
            }

            Age(dt, now);
            if (stations.Count < 2) { if (sheetRenderer != null) sheetRenderer.enabled = false; return; }
            EnsureSheet();
            if (mesh == null) return;
            sheetRenderer.enabled = true;
            BuildMesh(now, ocean);
        }

        // Water thrown off the animal: a bow wave peeling off both sides of the head, spray off the back and fin when it
        // is right at the top, and a boil of white water at the tail with every stroke.
        void Throw(Vector3 pos, Vector3 fwd, Vector3 across, float speed, float at, float surface, float now)
        {
            // Spray needs the back out of the water: the centre within about a radius of the surface (a whale cruising
            // three metres down still leaves a faint slick on the sheet, but throws nothing).
            float under = surface - pos.y;
            at *= 1f - Mathf.SmoothStep(Radius * 0.5f, Radius * 1.2f, under);
            float size = Mathf.Clamp(length * 0.045f, 0.2f, 0.55f);
            if (at > 0.12f && now >= nextSpray)
            {
                nextSpray = now + Mathf.Lerp(0.16f, 0.05f, Mathf.Clamp01(speed / 18f));
                int n = Mathf.RoundToInt(Mathf.Lerp(3f, 11f, Mathf.Clamp01(speed / 16f)) * (0.4f + 0.6f * at));
                foreach (float side in new[] { -1f, 1f })
                {
                    // Splatter: a second, flatter fan of fine drops thrown wide of the bow.
                    Vector3 wide = pos + fwd * (length * 0.2f) + across * (side * Radius * 1.1f); wide.y = surface + 0.05f;
                    SplashFx.Spray(wide, across * (side * 4.2f) + Vector3.up * 1.8f, 1.2f, size * 0.55f, Mathf.Max(1, n / 2));
                    Vector3 bow = pos + fwd * (length * 0.34f) + across * (side * Radius * 0.7f);
                    bow.y = surface + 0.05f;
                    SplashFx.Spray(bow, across * (side * Mathf.Lerp(1.6f, 3.4f, Mathf.Clamp01(speed / 16f))) + Vector3.up * Mathf.Lerp(1.6f, 3.4f, Mathf.Clamp01(speed / 16f)) + fwd * (speed * 0.15f),
                                   0.7f, size, n);
                }
                if (at > 0.55f)
                {
                    // The back and fin cutting the surface throw a thin sheet up behind them.
                    Vector3 fin = pos - fwd * (length * 0.05f); fin.y = surface + 0.05f;
                    SplashFx.Spray(fin, Vector3.up * 2.4f - fwd * (speed * 0.12f), 0.9f, size * 0.8f, Mathf.Max(1, n / 2));
                }
            }
            // The tail: a boil of white water as each stroke comes round.
            float turn = beat / (2f * Mathf.PI);
            if (Mathf.Floor(turn) > Mathf.Floor(lastTurn) && at > 0.2f)
            {
                Vector3 tail = pos - fwd * (length * 0.44f); tail.y = surface + 0.05f;
                SplashFx.Spray(tail, Vector3.up * 2.6f, 1.1f, size * 1.1f, Mathf.RoundToInt(9f + 9f * at));
                if (OceanController.Instance != null)
                    OceanController.Instance.AddRipple(tail, 0.8f + length * 0.12f, 0.25f + length * 0.04f, 1.2f + length * 0.08f);
            }
            lastTurn = turn;
        }

        void Age(float dt, float now)
        {
            int dead = 0;
            Vector3 drift = new Vector3(0f, 0f, OceanController.Instance != null ? -OceanController.Instance.tideSpeed : -6f) * dt;
            float life = Life;
            for (int i = 0; i < stations.Count; i++)
            {
                Station p = stations[i];
                if (now - p.born > life) { dead = i + 1; continue; }
                p.pos += drift;
                stations[i] = p;
            }
            if (dead > 0) stations.RemoveRange(0, Mathf.Min(dead, stations.Count));
        }

        void BuildMesh(float now, OceanController ocean)
        {
            verts.Clear(); colors.Clear(); uv0.Clear(); uv1.Clear(); tris.Clear();
            float life = Life, half = Radius * 0.7f, maxSpread = Radius * 2.2f + 0.6f;
            int count = stations.Count;
            for (int i = 0; i < count; i++)
            {
                Station p = stations[i];
                float age = Mathf.Max(0f, now - p.born);
                float w = half + maxSpread * (1f - Mathf.Exp(-age * p.spread / maxSpread));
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
                float newest = Mathf.Clamp01((count - 1 - i) / 3f);
                float a = p.power * Mathf.Lerp(0.25f, 1f, newest);
                Color col = new Color(1f, 1f, 1f, a);
                for (int k = 0; k < Across; k++)
                {
                    float u = k / (Across - 1f) * 2f - 1f;
                    Vector3 q = p.pos + side * (u * w);
                    q.y = (ocean != null ? ocean.GetWaterHeight(q) : 0f) + 0.07f;
                    verts.Add(q); colors.Add(col);
                    uv0.Add(new Vector2(p.dist, u));
                    uv1.Add(new Vector2(age / life, w));
                }
            }
            for (int i = 0; i < count - 1; i++)
            {
                if (stations[i].power <= 0f && stations[i + 1].power <= 0f) continue;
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
            mesh.bounds = new Bounds(transform.position, new Vector3(160f, 30f, 160f));
        }
    }
}
