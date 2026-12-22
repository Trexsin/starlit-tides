// BoatModel.DryLine: the points of a baked vessel that must stay clear of the waves.
//
// BoatController floats the paper hull with its rim above the highest wave under it. A
// vessel is longer, lower or wider than the paper hull (wings over the water, a dragon's
// coils, a long galleon), so it gets its own dry line, worked out once when it is put on:
//
//   gunwale     every corner of its sea mask (the lid over the hull), kept MaskClear above
//               the waves, so no wave ever washes over the side into the boat
//   overhangs   the lowest point of every part out past the hull that is built well clear
//               of the water (a wing tip, a figurehead), never more than a touch under a crest
//   bodies      the top of every part out past the hull that sits in the water by design (a
//               dragon's coils), kept at or above the waves, so it rides the sea, never
//               under it; parts that hardly rise from the water (weed, fins, the ends of a
//               keel) may wash under, as they would
//
// The clearances are small on purpose: every centimetre of them lifts the boat out of the
// water on a crest, and a vessel that hovers over the troughs looks as wrong as one that
// ships water.
//
// The points are binned on a grid (coarser until there are at most MaxPoints of them),
// so the check costs a few dozen wave samples a frame.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public static partial class BoatModel
    {
        const float MaskClear = 0.03f, OverhangClear = -0.05f, BodyClear = 0f, OverhangAbove = 0.12f, BodyAbove = 0.2f;
        const int MaxPoints = 48;

        /// <summary>The vessel's dry line in the hull's parent frame (metres), with the clearance each point keeps in w.</summary>
        static Vector4[] DryLine(Transform hull, Transform vessel, out float halfLength, out float halfBeam)
        {
            halfLength = halfBeam = 0f;
            Matrix4x4 toBoat = Matrix4x4.TRS(hull.localPosition, hull.localRotation, hull.localScale) * hull.worldToLocalMatrix;
            float waterline = hull.localPosition.y + HullWaterline * hull.localScale.y;

            // the sea mask: its corners and its footprint on a fine grid
            var mask = new List<Vector3>();
            var maskTris = new List<Vector3>();
            Transform shape = vessel.Find("Sea Mask Shape");
            MeshFilter sf = shape != null ? shape.GetComponent<MeshFilter>() : null;
            if (sf != null && sf.sharedMesh != null && sf.sharedMesh.isReadable && sf.sharedMesh.vertexCount > 0)
            {
                Matrix4x4 m = toBoat * shape.localToWorldMatrix;
                Vector3[] vs = sf.sharedMesh.vertices;
                foreach (Vector3 v in vs) mask.Add(m.MultiplyPoint3x4(v));
                foreach (int i in sf.sharedMesh.triangles) maskTris.Add(m.MultiplyPoint3x4(vs[i]));
            }
            Footprint foot = new Footprint(maskTris);

            // the vessel's own parts (not its effects, not the mask)
            var body = new List<Vector3>();
            var filters = new List<MeshFilter>();
            int total = 0;
            foreach (MeshFilter f in vessel.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null || !f.sharedMesh.isReadable || f.sharedMesh.vertexCount == 0 || IsEffect(f.transform, vessel)) continue;
                filters.Add(f);
                total += f.sharedMesh.vertexCount;
            }
            int stride = Mathf.Max(1, total / 60000);
            foreach (MeshFilter f in filters)
            {
                Matrix4x4 m = toBoat * f.transform.localToWorldMatrix;
                Vector3[] vs = f.sharedMesh.vertices;
                for (int i = 0; i < vs.Length; i += stride)
                {
                    Vector3 p = m.MultiplyPoint3x4(vs[i]);
                    if (!foot.Covers(p.x, p.z)) body.Add(p);
                }
            }

            foreach (Vector3 p in mask) { halfLength = Mathf.Max(halfLength, Mathf.Abs(p.z)); halfBeam = Mathf.Max(halfBeam, Mathf.Abs(p.x)); }
            if (mask.Count == 0)
                foreach (Vector3 p in body) { halfLength = Mathf.Max(halfLength, Mathf.Abs(p.z)); halfBeam = Mathf.Max(halfBeam, Mathf.Abs(p.x)); }

            for (float cell = 0.4f; ; cell *= 1.3f)
            {
                List<Vector4> pts = Bin(mask, body, cell, waterline);
                if (pts.Count <= MaxPoints || cell > 3f) return pts.ToArray();
            }
        }

        static bool IsEffect(Transform t, Transform vessel)
        {
            for (Transform p = t; p != null && p != vessel; p = p.parent)
                if (p.name.StartsWith("FX ") || p.name.StartsWith("Sea Mask")) return true;
            return false;
        }

        struct Cell { public Vector3 low, high; public bool any; }

        static List<Vector4> Bin(List<Vector3> mask, List<Vector3> body, float cell, float waterline)
        {
            var pts = new List<Vector4>();
            // gunwale: the lowest corner of the mask in each (finer) cell
            var lid = new Dictionary<Vector2Int, Vector3>();
            float lc = cell * 0.6f;
            foreach (Vector3 p in mask)
            {
                var k = new Vector2Int(Mathf.FloorToInt(p.x / lc), Mathf.FloorToInt(p.z / lc));
                if (!lid.TryGetValue(k, out Vector3 q) || p.y < q.y) lid[k] = p;
            }
            foreach (Vector3 p in lid.Values) pts.Add(new Vector4(p.x, p.y, p.z, MaskClear));

            // everything out past the hull
            var cells = new Dictionary<Vector2Int, Cell>();
            foreach (Vector3 p in body)
            {
                var k = new Vector2Int(Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.z / cell));
                cells.TryGetValue(k, out Cell c);
                if (!c.any) { c.low = c.high = p; c.any = true; }
                else { if (p.y < c.low.y) c.low = p; if (p.y > c.high.y) c.high = p; }
                cells[k] = c;
            }
            foreach (Cell c in cells.Values)
            {
                if (c.low.y > waterline + OverhangAbove) pts.Add(new Vector4(c.low.x, c.low.y, c.low.z, OverhangClear));
                else if (c.high.y > waterline + BodyAbove) pts.Add(new Vector4(c.high.x, c.high.y, c.high.z, BodyClear));
            }
            return pts;
        }

        /// <summary>Which points of the deck plan lie under the sea mask (a coarse raster of its triangles).</summary>
        sealed class Footprint
        {
            const float Res = 0.12f;
            readonly bool[,] on;
            readonly float x0, z0;
            readonly int nx, nz;

            public Footprint(List<Vector3> tris)
            {
                if (tris.Count < 3) return;
                float x1 = float.MinValue, z1 = float.MinValue;
                x0 = z0 = float.MaxValue;
                foreach (Vector3 p in tris) { x0 = Mathf.Min(x0, p.x); z0 = Mathf.Min(z0, p.z); x1 = Mathf.Max(x1, p.x); z1 = Mathf.Max(z1, p.z); }
                nx = Mathf.CeilToInt((x1 - x0) / Res) + 1;
                nz = Mathf.CeilToInt((z1 - z0) / Res) + 1;
                on = new bool[nx, nz];
                for (int t = 0; t + 2 < tris.Count; t += 3)
                {
                    Vector2 a = new Vector2(tris[t].x, tris[t].z), b = new Vector2(tris[t + 1].x, tris[t + 1].z), c = new Vector2(tris[t + 2].x, tris[t + 2].z);
                    int i0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - x0) / Res));
                    int i1 = Mathf.Min(nx - 1, Mathf.CeilToInt((Mathf.Max(a.x, Mathf.Max(b.x, c.x)) - x0) / Res));
                    int j0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, Mathf.Min(b.y, c.y)) - z0) / Res));
                    int j1 = Mathf.Min(nz - 1, Mathf.CeilToInt((Mathf.Max(a.y, Mathf.Max(b.y, c.y)) - z0) / Res));
                    for (int i = i0; i <= i1; i++)
                        for (int j = j0; j <= j1; j++)
                            if (!on[i, j] && Inside(new Vector2(x0 + i * Res, z0 + j * Res), a, b, c)) on[i, j] = true;
                }
            }

            static float Cross(Vector2 a, Vector2 b, Vector2 p) { return (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x); }

            static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
            {
                float d1 = Cross(a, b, p), d2 = Cross(b, c, p), d3 = Cross(c, a, p);
                bool neg = d1 < 0f || d2 < 0f || d3 < 0f, pos = d1 > 0f || d2 > 0f || d3 > 0f;
                return !(neg && pos);
            }

            public bool Covers(float x, float z)
            {
                if (on == null) return false;
                int i = Mathf.RoundToInt((x - x0) / Res), j = Mathf.RoundToInt((z - z0) / Res);
                return i >= 0 && j >= 0 && i < nx && j < nz && on[i, j];
            }
        }
    }
}
