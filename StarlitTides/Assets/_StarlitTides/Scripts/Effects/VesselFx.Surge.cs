// VesselFx.Surge: the Mythic dash, "Starfall Surge".
//
// The Celestial Wyrm turns comet for a heartbeat:
//
//   0.00 s  a pillar of starlight stands up through the dragon, its jaws flare into a
//           comet's head and its aurora wings give one great downbeat (VesselFx.Motion)
//   0.00 s  aurora ribbons stream from both wing tips, the tail and the head, drawing the
//   -0.6 s  dash across the sea (cyan and violet off the wings, gold off the head); the sea
//           carries them away astern as they fade
//   0.15 s  stars fall from the sky round the path, each a long streak of light, and burst
//   -1.1 s  into a fountain of sparks where it strikes the water
//
// Nothing lies flat on the water. Everything is sized from the dragon's own length, so it
// reads the same at sea and on the Shipyard's stage (where a dash plays every few seconds).

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public partial class VesselFx
    {
        const float RibbonLife = 0.75f, RibbonEmit = 0.6f, PillarTime = 0.6f, CometTime = 0.65f, NovaTime = 0.45f;
        const int MeteorCount = 9;

        class Ribbon
        {
            public LineRenderer line;
            public readonly List<Vector3> pts = new List<Vector3>();
            public readonly List<float> born = new List<float>();
            public float width;
        }

        struct Impact { public float at; public Vector3 pos; }

        readonly List<Ribbon> ribbons = new List<Ribbon>();
        readonly List<Impact> impacts = new List<Impact>();
        ParticleSystem meteors, sparks, cometCore;
        ParticleSystem.Particle[] cometParts;
        Transform pillar, nova;
        Material pillarMat, novaMat;
        static readonly int ProgressId = Shader.PropertyToID("_Progress");
        static readonly int ThicknessId = Shader.PropertyToID("_Thickness");
        int wingTipL = -1, wingTipR = -1;
        Bend wingBendL, wingBendR;
        Vector3 tailTip;                       // vessel units
        float surgeLen;                        // the dragon's length, metres
        float nextMeteorAt;
        int meteorsLeft;
        bool surging;

        void SetupSurge()
        {
            surgeLen = Mathf.Max(1.2f, body.size.z);
            var root = new GameObject("FX Starfall Surge") { layer = gameObject.layer };
            root.transform.SetParent(fxRoot, false);

            // where the ribbons stream from: the outermost wing vertices (they bend with the beat)
            float bestL = 0f, bestR = 0f;
            foreach (Bend b in bends)
                for (int j = 0; j < b.idx.Length; j++)
                {
                    float x = b.at[j].x;
                    if (x < bestL) { bestL = x; wingTipL = b.idx[j]; wingBendL = b; }
                    if (x > bestR) { bestR = x; wingTipR = b.idx[j]; wingBendR = b; }
                }
            tailTip = new Vector3(body.center.x, body.center.y, body.min.z) / k;
            foreach (MeshFilter f in GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.transform.parent != transform || f.name.StartsWith("FX ") || f.name.StartsWith("Sea Mask") || f.name.StartsWith("Glow")) continue;
                if (f.sharedMesh == null || !f.sharedMesh.isReadable) continue;
                Matrix4x4 m = transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                Vector3[] vs = f.sharedMesh.vertices;
                for (int i = 0; i < vs.Length; i += 7)
                {
                    Vector3 p = m.MultiplyPoint3x4(vs[i]);
                    if (p.z < tailTip.z) tailTip = p;
                }
            }

            Color cyan = new Color(0.45f, 1.5f, 2.6f), violet = new Color(1.3f, 0.55f, 2.4f), gold = new Color(2.6f, 1.8f, 0.7f);
            float L = surgeLen;
            ribbons.Add(NewRibbon(root.transform, "FX Ribbon Wing L", cyan, violet, 0.13f * L));
            ribbons.Add(NewRibbon(root.transform, "FX Ribbon Wing R", cyan, violet, 0.13f * L));
            ribbons.Add(NewRibbon(root.transform, "FX Ribbon Tail", violet, cyan, 0.08f * L));
            ribbons.Add(NewRibbon(root.transform, "FX Ribbon Head", gold, violet, 0.07f * L));

            // the falling stars: long streaks, no drag, gone the moment they reach the sea
            meteors = NewSystem("FX Falling Stars", root.transform, Vector3.zero, 0f, new Color(2.8f, 2.8f, 3.6f), Stars(), true, 40);
            var mm = meteors.main;
            mm.startSize = new ParticleSystem.MinMaxCurve(0.06f * L, 0.1f * L);
            var mem = meteors.emission; mem.enabled = false;
            var msh = meteors.shape; msh.enabled = false;
            var mcol = meteors.colorOverLifetime;
            var mfade = new Gradient();
            mfade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 1f) });
            mcol.color = mfade;
            var mr = meteors.GetComponent<ParticleSystemRenderer>();
            mr.renderMode = ParticleSystemRenderMode.Stretch;
            mr.velocityScale = 0.13f;
            mr.lengthScale = 1.5f;
            meteors.Play();

            // where they strike: a fountain of sparks, up and falling back
            sparks = NewSystem("FX Star Sparks", root.transform, Vector3.zero, 2f, new Color(2.2f, 2.2f, 3.2f), Stars(), true, 360);
            var sm = sparks.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.05f * L, 0.11f * L);
            sm.gravityModifier = 0.9f;
            var sem = sparks.emission; sem.enabled = false;
            var ssh = sparks.shape; ssh.enabled = false;
            var ssol = sparks.sizeOverLifetime;
            ssol.enabled = true;
            ssol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));
            sparks.Play();

            // the comet's head at the jaws: a star flare and a soft glow, placed by hand
            cometCore = NewSystem("FX Comet Head", root.transform, Vector3.zero, 2f, new Color(2.4f, 2.1f, 1.6f), Stars(), false, 4);
            var cm = cometCore.main; cm.startLifetime = 100f;
            var ccol = cometCore.colorOverLifetime; ccol.enabled = false;
            var cem = cometCore.emission; cem.enabled = false;
            cometCore.Play();
            cometParts = new ParticleSystem.Particle[2];

            // the pillar of starlight: an upright beam that turns to face the camera round its axis
            var pg = new GameObject("FX Star Pillar") { layer = gameObject.layer };
            pg.transform.SetParent(root.transform, false);
            pg.AddComponent<MeshFilter>().sharedMesh = PillarMesh();
            MeshRenderer pr = pg.AddComponent<MeshRenderer>();
            pillarMat = new Material(BoatSkinFx.FxMaterial(3f, new Color(1.6f, 2f, 3.4f))) { name = "Star Pillar" };
            pr.sharedMaterial = pillarMat;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            pr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            pr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            pillar = pg.transform;
            pillar.gameObject.SetActive(false);

            // the nova: a ring of light that bursts out from the dragon, always facing the camera
            var ng = new GameObject("FX Nova") { layer = gameObject.layer };
            ng.transform.SetParent(root.transform, false);
            ng.AddComponent<MeshFilter>().sharedMesh = NovaMesh();
            MeshRenderer nr = ng.AddComponent<MeshRenderer>();
            novaMat = new Material(BoatSkinFx.FxMaterial(1f, new Color(1.4f, 1.7f, 3f))) { name = "Nova" };
            novaMat.SetFloat(ThicknessId, 0.05f);
            nr.sharedMaterial = novaMat;
            nr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            nr.receiveShadows = false;
            nr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            nr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            nova = ng.transform;
            nova.gameObject.SetActive(false);
        }

        static Mesh novaMesh;

        static Mesh NovaMesh()
        {
            if (novaMesh != null) return novaMesh;
            novaMesh = new Mesh { name = "Nova" };
            novaMesh.SetVertices(new List<Vector3> { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) });
            novaMesh.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            novaMesh.SetColors(new List<Color> { Color.white, Color.white, Color.white, Color.white });
            novaMesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            novaMesh.RecalculateBounds();
            return novaMesh;
        }

        static Mesh pillarMesh;

        static Mesh PillarMesh()
        {
            if (pillarMesh != null) return pillarMesh;
            pillarMesh = new Mesh { name = "Star Pillar" };
            pillarMesh.SetVertices(new List<Vector3> { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(0.5f, 1f, 0f), new Vector3(-0.5f, 1f, 0f) });
            pillarMesh.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            pillarMesh.SetColors(new List<Color> { Color.white, Color.white, Color.white, Color.white });
            pillarMesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            pillarMesh.RecalculateBounds();
            return pillarMesh;
        }

        Ribbon NewRibbon(Transform parent, string name, Color head, Color tail, float width)
        {
            var go = new GameObject(name) { layer = gameObject.layer };
            go.transform.SetParent(parent, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 0;
            lr.textureMode = LineTextureMode.Stretch;
            lr.numCapVertices = 3;
            lr.numCornerVertices = 2;
            lr.alignment = LineAlignment.View;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            lr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            // the colours ride on the vertex colours (normalised), the brightness on the material
            float bright = Mathf.Max(head.maxColorComponent, tail.maxColorComponent);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(head / bright, 0f), new GradientColorKey(tail / bright, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
            lr.colorGradient = g;
            lr.sharedMaterial = BoatSkinFx.FxMaterial(4f, Color.white * bright);
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.25f, 0.75f), new Keyframe(1f, 0.05f));
            return new Ribbon { line = lr, width = width };
        }

        void StartSurge()
        {
            if (ribbons.Count == 0) return;
            surging = true;
            meteorsLeft = MeteorCount;
            nextMeteorAt = Now + 0.12f;
            pillar.gameObject.SetActive(true);
            nova.gameObject.SetActive(true);
            foreach (Ribbon r in ribbons) { r.pts.Clear(); r.born.Clear(); }
        }

        /// <summary>The sea's height under a point (the stage's floor in the Shipyard).</summary>
        float SeaAt(Vector3 p)
        {
            if (previewCamera == null && OceanController.Instance != null) return OceanController.Instance.GetWaterHeight(p);
            return transform.TransformPoint(new Vector3(0f, WaterY / k, 0f)).y;
        }

        void UpdateSurge(float dt)
        {
            if (ribbons.Count == 0) return;
            float now = Now, t = now - dashAt;
            Vector3 drift = WakeDrift();

            // ribbons: grow from their sources while the dash lasts, drift astern with the sea, fade
            bool emit = surging && t >= 0f && t < RibbonEmit;
            for (int r = 0; r < ribbons.Count; r++)
            {
                Ribbon rb = ribbons[r];
                for (int i = 0; i < rb.pts.Count; i++) rb.pts[i] += drift * dt;
                while (rb.born.Count > 0 && now - rb.born[rb.born.Count - 1] > RibbonLife) { rb.pts.RemoveAt(rb.pts.Count - 1); rb.born.RemoveAt(rb.born.Count - 1); }
                if (emit && RibbonSource(r, out Vector3 at))
                {
                    if (rb.pts.Count == 0 || (rb.pts[0] - at).sqrMagnitude > 0.0009f * surgeLen * surgeLen) { rb.pts.Insert(0, at); rb.born.Insert(0, now); }
                    else rb.pts[0] = at;
                }
                int n = rb.pts.Count;
                rb.line.positionCount = n;
                if (n > 1)
                {
                    rb.line.SetPositions(rb.pts.ToArray());
                    float age = Mathf.Clamp01((now - rb.born[0]) / RibbonLife);
                    rb.line.widthMultiplier = rb.width * (1f - age * age) * (emit ? 1f : 0.85f);
                }
                else rb.line.positionCount = 0;
            }

            // falling stars, and where they land
            if (surging && meteorsLeft > 0 && now >= nextMeteorAt) { Meteor(); meteorsLeft--; nextMeteorAt = now + Random.Range(0.05f, 0.1f); }
            for (int i = impacts.Count - 1; i >= 0; i--)
            {
                Impact im = impacts[i];
                im.pos += drift * dt;
                impacts[i] = im;
                if (now < im.at) continue;
                Splash(im.pos);
                impacts.RemoveAt(i);
            }

            // the pillar of starlight and the comet's head
            if (pillar.gameObject.activeSelf)
            {
                float a = t / PillarTime;
                if (a >= 1f || a < 0f) pillar.gameObject.SetActive(false);
                else
                {
                    Camera cam = previewCamera != null ? previewCamera : Camera.main;
                    Vector3 basePos = transform.TransformPoint(body.center / k);
                    basePos.y = SeaAt(basePos) - 0.05f * surgeLen;
                    Vector3 toCam = cam != null ? cam.transform.position - basePos : Vector3.back;
                    toCam.y = 0f;
                    pillar.position = basePos;
                    pillar.rotation = Quaternion.LookRotation(toCam.sqrMagnitude > 0.001f ? -toCam.normalized : Vector3.forward, Vector3.up);
                    float open = 1f - (1f - Mathf.Clamp01(a * 4f)) * (1f - Mathf.Clamp01(a * 4f));
                    pillar.localScale = new Vector3(surgeLen * Mathf.Lerp(0.3f, 0.9f, open) / Mathf.Max(0.0001f, pillar.parent.lossyScale.x),
                        surgeLen * Mathf.Lerp(1.2f, 4f, open) / Mathf.Max(0.0001f, pillar.parent.lossyScale.y), 1f);
                    pillarMat.SetFloat(FxFadeId, Mathf.Clamp01(a * 8f) * (1f - a) * (1f - a));
                }
            }
            if (nova.gameObject.activeSelf)
            {
                float a = t / NovaTime;
                if (a >= 1f || a < 0f) nova.gameObject.SetActive(false);
                else
                {
                    Camera cam = previewCamera != null ? previewCamera : Camera.main;
                    // it stands on the sea, its lowest point at the waterline, so the waves never cut it
                    Vector3 at = transform.TransformPoint(body.center / k);
                    at.y = SeaAt(at) + surgeLen * 1.05f;
                    nova.position = at;
                    if (cam != null) nova.rotation = cam.transform.rotation;
                    float grow = 1f - (1f - a) * (1f - a);
                    nova.localScale = Vector3.one * surgeLen * 2.2f / Mathf.Max(0.0001f, nova.parent.lossyScale.x);
                    novaMat.SetFloat(ProgressId, Mathf.Lerp(0.12f, 0.95f, grow));
                    novaMat.SetFloat(ThicknessId, Mathf.Lerp(0.09f, 0.025f, a));
                    novaMat.SetFloat(FxFadeId, (1f - a) * 1.3f);
                }
            }
            int c = 0;
            if (surging && t >= 0f && t < CometTime && mouth != null)
            {
                float a = t / CometTime;
                float pulse = (1f - a) * (0.85f + 0.15f * Mathf.Sin(t * 50f));
                Vector3 at = fxRoot.InverseTransformPoint(mouth.position);
                Color w = new Color(1f, 0.95f, 0.85f, Mathf.Clamp01(pulse * 1.3f));
                cometParts[c++] = new ParticleSystem.Particle { position = at, startSize = 0.26f * surgeLen * pulse, startColor = w, rotation = t * 90f, startLifetime = 100f, remainingLifetime = 100f };
                cometParts[c++] = new ParticleSystem.Particle { position = at, startSize = 0.16f * surgeLen * pulse, startColor = new Color(0.6f, 0.85f, 1f, w.a), rotation = 45f - t * 60f, startLifetime = 100f, remainingLifetime = 100f };
            }
            cometCore.SetParticles(cometParts, c);
            if (surging && t > RibbonEmit + RibbonLife + 0.6f && impacts.Count == 0 && meteorsLeft == 0) surging = false;
        }

        /// <summary>Where ribbon r streams from now (world): the wing tips as they beat, the tail, the jaws.</summary>
        bool RibbonSource(int r, out Vector3 at)
        {
            at = Vector3.zero;
            switch (r)
            {
                case 0: if (wingBendL == null) return false; at = wingBendL.filter.transform.TransformPoint(wingBendL.v[wingTipL]); return true;
                case 1: if (wingBendR == null) return false; at = wingBendR.filter.transform.TransformPoint(wingBendR.v[wingTipR]); return true;
                case 2: at = transform.TransformPoint(tailTip); return true;
                default: at = mouth != null ? mouth.position : transform.TransformPoint(new Vector3(body.center.x, body.max.y, body.max.z) / k); return true;
            }
        }

        /// <summary>A star falls from the sky to the sea near the dragon's path.</summary>
        void Meteor()
        {
            float L = surgeLen;
            Vector3 fwd = transform.rotation * Vector3.forward, side = transform.rotation * Vector3.right;
            Vector3 dir = dashDir.sqrMagnitude > 0.01f ? dashDir : fwd;
            dir.y = 0f;
            Vector3 centre = transform.TransformPoint(body.center / k);
            // land round the dragon, mostly ahead and along where it is going (where the camera
            // looks), never on it: alternately to either side
            float sideSign = (meteorsLeft & 1) == 0 ? -1f : 1f;
            Vector3 target = centre + side * sideSign * Random.Range(0.5f, 1.5f) * L + fwd * Random.Range(0.2f, 2.6f) * L + dir.normalized * Random.Range(0f, 0.8f) * L;
            float flight = Random.Range(0.45f, 0.6f);
            target += WakeDrift() * flight;
            target.y = SeaAt(target);
            Vector3 from = target + Vector3.up * L * Random.Range(3f, 4f) + fwd * L * Random.Range(1f, 2f) + side * sideSign * L * Random.Range(0.3f, 0.9f);
            var ep = new ParticleSystem.EmitParams
            {
                position = from,
                velocity = (target - from) / flight,
                startLifetime = flight,
                startSize = Random.Range(0.1f, 0.15f) * L,
            };
            meteors.Emit(ep, 1);
            impacts.Add(new Impact { at = Now + flight, pos = target });
        }

        void Splash(Vector3 p)
        {
            float L = surgeLen;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < 24; i++)
            {
                Vector2 c = Random.insideUnitCircle;
                ep.position = p + new Vector3(c.x, 0.05f, c.y) * 0.08f * L;
                ep.velocity = new Vector3(c.x * 0.6f, Random.Range(1f, 2f), c.y * 0.6f) * L * 0.6f + WakeDrift() * 0.6f;
                sparks.Emit(ep, 1);
            }
            ep.position = p + Vector3.up * 0.1f * L;
            ep.velocity = WakeDrift() * 0.6f + Vector3.up * 0.4f * L;
            ep.startSize = 0.6f * L;
            ep.startLifetime = 0.35f;
            sparks.Emit(ep, 1);
        }
    }
}
