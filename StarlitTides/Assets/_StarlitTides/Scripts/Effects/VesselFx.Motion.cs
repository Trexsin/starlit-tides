// VesselFx.Motion: on a dash the vessel itself moves.
//
//   Phoenix   the wings beat twice, hard, and burn: flames run over the feathers
//   Crane     one slow, deep wingbeat of the crane's dance, frost streaming off the feathers
//   Wyrm      the star-dragon gives one great downbeat of its aurora wings, stardust
//             streaming off them (and turns comet: VesselFx.Surge)
//
// The baked vessels are static meshes, so the motion bends copies of their meshes: a wing
// is every vertex well out past the hull's beam (found from the sea-mask footprint) and
// turns about a shoulder line along the gunwale, more the further out it is, so the
// feathers bend as they beat. A vessel with no hull (the dragon) bakes its wings apart,
// as "Wing Part"s: then only those bend, about the line where they meet the body.
// The copies are only touched while a dash lasts.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public partial class VesselFx
    {
        enum MotionKind { None, Wings, Serpent }

        class Bend
        {
            public MeshFilter filter, owner;    // the moving copy, and the part it was cut from
            public Mesh source, rest, mesh;
            public Vector3[] baseV, baseN, v, n;
            public int[] idx;              // the vertices that move
            public float[] w;              // how much each moves, 0..1
            public Vector3[] at;           // their rest positions in the vessel's frame
            public Matrix4x4 fromVessel;
        }

        readonly List<Bend> bends = new List<Bend>();
        MotionKind motion;
        float motionTime = 0.75f, wingBeats = 2f, wingDegrees = 28f;
        float shoulderX, shoulderY;                    // the wings' pivot lines, vessel units
        float sternZ, length, swayAmp;                 // the serpent, vessel units
        bool swaying, bent, wingsOnly;
        ParticleSystem bodyFx;                         // flames / frost / stardust over the moving parts
        int bodyRate;
        Vector3 mouthHome;

        static float Smooth(float a, float b, float x) { return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x)); }

        /// <summary>The vessel's own mesh parts (not effects, not the sea mask).</summary>
        IEnumerable<MeshFilter> BodyParts()
        {
            foreach (MeshFilter f in GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.transform.parent != transform || f.name.StartsWith("FX ") || f.name.StartsWith("Sea Mask")) continue;
                if (f.sharedMesh != null && f.sharedMesh.name.EndsWith(" (still)")) continue;   // already cut
                if (wingsOnly && f.name != "Wing Part") continue;
                if (f.sharedMesh == null || !f.sharedMesh.isReadable || f.sharedMesh.vertexCount == 0) continue;
                yield return f;
            }
        }

        delegate float Weigh(Vector3 p);

        /// <summary>
        /// Splits every part with moving vertices in two: what stays (the same mesh less the moving
        /// triangles, never touched again) and what moves (only the triangles that bend, on a child
        /// with the same materials). A dash then rewrites a few thousand vertices a frame, not the
        /// whole merged hull, so it never hitches.
        /// </summary>
        void BuildBends(Weigh weigh, float grow)
        {
            BoatController boat = GetComponentInParent<BoatController>();
            foreach (MeshFilter f in new List<MeshFilter>(BodyParts()))
            {
                Mesh src = f.sharedMesh;
                Vector3[] vs = src.vertices;
                Matrix4x4 toVessel = transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                var w = new float[vs.Length];
                bool anyMoves = false;
                for (int i = 0; i < vs.Length; i++)
                {
                    float x = weigh(toVessel.MultiplyPoint3x4(vs[i]));
                    if (x >= 0.002f) { w[i] = x; anyMoves = true; }
                }
                if (!anyMoves) continue;
                MeshRenderer srcR = f.GetComponent<MeshRenderer>();
                if (srcR == null) continue;

                // the triangles that move, and what is left
                Mesh rest = Instantiate(src);
                rest.name = src.name + " (still)";
                int subs = src.subMeshCount;
                var map = new Dictionary<int, int>();
                var order = new List<int>();
                var movingTris = new List<int>[subs];
                for (int sm = 0; sm < subs; sm++)
                {
                    int[] tris = src.GetTriangles(sm);
                    var still = new List<int>(tris.Length);
                    movingTris[sm] = new List<int>();
                    for (int t = 0; t + 2 < tris.Length; t += 3)
                    {
                        int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                        if (w[a] > 0f || w[b] > 0f || w[c] > 0f)
                        {
                            foreach (int v in new[] { a, b, c })
                            {
                                if (!map.TryGetValue(v, out int n)) { n = order.Count; map[v] = n; order.Add(v); }
                                movingTris[sm].Add(n);
                            }
                        }
                        else { still.Add(a); still.Add(b); still.Add(c); }
                    }
                    rest.SetTriangles(still, sm, false);
                }
                rest.RecalculateBounds();

                Mesh moving = new Mesh { name = src.name + " (bent)" };
                if (order.Count > 65000) moving.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                var mv = new Vector3[order.Count];
                for (int i = 0; i < order.Count; i++) mv[i] = vs[order[i]];
                moving.vertices = mv;
                Vector3[] ns = src.normals;
                Vector3[] mn = null;
                if (ns.Length == vs.Length) { mn = new Vector3[order.Count]; for (int i = 0; i < order.Count; i++) mn[i] = ns[order[i]]; moving.normals = mn; }
                Vector4[] tg = src.tangents;
                if (tg.Length == vs.Length) { var mt = new Vector4[order.Count]; for (int i = 0; i < order.Count; i++) mt[i] = tg[order[i]]; moving.tangents = mt; }
                Color[] cs = src.colors;
                if (cs.Length == vs.Length) { var mc = new Color[order.Count]; for (int i = 0; i < order.Count; i++) mc[i] = cs[order[i]]; moving.colors = mc; }
                var uv = new List<Vector4>();
                for (int ch = 0; ch < 4; ch++)
                {
                    if (!src.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0 + ch)) continue;
                    src.GetUVs(ch, uv);
                    var mu = new List<Vector4>(order.Count);
                    for (int i = 0; i < order.Count; i++) mu.Add(uv[order[i]]);
                    moving.SetUVs(ch, mu);
                }
                moving.subMeshCount = subs;
                for (int sm = 0; sm < subs; sm++) moving.SetTriangles(movingTris[sm], sm, false);
                moving.RecalculateBounds();
                Bounds bb = moving.bounds;
                bb.Expand(grow * 2f / Mathf.Max(0.0001f, f.transform.lossyScale.x / transform.lossyScale.x));
                moving.bounds = bb;
                moving.MarkDynamic();

                var go = new GameObject("FX Moving " + f.name) { layer = f.gameObject.layer };
                go.transform.SetParent(f.transform, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = moving;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = srcR.sharedMaterials;
                mr.shadowCastingMode = srcR.shadowCastingMode;
                mr.receiveShadows = srcR.receiveShadows;
                mr.lightProbeUsage = srcR.lightProbeUsage;
                mr.reflectionProbeUsage = srcR.reflectionProbeUsage;
                mr.enabled = srcR.enabled;
                f.sharedMesh = rest;
                if (boat != null && boat.blinkRenderers != null && System.Array.IndexOf(boat.blinkRenderers, srcR) >= 0)
                {
                    var list = new List<Renderer>(boat.blinkRenderers) { mr };
                    boat.blinkRenderers = list.ToArray();
                }

                var idx = new List<int>();
                var ws = new List<float>();
                var at = new List<Vector3>();
                for (int i = 0; i < order.Count; i++)
                {
                    float x = w[order[i]];
                    if (x <= 0f) continue;
                    idx.Add(i); ws.Add(x); at.Add(toVessel.MultiplyPoint3x4(mv[i]));
                }
                bends.Add(new Bend
                {
                    filter = mf, owner = f, source = src, rest = rest, mesh = moving, baseV = mv, baseN = mn,
                    v = (Vector3[])mv.Clone(), n = mn != null ? (Vector3[])mn.Clone() : null,
                    idx = idx.ToArray(), w = ws.ToArray(), at = at.ToArray(), fromVessel = toVessel.inverse
                });
            }
        }

        // ------------------------------------------------------------------ wings

        bool SetupWings(float beats, float seconds, float degrees)
        {
            wingsOnly = transform.Find("Wing Part") != null;
            if (wingsOnly) return SetupLooseWings(beats, seconds, degrees);
            Transform mask = transform.Find("Sea Mask Shape");
            MeshFilter mf = mask != null ? mask.GetComponent<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) return false;
            float beam = 0f;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                beam = Mathf.Max(beam, Mathf.Abs(transform.InverseTransformPoint(mask.TransformPoint(c)).x));
            }
            float span = Mathf.Max(-body.min.x, body.max.x) / k;
            if (beam <= 0f || span < beam * 1.5f) return false;
            float reach = span - beam;
            float zc = body.center.z / k, half = body.size.z / k * 0.5f;

            // The shoulder: the low edge of the feathers well out from the hull.
            var ys = new List<float>();
            foreach (MeshFilter f in BodyParts())
            {
                Matrix4x4 m = transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                Vector3[] vs = f.sharedMesh.vertices;
                for (int i = 0; i < vs.Length; i += 3)
                {
                    Vector3 p = m.MultiplyPoint3x4(vs[i]);
                    if (Mathf.Abs(p.x) > beam + reach * 0.3f && Mathf.Abs(p.z - zc) < half * 0.6f) ys.Add(p.y);
                }
            }
            if (ys.Count < 20) return false;
            ys.Sort();
            shoulderY = ys[ys.Count / 12];
            shoulderX = beam * 0.85f;
            float sy = shoulderY, sx = shoulderX, r = reach;
            BuildBends(p => Smooth(sx, beam + r * 0.4f, Mathf.Abs(p.x))
                            * Smooth(sy - r * 0.2f, sy + r * 0.05f, p.y)
                            * (1f - Smooth(half * 0.5f, half * 0.8f, Mathf.Abs(p.z - zc))), reach * 0.7f);
            if (bends.Count == 0) return false;
            motion = MotionKind.Wings;
            wingBeats = beats;
            motionTime = seconds;
            wingDegrees = SafeDownstroke(degrees);
            return true;
        }

        /// <summary>Wings baked apart from a hull-less body: they turn about their innermost edge, the root at the shoulder.</summary>
        bool SetupLooseWings(float beats, float seconds, float degrees)
        {
            float beam = float.MaxValue, rootY = 0f, span = 0f;
            foreach (MeshFilter f in BodyParts())
            {
                Matrix4x4 m = transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                Vector3[] vs = f.sharedMesh.vertices;
                for (int i = 0; i < vs.Length; i++)
                {
                    Vector3 p = m.MultiplyPoint3x4(vs[i]);
                    float ax = Mathf.Abs(p.x);
                    if (ax < beam) { beam = ax; rootY = p.y; }
                    span = Mathf.Max(span, ax);
                }
            }
            if (beam == float.MaxValue || span <= beam) { wingsOnly = false; return false; }
            shoulderX = beam;
            shoulderY = rootY;
            float sx = beam, reach = span - beam;
            BuildBends(p => Smooth(sx, sx + reach * 0.35f, Mathf.Abs(p.x)), reach * 0.7f);
            if (bends.Count == 0) { wingsOnly = false; return false; }
            motion = MotionKind.Wings;
            wingBeats = beats;
            motionTime = seconds;
            wingDegrees = SafeDownstroke(degrees);
            return true;
        }

        /// <summary>
        /// The deepest downstroke (degrees, at most 'degrees') that keeps every moving vertex clear of
        /// the water: none may end lower than WingClear above the waterline (or than where it rests,
        /// if it rests lower), so a wingbeat never dips the feathers into the sea.
        /// </summary>
        float SafeDownstroke(float degrees)
        {
            const float WingClear = 0.15f;
            float floorY = (WaterY + WingClear) / k;
            for (float a = degrees; a > 6f; a -= 2f)
            {
                float th = a * Mathf.Deg2Rad;
                bool ok = true;
                foreach (Bend b in bends)
                {
                    int step = Mathf.Max(1, b.idx.Length / 3000);
                    for (int j = 0; j < b.idx.Length && ok; j += step)
                    {
                        Vector3 p = b.at[j];
                        float u = Mathf.Abs(p.x) - shoulderX, y = p.y - shoulderY, w = th * b.w[j];
                        float ny = shoulderY - u * Mathf.Sin(w) + y * Mathf.Cos(w);
                        if (ny < Mathf.Min(p.y, floorY) - 0.002f) ok = false;
                    }
                    if (!ok) break;
                }
                if (ok) return a;
            }
            return 6f;
        }

        /// <summary>The wing angle (degrees, + is down and out) a fraction u of the way through the beat.</summary>
        float WingAngle(float u)
        {
            float a = Mathf.Sin(u * Mathf.PI * 2f * wingBeats) * wingDegrees;
            if (a < 0f) a *= 0.55f;                                    // the upstroke is the smaller one
            return a * (1f - 0.35f * u);
        }

        void PoseWings(float degrees)
        {
            float th = degrees * Mathf.Deg2Rad;
            foreach (Bend b in bends)
            {
                for (int j = 0; j < b.idx.Length; j++)
                {
                    int i = b.idx[j];
                    Vector3 p = b.at[j];
                    float s = p.x < 0f ? -1f : 1f, a = th * b.w[j];
                    float c = Mathf.Cos(a), sn = Mathf.Sin(a);
                    float u = Mathf.Abs(p.x) - shoulderX, y = p.y - shoulderY;
                    var q = new Vector3(s * (shoulderX + u * c + y * sn), shoulderY - u * sn + y * c, p.z);
                    b.v[i] = b.fromVessel.MultiplyPoint3x4(q);
                    if (b.n != null)
                    {
                        Vector3 n0 = b.baseN[i];
                        float nu = s * n0.x;
                        b.n[i] = new Vector3(s * (nu * c + n0.y * sn), -nu * sn + n0.y * c, n0.z);
                    }
                }
                b.mesh.SetVertices(b.v, 0, b.v.Length, Quiet);
                if (b.n != null) b.mesh.SetNormals(b.n, 0, b.n.Length, Quiet);
            }
        }

        // The moving copies keep the bounds they were given (wide enough for the whole beat).
        const UnityEngine.Rendering.MeshUpdateFlags Quiet = UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds
            | UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices | UnityEngine.Rendering.MeshUpdateFlags.DontResetBoneBounds;

        // ------------------------------------------------------------------ serpent

        bool SetupSerpent()
        {
            sternZ = body.min.z / k;
            length = Mathf.Max(0.01f, body.size.z / k);
            swayAmp = 0.45f / k;                                   // metres at the head and tail
            float z0 = sternZ, len = length;
            BuildBends(p => Smooth(0.2f, 0.46f, Mathf.Abs((p.z - z0) / len - 0.5f)), swayAmp * 1.5f);
            if (bends.Count == 0) return false;
            motion = MotionKind.Serpent;
            motionTime = 0.95f;
            if (mouth != null) mouthHome = mouth.localPosition;
            return true;
        }

        float serpentEnv, serpentPhase;

        /// <summary>The serpent's offset (vessel units) at a rest position in the vessel's frame.</summary>
        Vector3 SerpentOffset(Vector3 p)
        {
            float zn = (p.z - sternZ) / length;
            float g = Smooth(0.2f, 0.46f, Mathf.Abs(zn - 0.5f));
            if (g <= 0f || serpentEnv <= 0f) return Vector3.zero;
            float side = Mathf.Sin(zn * Mathf.PI * 2.4f - serpentPhase) * swayAmp * serpentEnv * g;
            float rear = zn > 0.5f ? swayAmp * 0.9f * serpentEnv * g : 0f;   // the head rears up
            return new Vector3(side, rear, 0f);
        }

        /// <summary>How far an "FX" part at 'home' (in its parent's frame) is carried by the serpent's ripple.</summary>
        Vector3 SwayAt(Transform t, Vector3 home)
        {
            if (!swaying || t.parent == null) return Vector3.zero;
            Vector3 p = transform.InverseTransformPoint(t.parent.TransformPoint(home));
            return t.parent.InverseTransformVector(transform.TransformVector(SerpentOffset(p)));
        }

        void PoseSerpent()
        {
            foreach (Bend b in bends)
            {
                for (int j = 0; j < b.idx.Length; j++)
                    b.v[b.idx[j]] = b.fromVessel.MultiplyPoint3x4(b.at[j] + SerpentOffset(b.at[j]));
                b.mesh.SetVertices(b.v, 0, b.v.Length, Quiet);
            }
            if (mouth != null) mouth.localPosition = mouthHome + SwayAt(mouth, mouthHome);
        }

        // ------------------------------------------------------------------ every frame

        void UpdateMotion(float dt)
        {
            if (motion == MotionKind.None) return;
            float u = (Now - dashAt) / motionTime;
            bool active = u >= 0f && u < 1f;
            if (!active)
            {
                if (bent) Rest();
                return;
            }
            bent = true;
            if (motion == MotionKind.Wings) PoseWings(WingAngle(u));
            else
            {
                swaying = true;
                serpentEnv = Mathf.Sin(u * Mathf.PI);
                serpentPhase = u * Mathf.PI * 2f * 1.6f;
                PoseSerpent();
            }
            EmitOverBody(dt, 1f - u);
        }

        void Rest()
        {
            bent = false;
            swaying = false;
            serpentEnv = 0f;
            foreach (Bend b in bends)
            {
                System.Array.Copy(b.baseV, b.v, b.v.Length);
                b.mesh.SetVertices(b.v, 0, b.v.Length, Quiet);
                if (b.n != null) { System.Array.Copy(b.baseN, b.n, b.n.Length); b.mesh.SetNormals(b.n, 0, b.n.Length, Quiet); }
            }
            if (mouth != null && motion == MotionKind.Serpent) mouth.localPosition = mouthHome;
        }

        /// <summary>Flames, frost or stardust from random points of the moving parts, where they are now.</summary>
        void EmitOverBody(float dt, float strength)
        {
            if (bodyFx == null || bends.Count == 0) return;
            int n = Mathf.RoundToInt(bodyRate * dt * (0.4f + 0.6f * strength) + Random.value);
            var ep = new ParticleSystem.EmitParams();
            Vector3 drift = WakeDrift() * 0.5f;
            for (int e = 0; e < n; e++)
            {
                Bend b = bends[Random.Range(0, bends.Count)];
                int j = Random.Range(0, b.idx.Length);
                if (b.w[j] < 0.35f) continue;                          // from the wing and tail, not their roots
                Vector3 p = b.filter.transform.TransformPoint(b.v[b.idx[j]]);
                ep.position = p;
                ep.velocity = drift + Vector3.up * Random.Range(0.4f, 1.4f) + Random.insideUnitSphere * 0.5f;
                bodyFx.Emit(ep, 1);
            }
        }

        void OnDestroyMotion()
        {
            foreach (Bend b in bends)
            {
                if (b.owner != null) b.owner.sharedMesh = b.source;
                if (b.filter != null) Destroy(b.filter.gameObject);
                if (b.mesh != null) Destroy(b.mesh);
                if (b.rest != null) Destroy(b.rest);
            }
            bends.Clear();
        }
    }
}
