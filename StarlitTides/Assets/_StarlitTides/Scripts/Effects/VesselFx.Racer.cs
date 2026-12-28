// VesselFx.Racer: how the Night Blade moves (its engine and plume: VesselFx.Engine).
//
//   power-up   as a voyage starts, or when it is put on: the neon stutters on, the folded wings
//              and fins swing open, then the engine lights
//   sailing    the wings and fins work like a jet's: one side up and the other down in a turn,
//              and the hull rolls into it; braking throws them all up as air brakes; pulses of
//              light run along both sides from nose to tail
//   dash       the wings sweep back, the two prow blades slide out and part, the fins fold;
//              everything springs back with a little overshoot. The hull planes flat
//   bullet     in Bullet Time (forms II and III) the neon burns and it leaves neon ghosts of itself
//   sideways   a dash to the side adds a full barrel roll, hopping clear of the water
//
// Only the look moves: the hitbox and the steering are the boat's own.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public partial class VesselFx
    {
        struct Spring
        {
            public float x, v;
            public float To(float target, float stiffness, float damping, float dt)
            {
                dt = Mathf.Min(dt, 0.034f);
                for (int i = 0; i < 2; i++) { v += ((target - x) * stiffness - v * damping) * dt * 0.5f; x += v * dt * 0.5f; }
                return x;
            }
        }

        const float BootTime = 1.25f, BarrelTime = 0.58f, BarrelHop = 0.8f, GhostGap = 1.5f, Glow = 0.25f;
        const int GhostCount = 4;

        // The hull's widest edge from nose to tail (right side, vessel units): the road the light pulses run on.
        // (Forms II and III bring their own, along the wings: "FX Anchor Seam".)
        Vector3[] seam;
        static readonly Vector3[] Seam =
        {
            new Vector3(0.12f, 0.47f, 3.6f), new Vector3(0.5f, 0.41f, 2.66f), new Vector3(0.79f, 0.43f, 1.75f), new Vector3(1.02f, 0.45f, 1.18f),
            new Vector3(1.25f, 0.48f, 0.1f), new Vector3(1.39f, 0.52f, -0.8f), new Vector3(1.48f, 0.6f, -1.8f), new Vector3(1.47f, 0.66f, -2.6f), new Vector3(1.17f, 0.78f, -3.65f)
        };

        Transform wingL, wingR, bladeL, bladeR, flapL, flapR;
        float axisHeight = 0.85f;                    // the engine's height, vessel units
        Vector3 bladeHomeL, bladeHomeR;
        Spring sweep, prow, fold, turn, airBrake;
        readonly LineRenderer[] runners = new LineRenderer[4];
        readonly Vector3[] runnerPts = new Vector3[8];
        Vector3 ghostAt;
        float overclock, bootAt, barrelAt = -10f, barrelWay, seenDash = -10f, runnerPhase;

        void SetupRacer()
        {
            wingL = transform.Find("Wing L");
            wingR = transform.Find("Wing R");
            bladeL = transform.Find("Blade L");
            bladeR = transform.Find("Blade R");
            flapL = transform.Find("Flap L");
            flapR = transform.Find("Flap R");
            axisHeight = nozzles[0].localPosition.y;
            var path = new List<Vector3>();
            for (Transform p; (p = transform.Find("FX Anchor Seam " + path.Count)) != null;) path.Add(p.localPosition);
            seam = path.Count > 1 ? path.ToArray() : Seam;
            if (bladeL != null) bladeHomeL = bladeL.localPosition;
            if (bladeR != null) bladeHomeR = bladeR.localPosition;
            foreach (string s in new[] { "L", "R" })                       // the light lines leave from the moving wing tips
            {
                Transform tip = transform.Find("FX Anchor Tip " + s), wing = s == "L" ? wingL : wingR;
                if (tip != null && wing != null) tip.SetParent(wing, true);
            }
            for (int i = 0; i < runners.Length; i++)
            {
                var go = new GameObject("FX Neon Runner") { layer = gameObject.layer };
                go.transform.SetParent(transform, false);
                LineRenderer l = go.AddComponent<LineRenderer>();
                l.useWorldSpace = false;
                l.alignment = LineAlignment.View;
                l.positionCount = runnerPts.Length;
                l.numCornerVertices = 2;
                l.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.15f));
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
                l.colorGradient = g;
                Plain(l, BoatSkinFx.FxMaterial(4f, i < 2 ? new Color(0.9f, 2.3f, 2.8f) : new Color(2.8f, 0.7f, 2.0f)));
                runners[i] = l;
            }
            if (previewCamera == null) GameManager.OnRunStarted += PowerUp;
            PowerUp();
        }

        void DestroyRacer() { GameManager.OnRunStarted -= PowerUp; }

        void PowerUp()
        {
            bootAt = Now;
            fold.x = 1f;
            fold.v = 0f;
        }

        /// <summary>0 while the engine is still cold at power-up, 1 once it burns.</summary>
        float EngineLit { get { return Mathf.SmoothStep(0f, 1f, (Now - bootAt - 0.65f) / 0.35f); } }

        /// <summary>The neon at power-up: dark, a few stutters, a flare, then steady.</summary>
        float NeonLit
        {
            get
            {
                float a = Now - bootAt;
                if (a >= BootTime) return 1f;
                if (a < 0.12f) return 0.04f;
                if (a < 0.55f) return Mathf.PerlinNoise(a * 34f, 0.7f) > 0.5f ? 0.9f : 0.08f;
                return Mathf.Lerp(2.2f, 1f, (a - 0.55f) / (BootTime - 0.55f));
            }
        }

        void PoseRacer(float dt, float boost, float side, bool braking, float flatten, float buzz)
        {
            float now = Now;
            if (dashAt != seenDash)
            {
                seenDash = dashAt;
                Quaternion frame = transform.parent != null ? transform.parent.rotation : Quaternion.identity;
                float across = (Quaternion.Inverse(frame) * dashDir).x;
                if (Mathf.Abs(across) > 0.5f && now - dashAt < 0.2f) { barrelAt = dashAt; barrelWay = -Mathf.Sign(across); }
            }

            float lean = turn.To(side, 90f, 11f, dt), swept = sweep.To(boost, boost > 0.5f ? 420f : 130f, boost > 0.5f ? 28f : 11f, dt);
            float slid = prow.To(boost, boost > 0.5f ? 380f : 110f, boost > 0.5f ? 24f : 10f, dt), brake = airBrake.To(braking ? 1f : 0f, 110f, 12f, dt);
            float folded = fold.To(now - bootAt < 0.3f ? 1f : 0f, 75f, 9.5f, dt);
            float breathe = Mathf.Sin(now * 1.7f) * 2.2f * (1f - boost);

            // wings: up is positive, back is positive
            float up = breathe + brake * 20f + folded * 62f - swept * 5f, back = swept * 26f + folded * 30f, aileron = lean * 13f;
            if (wingR != null) wingR.localRotation = Quaternion.Euler(0f, back, up + aileron + buzz);
            if (wingL != null) wingL.localRotation = Quaternion.Euler(0f, -back, -up + aileron + buzz);

            // tail fins: they lean with the turn, fold back on a dash, splay as brakes, lie down when folded
            float lay = -24f * swept - 34f * folded, splay = 16f * swept + 30f * brake + 20f * folded;
            if (finR != null) finR.localRotation = Quaternion.Euler(lay + buzz, 0f, -lean * 15f - splay);
            if (finL != null) finL.localRotation = Quaternion.Euler(lay - buzz, 0f, -lean * 15f + splay);

            // the upper blades of forms II and III lift at the back: a little on a dash, wide open as brakes
            float lift = swept * 4f + brake * 15f + Mathf.Abs(lean) * 2f;
            if (flapR != null) flapR.localRotation = Quaternion.Euler(lift, 0f, 0f);
            if (flapL != null) flapL.localRotation = Quaternion.Euler(lift, 0f, 0f);

            // prow blades: drawn in when folded, thrown forward and apart on a dash
            float reach = slid * 0.55f - folded * 0.7f, part = slid * 9f + Mathf.Sin(now * 1.1f) * 0.6f;
            if (bladeR != null) { bladeR.localPosition = bladeHomeR + new Vector3(0f, 0f, reach); bladeR.localRotation = Quaternion.Euler(0f, part, 0f); }
            if (bladeL != null) { bladeL.localPosition = bladeHomeL + new Vector3(0f, 0f, reach); bladeL.localRotation = Quaternion.Euler(0f, -part, 0f); }

            // the hull: rolls into turns round the engine's axis; a sideways dash takes it all the way round
            float r = (now - barrelAt) / BarrelTime, roll = -lean * 9f * (1f - boost), hop = 0f;
            if (r >= 0f && r < 1f)
            {
                roll += barrelWay * 360f * Mathf.SmoothStep(0f, 1f, 1f - (1f - r) * (1f - r));
                hop = Mathf.Sin(r * Mathf.PI) * BarrelHop / Mathf.Max(0.01f, transform.parent != null ? transform.parent.lossyScale.y : 1f);
            }
            Quaternion pose = Quaternion.Euler(flatten, 0f, 0f) * Quaternion.Euler(0f, 0f, roll + buzz * 0.4f);
            Vector3 axis = new Vector3(0f, axisHeight * calmScale.y, 0f);
            transform.localRotation = pose;
            transform.localPosition = calmAt + axis - pose * axis + Vector3.up * hop;

            RunLights(dt, boost);
        }

        /// <summary>0 as usual, 1 in Bullet Time: the neon burns brighter.</summary>
        float Overclock { get { return overclock; } }

        // Bullet Time: the boat outruns the slowed sea, so it leaves neon ghosts of itself where it has just been.
        void LeaveGhosts()
        {
            bool on = previewCamera == null && BulletTime.Active;
            float real = previewCamera == null && Time.timeScale > 0f ? Time.deltaTime / Time.timeScale : 0f;   // the player's seconds
            overclock = Mathf.MoveTowards(overclock, on ? 1f : 0f, real / Glow);
            if (!on || echoes.Count == 0) { ghostAt = transform.position; return; }
            if ((transform.position - ghostAt).sqrMagnitude < GhostGap * GhostGap) return;   // (by distance: closer together they would add up to white)
            ghostAt = transform.position;
            echoNext = (echoNext + 1) % echoes.Count;
            SpawnEcho(echoes[echoNext], echoNext);
        }

        // Two pulses to a side, cyan then pink, run the length of the hull; a dash hurries them.
        void RunLights(float dt, float boost)
        {
            runnerPhase = Mathf.Repeat(runnerPhase + dt * Mathf.Lerp(0.5f, 2.6f, boost), 1f);
            float lit = EngineLit;
            for (int i = 0; i < runners.Length; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f, head = Mathf.Repeat(runnerPhase + (i < 2 ? 0f : 0.5f), 1f) * 1.25f;
                for (int p = 0; p < runnerPts.Length; p++)
                {
                    float at = Mathf.Clamp01(head - 0.22f * p / (runnerPts.Length - 1f)) * (seam.Length - 1);
                    int a = Mathf.Min((int)at, seam.Length - 2);
                    Vector3 q = Vector3.Lerp(seam[a], seam[a + 1], at - a);
                    runnerPts[p] = new Vector3(q.x * side, q.y, q.z);
                }
                runners[i].SetPositions(runnerPts);
                runners[i].widthMultiplier = 0.2f * lit * Mathf.Lerp(1f, 1.4f, boost) * k;
            }
        }
    }
}
