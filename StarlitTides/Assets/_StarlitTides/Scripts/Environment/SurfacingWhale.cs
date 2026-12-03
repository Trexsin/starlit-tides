// SurfacingWhale: a far-off whale that comes up to breathe the way real ones do.
//
// A whale never lies flat on the water. When it breathes it rolls: the head
// and blowhole break the surface first (and it blows), the back arches over
// like the rim of a slowly turning wheel, the dorsal hump shows last and it
// slips under nose-first. After two to four breaths it arches higher, lifts its
// flukes clear of the water and dives, and stays down for a while.
//
// SeaDecor adds this to its whale-spout scenery (a "Back" mesh, head along +Z,
// plus a spout particle system), so it needs no scene rebuild. It moves only
// the body; the root still drifts with the tide and rides the waves.

using UnityEngine;

namespace StarlitTides
{
    public class SurfacingWhale : MonoBehaviour
    {
        [Tooltip("Radius of the arc the back rolls along (m). Bigger = a flatter roll.")]
        public float rollRadius = 10f;
        [Tooltip("Pitch at the start and end of a breath (degrees): head up coming in, head down going under.")]
        public float rollAngle = 30f;
        [Tooltip("Seconds for one breath (head up, over, under).")]
        public Vector2 rollTime = new Vector2(4f, 5f);
        [Tooltip("Seconds under water between breaths.")]
        public Vector2 breathGap = new Vector2(2.5f, 5f);
        [Tooltip("Breaths before a deep dive.")]
        public Vector2Int breaths = new Vector2Int(2, 4);
        [Tooltip("Seconds for the fluke-up dive.")]
        public float diveTime = 6f;
        [Tooltip("Seconds down after a deep dive.")]
        public Vector2 downTime = new Vector2(9f, 16f);

        // The back mesh is 14 m long (head at +7, tail at -7) and 1.4 m tall.
        const float HalfLength = 7f;
        const float HalfHeight = 0.7f;
        // Body height at the top of a breath. The root floats 0.35 m under the surface,
        // so only ~0.2 m of the back (and the dorsal hump) shows: a whale breathing
        // barely breaks the surface; most of it stays under.
        const float Crest = -0.15f;

        enum Step { Down, Roll, Dive }

        Transform body;
        ParticleSystem spout;
        Step step;
        float timer, duration;
        int breathsLeft;
        bool blown;
        float along;   // how far it has swum along its heading since it was spawned

        static Mesh flukeMesh;

