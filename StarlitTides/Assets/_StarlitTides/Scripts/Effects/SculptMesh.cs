// SculptMesh: builds smooth organic meshes in code (bodies, fins, membranes, columns of vapour, old ice).
//
// Everything is a grid of vertices from a function of (u, v), wound so it faces outward. Vertex colours carry
// which part moves how (StarlitSwim.hlsl: r wing, g wave or arm, b glow, a phase); uvs run round the body and along it.

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlitTides
{
    public class SculptMesh
    {
        public readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> tris = new List<int>();

        void Add(Vector3 p, float glow, Vector2 uv) { verts.Add(p); colors.Add(new Color(0f, 0f, glow, 0f)); uvs.Add(uv); }

        /// <summary>Vertices so far: where the next part begins (Mask).</summary>
        public int Count { get { return verts.Count; } }

        /// <summary>Marks every vertex from number 'from' on as part of a wing and/or of the moving body or an arm, 0..1 each.</summary>
        public void Mask(int from, Func<Vector3, Vector2, Vector2> wingAndWave)
        {
            for (int i = from; i < verts.Count; i++)
            {
                Vector2 w = wingAndWave(verts[i], uvs[i]);
                Color c = colors[i];
                colors[i] = new Color(w.x, w.y, c.b, c.a);
            }
        }

        /// <summary>Where in its beat the mesh is (from vertex number 'from' on), 0..1.</summary>
        public void Phase(float phase, int from = 0) { for (int i = from; i < colors.Count; i++) { Color c = colors[i]; c.a = phase; colors[i] = c; } }

        /// <summary>A (nu x nv) grid of vertices from f(u, v), both 0..1, facing away from 'centre'.</summary>
        public void Grid(int nu, int nv, Func<float, float, Vector3> f, Vector3 centre, Func<float, float, float> glow = null, Func<float, float, Vector2> uv = null)
        {
            int start = verts.Count, firstTri = tris.Count;
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++)
                {
                    float u = i / (float)nu, v = j / (float)nv;
                    Add(f(u, v), glow != null ? glow(u, v) : 0f, uv != null ? uv(u, v) : new Vector2(u, v));
                }
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int a = start + j * (nu + 1) + i, b = a + 1, c = a + nu + 1, d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            FaceAwayFrom(firstTri, centre);
        }

        void FaceAwayFrom(int firstTri, Vector3 centre)
        {
            int good = 0, bad = 0;
            for (int i = firstTri; i < tris.Count; i += 3)
            {
                Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - centre) >= 0f) good++; else bad++;
            }
            if (bad <= good) return;
            for (int i = firstTri; i < tris.Count; i += 3) { int t = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = t; }
        }

        /// <summary>A body swept along a curve that lies in one plane ('side' is that plane's normal, so it never twists).
        /// radius gives (half width, half height) along t, 0 at its tail to 1 at its snout.</summary>
        public void Sweep(int seg, int sides, Vector3 side, Func<float, Vector3> spine, Func<float, Vector2> radius, Func<float, float> glow = null)
        {
            int start = verts.Count;
            var mids = new Vector3[seg + 1];
            for (int i = 0; i <= seg; i++)
            {
                float t = i / (float)seg;
                Vector3 c = spine(t), along = (spine(Mathf.Min(1f, t + 0.004f)) - spine(Mathf.Max(0f, t - 0.004f))).normalized;
                Vector3 up = Vector3.Cross(along, side).normalized;
                Vector2 r = radius(t);
                mids[i] = c;
                for (int k = 0; k <= sides; k++)
                {
                    float a = k / (float)sides * Mathf.PI * 2f;
                    Add(c + side * (Mathf.Cos(a) * r.x) + up * (Mathf.Sin(a) * r.y), glow != null ? glow(t) : 1f, new Vector2(k / (float)sides, t));
                }
            }
            for (int i = 0; i < seg; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a = start + i * (sides + 1) + k, b = a + 1, c = a + sides + 1, d = c + 1;
                    Vector3 mid = (mids[i] + mids[i + 1]) * 0.5f;
                    Outward(a, c, b, mid);
                    Outward(b, c, d, mid);
                }
        }

        void Outward(int a, int b, int c, Vector3 from)
        {
            Vector3 p = verts[a], q = verts[b], r = verts[c];
            bool ok = Vector3.Dot(Vector3.Cross(q - p, r - p), (p + q + r) / 3f - from) >= 0f;
            tris.Add(a); tris.Add(ok ? b : c); tris.Add(ok ? c : b);
        }

        /// <summary>A thin sheet with two faces from f(u along, v across).</summary>
        public void Sheet(int nu, int nv, Func<float, float, Vector3> f, float thick, float glow = 0f)
        {
            Vector3 c = f(0.5f, 0.5f), n = Vector3.Cross(f(0.6f, 0.5f) - c, f(0.5f, 0.6f) - c).normalized;
            for (int s = -1; s <= 1; s += 2)
            {
                float side = s;
                Grid(nu, nv, (u, v) => f(u, v) + n * (side * thick * (1f - u * 0.8f)), c - n * (side * 50f), (u, v) => glow, (u, v) => new Vector2(0.5f + 0.5f * u, v));
            }
        }

        /// <summary>Pushes every vertex by smooth 3D noise: cones and sweeps become weathered rock or ice without opening seams.</summary>
        public void Roughen(float amount, float freq, float seed)
        {
            float N(Vector3 p, float o)
            {
                return Mathf.PerlinNoise(p.x * freq + o + p.y * 0.37f * freq, p.z * freq + o * 1.7f + p.y * 0.71f * freq)
                     + Mathf.PerlinNoise(p.y * freq + o * 2.3f, p.x * freq * 0.6f - p.z * freq * 0.8f + o) - 1f;
            }
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 p = verts[i], q = p * 2.7f;
                Vector3 d = new Vector3(N(p, seed + 11f), N(p, seed + 47f) * 0.6f, N(p, seed + 83f));
                d += 0.35f * new Vector3(N(q, seed + 5f), N(q, seed + 29f) * 0.6f, N(q, seed + 61f));
                verts[i] = p + d * amount;
            }
        }

        /// <summary>A fin, sail or other membrane: f(across, along) with along = 0 at its root.</summary>
        public static Mesh Membrane(string name, int across, int along, Func<float, float, Vector3> f, Func<Vector3, Vector2, Vector2> wingAndWave = null)
        {
            var m = new SculptMesh();
            m.Grid(across, along, f, Vector3.one * 1000f, (u, v) => 1f);
            if (wingAndWave != null) m.Mask(0, wingAndWave);
            return m.ToMesh(name);
        }

        /// <summary>An upright open tube for vapour, 1 m high from y = 0 (scale it to the height you want).</summary>
        public static Mesh Column(string name, int rings, int sides, Func<float, float> radius, Func<float, Vector2> drift = null)
        {
            var m = new SculptMesh();
            m.Grid(sides, rings, (u, v) =>
            {
                float a = u * Mathf.PI * 2f, r = radius(v);
                Vector2 off = drift != null ? drift(v) : Vector2.zero;
                return new Vector3(off.x + Mathf.Cos(a) * r, v, off.y + Mathf.Sin(a) * r);
            }, new Vector3(0f, 0.5f, 0f));
            return m.ToMesh(name);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            SmoothSeams(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        // Where a grid closes on itself it has two vertices in one place: average their normals.
        static void SmoothSeams(Mesh mesh)
        {
            Vector3[] v = mesh.vertices, n = mesh.normals;
            var groups = new Dictionary<Vector3Int, List<int>>();
            for (int i = 0; i < v.Length; i++)
            {
                Vector3Int key = Vector3Int.RoundToInt(v[i] * 2000f);
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<int>();
                list.Add(i);
            }
            var result = (Vector3[])n.Clone();
            foreach (var list in groups.Values)
            {
                if (list.Count < 2) continue;
                foreach (int i in list)
                {
                    Vector3 sum = Vector3.zero;
                    foreach (int j in list) if (Vector3.Dot(n[i], n[j]) > 0.2f) sum += n[j];
                    if (sum.sqrMagnitude > 1e-8f) result[i] = sum.normalized;
                }
            }
            mesh.normals = result;
        }
    }
}
