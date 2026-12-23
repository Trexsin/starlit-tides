// ArmReach: a Kraken arm tip on the obstacle course reaches for the boat.
//
// Each arm tip has a reach: a circle round its base (Range). When the boat will be inside that circle,
// the arm hooks over toward it, a colour wave racing up it, and a red path shows on the water from
// its base to where it will strike. The path follows the boat until the caution sign shows, then
// locks; the arm lashes out flat along it, stretching to the end. If it touches the boat it coils
// round it a moment and drags it toward the base (a dash tears free). One lash per arm.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class ArmReach : MonoBehaviour
    {
        public CourseObstacle ob;
        public TentacleRig rig;
        [Tooltip("How far from its base the arm can strike (metres, on the water).")]
        public float range = 6.5f;

        enum Step { Wait, Aim, Lash, Hold, Back, Done }
        Step step;
        float t, windup, holdLeft;
        Vector3 aim;
        bool locked, hit, attacking;
        AttackDirector.AimMode mode;
        Transform mount;
        Vector3 homePos, homeScale;
        Quaternion homeRot;
        float yaw, pitch, stretch;
        TentacleRig.Pose rest;
        readonly List<EventProps.Prop> dots = new List<EventProps.Prop>();
        readonly List<Vector3> pts = new List<Vector3>();

        const float LashTime = 0.18f, HoldTime = 0.8f, BackTime = 0.7f, Escape = 2.2f;

        /// <summary>True while it reaches (ArmPiece leaves the arm's pose alone).</summary>
        public bool Busy { get { return step != Step.Wait && step != Step.Done; } }

        static float Tide { get { return OceanController.Instance != null ? Mathf.Max(3f, OceanController.Instance.tideSpeed) : 8f; } }
        static Color Red { get { return SeaEventDirector.Danger; } }

        void Awake()
        {
            if (rig == null) return;
            mount = rig.transform.parent;
            homePos = mount.localPosition; homeRot = mount.localRotation; homeScale = mount.localScale;
            rest = rig.pose;
        }

        void OnEnable()
        {
            step = Step.Wait;
            hit = locked = attacking = false;
            if (mount != null) { mount.localPosition = homePos; mount.localRotation = homeRot; mount.localScale = homeScale; }
            if (rig != null) rig.pose = rest;
        }

        void OnDisable()
        {
            ClearDots();
            if (step == Step.Hold && BoatController.Instance != null && BoatController.Instance.IsHeld) BoatController.Instance.Release();
            Report(false);
        }

        void Update()
        {
            if (ob == null || rig == null || mount == null) return;
            BoatController boat = BoatController.Instance;
            AttackDirector director = AttackDirector.Instance;
            GameManager game = GameManager.Instance;
            bool playing = game != null && game.IsPlaying;
            if (boat == null || director == null) return;
            float dt = Time.deltaTime;
            Vector3 b = boat.transform.position;
            Vector3 basePos = Flat(transform.position);
            switch (step)
            {
                case Step.Wait:
                {
                    if (!playing || (ob.Motion == CourseMotion.Rise && ob.MotionState < 0.95f)) break;
                    if (basePos.z < b.z - 1.5f) { step = Step.Done; break; }
                    windup = Mathf.Max(0.6f, director.TelegraphTime * 0.85f + 0.3f);
                    float when = windup + LashTime;
                    Vector3 future = director.Aim(when, director.PickAim());
                    Vector3 baseThen = basePos + Vector3.back * Tide * when;
                    if (Flat(future - baseThen).magnitude > range - 0.3f) break;
                    if (AttackDirector.IsLulled(this)) break;
                    mode = director.PickAim();
                    aim = Clamp(Flat(future), baseThen);
                    step = Step.Aim; t = 0f; locked = false;
                    director.ReportAttackStart(this);
                    attacking = true;
                    ob.ArmHit();
                    break;
                }
                case Step.Aim:
                {
                    // Hooks over toward the boat out of the water, coiled, a colour wave racing up it.
                    t += dt;
                    float left = windup - t + LashTime;
                    if (!locked && left > director.CautionWindow(Escape))
                    {
                        Vector3 want = Clamp(Flat(director.Aim(left, mode)), basePos + Vector3.back * Tide * left);
                        aim = Vector3.MoveTowards(aim, want, 9f * dt);
                    }
                    else locked = true;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Mathf.Min(0.45f, windup)));
                    mount.localPosition = Vector3.Lerp(homePos, new Vector3(homePos.x, 0.25f, homePos.z), k);
                    Pose(aim, Mathf.Lerp(-90f, -62f, k), 1f);
                    TentacleRig.Pose coil = rest;
                    coil.curl = rest.curl + 0.9f * k; coil.tipCurl = rest.tipCurl + 2f; coil.wave = 0.3f; coil.sway = 0.2f; coil.waveSpeed = 5f;
                    rig.pose = coil;
                    rig.Wave = Mathf.Repeat(t * 2.2f, 1.2f) - 0.1f;
                    ShowPath(basePos, aim, locked);
                    director.Warn(aim, Mathf.Clamp01(t / windup), left, Escape);
                    if (!playing) { Report(false); step = Step.Back; t = 0f; ClearDots(); break; }
                    if (t >= windup) { step = Step.Lash; t = 0f; rig.Wave = -1f; }
                    break;
                }
                case Step.Lash:
                {
                    // Whips down flat along the path, stretching to reach its end.
                    t += dt;
                    float k = Mathf.Clamp01(t / LashTime);
                    float want = Mathf.Clamp(Flat(aim - basePos).magnitude / (rig.Length * 0.97f), 0.5f, range / rig.Length + 0.05f);
                    Pose(aim, Mathf.Lerp(-62f, 3f, k * k), Mathf.Lerp(1f, want, k));
                    TentacleRig.Pose flat = rest;
                    flat.curl = 0.03f; flat.tipCurl = 2.5f; flat.wave = 0.06f; flat.sway = 0.04f;
                    TentacleRig.Pose coil = rest; coil.curl = rest.curl + 0.9f;
                    rig.pose = TentacleRig.Pose.Lerp(coil, flat, k);
                    ShowPath(basePos, aim, true);
                    if (k > 0.45f && TryGrab(boat, basePos)) break;
                    if (k >= 1f)
                    {
                        ClearDots();
                        Report(false);
                        Ripple(Vector3.Lerp(basePos, aim, 0.5f), 2f);
                        Ripple(aim, 1.6f);
                        step = Step.Back; t = -0.3f;   // lies a moment, then curls back up
                    }
                    break;
                }
                case Step.Hold:
                {
                    // Coiled round the boat, following it, hauling it toward the base.
                    holdLeft -= dt;
                    float want = Mathf.Clamp(Flat(b - basePos).magnitude / (rig.Length * 0.97f), 0.4f, 1.6f);
                    Pose(b, 4f, want);
                    TentacleRig.Pose p = rest;
                    p.curl = 0.1f; p.tipCurl = 11f; p.tipPower = 6f; p.wave = 0.25f; p.sway = 0.2f; p.waveSpeed = 6f;
                    rig.pose = p;
                    rig.Wave = Mathf.Repeat(Time.time * 2.5f, 1.2f) - 0.1f;
                    boat.SetHoldAnchor(basePos);
                    if (holdLeft > 0f && boat.IsHeld && playing) break;
                    if (boat.IsHeld) boat.Release();
                    rig.Wave = -1f;
                    step = Step.Back; t = 0f;
                    break;
                }
                case Step.Back:
                {
                    // A short rest on the water (t < 0), then it draws back to where it stood.
                    t += dt;
                    if (t < 0f) { if (!hit) TryGrab(boat, basePos); break; }
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / BackTime));
                    mount.localPosition = Vector3.Lerp(mount.localPosition, homePos, k);
                    mount.localRotation = Quaternion.Slerp(mount.localRotation, homeRot, k);
                    mount.localScale = Vector3.Lerp(mount.localScale, homeScale, k);
                    rig.pose = TentacleRig.Pose.Lerp(rig.pose, rest, k);
                    if (k >= 1f) step = Step.Done;
                    break;
                }
            }
        }

        bool TryGrab(BoatController boat, Vector3 basePos)
        {
            if (hit || boat.IsInvulnerable || ob.HasHitBoat || !rig.Hits(boat.transform.position, 0.7f)) return false;
            hit = true;
            boat.TakeHit(ob);
            bool real = boat.LastHitBy == ob && boat.LastHitTime >= Time.time - 0.001f;
            Report(true);
            ClearDots();
            if (!real) { step = Step.Back; t = 0f; return true; }
            boat.Grab(basePos, HoldTime, 3.5f);
            holdLeft = HoldTime;
            step = Step.Hold;
            if (HudView.Instance != null) HudView.Instance.Popup("<color=#FF6A50>GRABBED!</color>  Dash to tear free");
            return true;
        }

        // Tells the attack director how the attack went (once per attack).
        void Report(bool wasHit)
        {
            if (!attacking) return;
            attacking = false;
            if (AttackDirector.Instance != null) AttackDirector.Instance.ReportAttackEnd(this, wasHit);
            if (!wasHit && NearMissDetector.Instance != null && BoatController.Instance != null
                && Flat(BoatController.Instance.transform.position - aim).magnitude < 2.6f) NearMissDetector.Instance.AwardDodge();
        }

        // Points the mount at 'target' (yaw), pitched (-90 = straight up, hooked toward it; 0 = flat), stretched.
        void Pose(Vector3 target, float p, float s)
        {
            Vector3 d = Flat(target - transform.position);
            if (d.sqrMagnitude > 0.04f) yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            pitch = p; stretch = s;
            mount.rotation = Quaternion.Euler(pitch, yaw, 0f);
            mount.localScale = new Vector3(homeScale.x, homeScale.y, homeScale.z * stretch);
        }

        Vector3 Clamp(Vector3 target, Vector3 centre)
        {
            Vector3 d = Flat(target - centre);
            float max = range - 0.3f;
            if (d.magnitude > max) d = d.normalized * max;
            return Flat(centre) + d;
        }

        static Vector3 Flat(Vector3 v) { return new Vector3(v.x, 0f, v.z); }

        static float Water(Vector3 p) { return OceanController.Instance != null ? OceanController.Instance.GetWaterHeight(p) : 0f; }

        static void Ripple(Vector3 p, float r)
        {
            if (OceanController.Instance != null) OceanController.Instance.AddRipple(new Vector3(p.x, Water(p), p.z), r, 2.6f, 0.5f);
        }

        // The red path on the water from the base to the strike point, closed by a small ring.
        void ShowPath(Vector3 from, Vector3 to, bool hot)
        {
            EventProps props = SeaEventDirector.Instance != null ? SeaEventDirector.Instance.Props : null;
            if (props == null) return;
            pts.Clear();
            int n = Mathf.Clamp(Mathf.RoundToInt(Flat(to - from).magnitude / 1.1f), 3, 10);
            for (int i = 1; i <= n; i++) pts.Add(Vector3.Lerp(from, to, i / (float)n));
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2f + Time.time;
                pts.Add(to + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.9f);
            }
            foreach (EventProps.Prop d in dots) if (!d.Alive) { ClearDots(); break; }
            Color c = hot ? SeaEventDirector.DangerLocked : Red;
            while (dots.Count < pts.Count)
            {
                EventProps.Prop p = props.Glow(pts[dots.Count], c, 0.28f, 0f, Vector3.zero, 0.7f, 0.6f, PropShape.Orb);
                if (p == null) return;
                p.withTide = false;
                dots.Add(p);
            }
            for (int i = 0; i < dots.Count; i++)
            {
                if (!dots[i].Alive) continue;
                Vector3 q = i < pts.Count ? pts[i] : pts[pts.Count - 1];
                q.y = Water(q) + 0.1f;
                dots[i].t.position = q;
            }
            if (hot && !wasHot) foreach (EventProps.Prop d in dots) props.Recolor(d, c, 0.9f, 0.6f);
            wasHot = hot;
        }
        bool wasHot;

        void ClearDots()
        {
            EventProps props = SeaEventDirector.Instance != null ? SeaEventDirector.Instance.Props : null;
            foreach (EventProps.Prop d in dots) if (props != null) props.Kill(d);
            dots.Clear();
            wasHot = false;
        }
    }
}
