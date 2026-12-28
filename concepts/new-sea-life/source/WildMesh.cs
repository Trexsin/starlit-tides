using System.Collections.Generic; using UnityEngine; using UnityEngine.Rendering;
namespace StarlitTides {
        public class WildMesh
        {
            public readonly List<Vector3> verts = new List<Vector3>();
            public readonly List<Color> colors = new List<Color>();
            public readonly List<Vector2> uvs = new List<Vector2>();
            public readonly List<int> tris = new List<int>();

            public int Add(Vector3 p, Color c, Vector2 uv)
            {
                verts.Add(p); colors.Add(c); uvs.Add(uv);
                return verts.Count - 1;
            }

            // Makes every triangle added since 'firstTri' face away from 'centre'.
            public void Orient(int firstTri, Vector3 centre)
            {
                int good = 0, bad = 0;
                for (int i = firstTri; i < tris.Count; i += 3)
                {
                    Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
                    float d = Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - centre);
                    if (d >= 0f) good++; else bad++;
                }
                if (bad <= good) return;
                for (int i = firstTri; i < tris.Count; i += 3)
                {
                    int t = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = t;
                }
            }

            // A (nu x nv) grid of vertices from f(u, v), u and v in 0..1.
            public void Grid(int nu, int nv, System.Func<float, float, (Vector3 p, Color c, Vector2 uv)> f, Vector3 centre)
            {
                int start = verts.Count, firstTri = tris.Count;
                for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++)
                {
                    var v = f(i / (float)nu, j / (float)nv);
                    Add(v.p, v.c, v.uv);
                }
                for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int a = start + j * (nu + 1) + i, b = a + 1, c = a + nu + 1, d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
                Orient(firstTri, centre);
            }

            // A smooth ellipsoid (optionally only part of it), rotated and placed.
            public void Ellipsoid(Vector3 centre, Vector3 radii, Quaternion rotation, int rings, int sides,
                                  System.Func<Vector3, Color> color, float latFrom = -90f, float latTo = 90f,
                                  System.Func<Vector3, Vector2> uv = null)
            {
                Grid(sides, rings, (u, v) =>
                {
                    float lat = Mathf.Lerp(latFrom, latTo, v) * Mathf.Deg2Rad;
                    float lon = u * Mathf.PI * 2f;
                    Vector3 local = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon) * radii.x, Mathf.Sin(lat) * radii.y, Mathf.Cos(lat) * Mathf.Sin(lon) * radii.z);
                    Vector3 p = centre + rotation * local;
                    Vector2 t = uv != null ? uv(p) : new Vector2(u, v);
                    return (p, color(p), t);
                }, centre);
            }

            // A thin fin: a triangle (rootA, rootB, tip) given some thickness.
            public void Fin(Vector3 rootA, Vector3 rootB, Vector3 tip, Vector3 thicknessAxis, float thickness, System.Func<Vector3, Color> color, Vector2 uv)
            {
                int firstTri = tris.Count;
                Vector3 off = thicknessAxis.normalized * thickness * 0.5f;
                Vector3[] p = { rootA + off, rootB + off, tip + off * 0.2f, rootA - off, rootB - off, tip - off * 0.2f };
                int[] idx = new int[6];
                for (int i = 0; i < 6; i++) idx[i] = Add(p[i], color(p[i]), uv);
                int[] faces = { 0, 1, 2, 3, 5, 4, 0, 3, 1, 1, 3, 4, 1, 4, 2, 2, 4, 5, 2, 5, 0, 0, 5, 3 };
                foreach (int f in faces) tris.Add(idx[f]);
                // Orient each face on its own (a fin is too thin for one centre).
                Vector3 centre = (rootA + rootB + tip) / 3f;
                for (int i = firstTri; i < tris.Count; i += 3)
                {
                    Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
                    if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - centre) < 0f)
                    { int t = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = t; }
                }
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
                // Room for the fin and tail animation done in the shader.
                Bounds b = mesh.bounds; b.Expand(1.2f); mesh.bounds = b;
                return mesh;
            }

            // Grid seams (where a loop closes) have duplicate vertices with different
            // normals; average them when they point roughly the same way.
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