        public void Setup(Transform back, ParticleSystem blow)
        {
            body = back;
            spout = blow;
            if (body == null) return;
            Renderer skin = body.GetComponent<Renderer>();
            if (skin != null && body.Find("Flukes") == null)
            {
                // Flukes on a short tail stock, flat like the body (they only show on a deep dive).
                var flukes = new GameObject("Flukes");
                flukes.transform.SetParent(body, false);
                flukes.transform.localPosition = new Vector3(0f, 0.05f, -HalfLength + 0.9f);
                flukes.AddComponent<MeshFilter>().sharedMesh = FlukeMesh();
                var r = flukes.AddComponent<MeshRenderer>();
                r.sharedMaterial = skin.sharedMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>Starts a fresh cycle (called when the scenery comes out of the pool).</summary>
        public void Restart()
        {
            along = 0f;
            breathsLeft = Random.Range(breaths.x, breaths.y + 1);
            // Start somewhere in the cycle, so whales out at sea don't breathe in step.
            GoDown(Random.Range(0.3f, breathGap.y + 2f));
        }

        void GoDown(float seconds)
        {
            step = Step.Down;
            timer = 0f;
            duration = seconds;
            if (body != null) body.gameObject.SetActive(false);
        }

        void Update()
        {
            if (body == null) return;
            timer += Time.deltaTime;

            switch (step)
            {
                case Step.Down:
                    if (timer < duration) return;
                    timer = 0f;
                    blown = false;
                    body.gameObject.SetActive(true);
                    if (breathsLeft <= 1) { step = Step.Dive; duration = diveTime; }
                    else { step = Step.Roll; duration = Random.Range(rollTime.x, rollTime.y); }
                    break;

                case Step.Roll:
                    if (timer >= duration)
                    {
                        breathsLeft--;
                        along += 2f * rollRadius * Mathf.Sin(rollAngle * Mathf.Deg2Rad);
                        GoDown(Random.Range(breathGap.x, breathGap.y));
                        return;
                    }
                    break;

                case Step.Dive:
                    if (timer >= duration)
                    {
                        along = 0f;
                        breathsLeft = Random.Range(breaths.x, breaths.y + 1);
                        GoDown(Random.Range(downTime.x, downTime.y));
                        return;
                    }
                    break;
            }

            float s = Mathf.Clamp01(timer / duration);
            Vector3 position;
            float pitch;
            if (step == Step.Roll) Roll(s, out position, out pitch);
            else Dive(s, out position, out pitch);
            position.z += along;
            body.localPosition = position;
            body.localRotation = Quaternion.Euler(pitch, 0f, 0f);   // + = nose down

            // The blow: right after the blowhole clears the water.
            if (!blown && s > (step == Step.Roll ? 0.3f : 0.15f))
            {
                blown = true;
                if (spout != null)
                {
                    spout.transform.position = body.TransformPoint(new Vector3(0f, HalfHeight * 0.85f, HalfLength * 0.32f));
                    spout.Play(true);
                }
            }
        }

        // A breath: the body rides over the top of a big wheel, pitched along the rim,
        // and sinks a little more at both ends so it comes from and goes to below the surface.
        void Roll(float s, out Vector3 position, out float pitch)
        {
            float theta = Mathf.Lerp(-rollAngle, rollAngle, s);
            float rad = theta * Mathf.Deg2Rad;
            float sink = 2.6f * Mathf.Pow(1f - Mathf.Sin(s * Mathf.PI), 1.5f);
            position = new Vector3(0f, Crest - rollRadius * (1f - Mathf.Cos(rad)) - sink, rollRadius * Mathf.Sin(rad));
            pitch = theta;
        }

        // A deep dive: the first half of a breath, then the back arches high, the body
        // tips nose-down around a point near the tail, the flukes rise out of the water
        // and slide straight down after the body.
        void Dive(float s, out Vector3 position, out float pitch)
        {
            const float rollPart = 0.3f;
            if (s < rollPart)
            {
                Roll(Mathf.Lerp(0f, 0.5f, s / rollPart), out position, out pitch);
                return;
            }
            float u = (s - rollPart) / (1f - rollPart);
            float eased = u * u * (3f - 2f * u);
            pitch = Mathf.Lerp(0f, 86f, eased);
            // Pivot 3 m behind the middle (over the tail stock): it barely moves forward and sinks
            // slowly at first, then fast, so the tail and flukes lift and then follow it down.
            const float pivotZ = -3f;
            Vector3 pivot = new Vector3(0f, Crest - 7.5f * u * u * u, pivotZ + 2.5f * u);
            Quaternion r = Quaternion.Euler(pitch, 0f, 0f);
            position = pivot - r * new Vector3(0f, 0f, pivotZ);
        }

        // Humpback flukes: ~5.4 m span, swept back, notched in the middle, 0.14 m thick.
        static Mesh FlukeMesh()
        {
            if (flukeMesh != null) return flukeMesh;
            Vector2[] outline =
            {
                new Vector2(-0.35f, 1.4f), new Vector2(0.35f, 1.4f), new Vector2(0.3f, 0.3f), new Vector2(1.4f, -0.5f),
                new Vector2(2.7f, -1.5f), new Vector2(2.3f, -1.95f), new Vector2(0.9f, -1.65f), new Vector2(0f, -1.45f),
                new Vector2(-0.9f, -1.65f), new Vector2(-2.3f, -1.95f), new Vector2(-2.7f, -1.5f), new Vector2(-1.4f, -0.5f),
                new Vector2(-0.3f, 0.3f),
            };
            Vector2 centre = new Vector2(0f, -0.5f);
            const float half = 0.07f;
            var verts = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            int n = outline.Length;
            // Top and bottom: fans from the middle (the outline is star-shaped around it).
            for (int side = 0; side < 2; side++)
            {
                float y = side == 0 ? half : -half;
                int c = verts.Count;
                verts.Add(new Vector3(centre.x, y, centre.y));
                for (int i = 0; i < n; i++) verts.Add(new Vector3(outline[i].x, y, outline[i].y));
                for (int i = 0; i < n; i++)
                {
                    int a = c + 1 + i, b = c + 1 + (i + 1) % n;
                    if (side == 0) { tris.Add(c); tris.Add(a); tris.Add(b); }
                    else { tris.Add(c); tris.Add(b); tris.Add(a); }
                }
            }
            // The rim.
            for (int i = 0; i < n; i++)
            {
                Vector2 p = outline[i], q = outline[(i + 1) % n];
                int v = verts.Count;
                verts.Add(new Vector3(p.x, half, p.y)); verts.Add(new Vector3(q.x, half, q.y));
                verts.Add(new Vector3(q.x, -half, q.y)); verts.Add(new Vector3(p.x, -half, p.y));
                tris.Add(v); tris.Add(v + 2); tris.Add(v + 1);
                tris.Add(v); tris.Add(v + 3); tris.Add(v + 2);
            }
            flukeMesh = new Mesh { name = "WhaleFlukes" };
            flukeMesh.SetVertices(verts);
            flukeMesh.SetTriangles(tris, 0);
            flukeMesh.RecalculateNormals();
            flukeMesh.RecalculateBounds();
            return flukeMesh;
        }
    }
}
