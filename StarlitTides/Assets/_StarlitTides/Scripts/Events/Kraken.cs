// The Kraken: Kraken Hollow's boss, the main attraction (docs/zone7-kraken-hollow.md §8).
//
// It is a Boss (not a PuppetBoss): its head is built by OctopusKit (side-on, one great eye on the
// boat, mostly under water 40 m ahead) and its arms are ten big TentacleRigs that rise wherever an
// attack needs them. Hits are what you see: an arm hits if its own spine touches the boat
// (TentacleRig.Hits). Every attack path is red, every way out gold.
//
//   Intro         the sea's "island" rises 60 m ahead, water pouring off it, and opens one eye; eight
//                 arm tips rise in a ring far ahead and sink again.
//   1 Arms Wake   pairs of arms rise at both lane edges, a colour wave runs down them, the landing
//                 lines light up red and they slam across the lane, leaving only a gate between two
//                 gold lights (4 pairs, 5 in rage; gates 9 m down to 6.5 m).
//   2 The Sweep   an arm lies along the lane edge and sweeps round across your row; a gold post marks
//                 the end of its reach (it follows you until the caution sign, then locks). Then the
//                 other side, then both at once, leaving a gap in the middle.
//   3 Ink and     it inks the sea dark; den arms strike out of the dark and ringlets hunt. Then its eye
//     the Eye     surfaces beside you for 6 s: the only time light can reach it (a stun calms it and
//                 shakes loose orbs). Then it sinks and the ink clears.
//   4 Embrace     nine arms surface in a ring round you, webbed by red light, with one opening marked
//                 by gold suckers that drifts. The ring tightens; get out through the opening before it
//                 closes (touching the web or an arm is a hit). Twice, then one great arm comes down
//                 along a locked line.
//   Outro         its colour runs all the way to calm blue, its pupil rounds, it lets go a cloud of
//                 glowing ink that bursts into motes and a ring of orbs, and sinks; the moon comes back
//                 and argonauts surface round the boat.
//
// Its skin shows the fight: crimson at first, bluer with every phase you survive (the Calm meter),
// flushed crimson again when it rages.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class Kraken : Boss
    {
        public override string Title { get { return "The Kraken"; } }
        public override Color Tint { get { return new Color(1f, 0.42f, 0.38f); } }
        public override int PhaseCount { get { return 4; } }
        public override bool Quiet { get { return quiet; } }
        public override float Ferocity { get { return 1.6f; } }
        public override float StrikePace { get { return 0.65f; } }

        public override string PhaseHint(int phase)
        {
            switch (phase)
            {
                case 0: return "The arms rise. Pass between them before they fall";
                case 1: return "An arm sweeps the sea. Get beyond its reach";
                case 2: return "It hides in its ink. Watch for the red paths";
                default: return "Its arms close around you. Find the way out";
            }
        }

        public override float PhaseCalm(int phase) { return 0.25f; }

        static readonly Color Gold = BossMoves.Gold;
        static Color Red { get { return SeaEventDirector.Danger; } }
        static Color RedLocked { get { return SeaEventDirector.DangerLocked; } }
        static readonly Color InkFog = new Color(0.07f, 0.025f, 0.13f);
        static readonly int MoodId = Shader.PropertyToID("_Mood"), LidId = Shader.PropertyToID("_EyeLid"), PupilId = Shader.PropertyToID("_Pupil");

        public const float HeadScale = 2.1f;
        const float Ahead = 50f, Rise = 72f, EyeAbove = 1.6f, ArmLength = 44f;

        class Arm
        {
            public Transform mount;
            public TentacleRig rig;
            public bool busy;
        }

        // A row of small lights on the water (landing lines, webs, reach arcs) that can be moved and recoloured.
        class Dots
        {
            readonly EventProps props;
            readonly List<EventProps.Prop> list = new List<EventProps.Prop>();
            Color color;
            float size;
            public Dots(EventProps props, Color color, float size) { this.props = props; this.color = color; this.size = size; }

            public void Show(List<Vector3> at)
            {
                if (props == null) return;
                while (list.Count < at.Count)
                {
                    EventProps.Prop p = props.Glow(at[list.Count], color, size, 0f, Vector3.zero, 0.7f, 0.6f, PropShape.Orb);
                    if (p == null) break;
                    p.withTide = false;
                    list.Add(p);
                }
                for (int i = 0; i < list.Count; i++)
                {
                    EventProps.Prop p = list[i];
                    if (!p.Alive) continue;
                    // Spare lights wait out of sight under the sea.
                    p.t.position = i < at.Count ? at[i] : new Vector3(0f, -60f, 0f);
                }
            }

            public void Recolor(Color c)
            {
                if (c == color || props == null) return;
                color = c;
                foreach (EventProps.Prop p in list) props.Recolor(p, c, 0.9f, 0.6f);
            }

            public void Clear()
            {
                if (props != null) foreach (EventProps.Prop p in list) props.Kill(p);
                list.Clear();
            }
        }

        // ---- pieces ----
        Transform head;
        Renderer[] skin = new Renderer[0];
        Renderer eye;
        float eyeHeight, yaw0;
        readonly List<Arm> arms = new List<Arm>();
        BossBody body;
        KrakenEyeBody eyeBody;
        MaterialPropertyBlock block;
        readonly List<Octopus> minions = new List<Octopus>();
        readonly List<Coroutine> running = new List<Coroutine>();

        // ---- what the driver smooths toward ----
        bool quiet, built;
        float headX, headZ = Rise, headUp, headUpWant, headSpeed = 6f;
        float wantX, wantZ = Ahead;
        float mood, moodLock = -1f, flushUntil, lastRage;
        float ink, inkWant;
        float lid = 1f, lidWant = 1f, pupil = 0.18f;
        Color fogWas;
        bool fogSet;

        static float Lane { get { return SeaEventDirector.Lane; } }
        static float Tide { get { return SeaEventDirector.Tide; } }
        static float BoatX { get { return SeaEventDirector.BoatX; } }
        static float BoatZ { get { return SeaEventDirector.BoatZ; } }
        static Vector3 BoatPos { get { return BoatController.Instance != null ? BoatController.Instance.transform.position : new Vector3(BoatX, 0f, BoatZ); } }
        static float Water(Vector3 p) { return BossDirector.Water(p); }
        static float Telegraph { get { return BossDirector.Telegraph; } }
        bool Live(BossDirector d) { return d.Current == this && d.Calm < 1f; }

        // ------------------------------------------------------------------ building

        void Build(BossDirector d)
        {
            if (built) return;
            built = true;
            block = new MaterialPropertyBlock();
            Renderer[] eyes;
            head = OctopusKit.BuildHead(OctopusKit.KrakenSpec(), null, out eyes);
            head.name = "The Kraken";
            head.localScale = Vector3.one * HeadScale;
            eye = eyes != null && eyes.Length > 0 ? eyes[0] : null;
            skin = head.GetComponentsInChildren<Renderer>(true);
            // Side-on, so one eye looks down the lane at the boat.
            if (eye != null)
            {
                Vector3 n = eye.transform.parent != null ? eye.transform.parent.forward : eye.transform.forward;
                n.y = 0f;
                if (n.sqrMagnitude > 0.001f) yaw0 = Vector3.SignedAngle(n, Vector3.back, Vector3.up);
                head.rotation = Quaternion.Euler(0f, yaw0, 0f);
                eyeHeight = eye.transform.position.y - head.position.y;
            }
            else eyeHeight = 7f;
            headX = 0f; headZ = Rise; headUp = 0f;
            Material mat = OctopusKit.MaterialFor(OctopusKit.Kraken);
            for (int i = 0; i < 10; i++)
            {
                var mount = new GameObject("Kraken Arm Mount").transform;
                mount.position = new Vector3(0f, -40f, BoatZ + 80f);
                var shape = new TentacleRig.Shape
                {
                    // Thick as a ship's mast where they leave the body, muscular most of the way, then a whip of a tip.
                    length = ArmLength, baseRadius = 3.4f, tipRadius = 0.42f, taper = 0.75f, joints = 64, sides = 16,
                    suckerSize = 0.58f, suckerSpacing = 3.2f, suckerTo = 0.86f, webWidth = 0f, seed = 500 + i * 7,
                };
                TentacleRig rig = TentacleRig.Create(mount, shape, mat, "Kraken Arm");
                rig.timeOffset = i * 1.37f;   // each arm writhes on its own
                var a = new Arm { mount = mount, rig = rig };
                Show(a, false);
                arms.Add(a);
            }
            body = d.Body(10f);
            var eb = new GameObject("Kraken Eye");
            eb.SetActive(false);
            eyeBody = eb.AddComponent<KrakenEyeBody>();
            eyeBody.director = d;
            eyeBody.radius = 4.5f;
            eyeBody.type = ObstacleType.SeaCreature;
            eyeBody.lightDamage = 0f;
            eb.transform.position = new Vector3(0f, 0f, 120f);
            eb.SetActive(true);
            SkyController sky = SkyController.Instance;
            if (sky != null) { fogWas = sky.eventFogColor; fogSet = true; }
            running.Add(d.StartCoroutine(Drive(d)));
        }

        static void Show(Arm a, bool on)
        {
            if (a.rig == null) return;
            a.rig.animate = on;
            if (a.rig.Renderer != null) a.rig.Renderer.enabled = on;
            if (!on) a.rig.Wave = -1f;
        }

        Arm TakeArm()
        {
            foreach (Arm a in arms)
                if (!a.busy) { a.busy = true; a.rig.Wave = -1f; a.rig.Glow = 1f; return a; }
            return null;
        }

        static void Release(Arm a)
        {
            if (a == null) return;
            Show(a, false);
            a.mount.position = new Vector3(0f, -40f, a.mount.position.z);
            a.mount.localScale = Vector3.one;
            a.busy = false;
        }

        // Points an arm's mount: its base at 'at', running along 'dir', its suckers facing away from 'up'.
        static void Place(Arm a, Vector3 at, Vector3 dir, Vector3 up, float stretch)
        {
            a.mount.position = at;
            if (dir.sqrMagnitude > 1e-4f) a.mount.rotation = Quaternion.LookRotation(dir.normalized, up);
            a.mount.localScale = new Vector3(1f, 1f, Mathf.Max(0.2f, stretch));
        }

        // An arm in the upright plane facing 'inward': angle 90 = straight up (suckers toward 'inward'),
        // 0 = flat along the water toward 'inward' (suckers down), below 0 = under the water.
        static void Raise(Arm a, Vector3 at, Vector3 inward, float angle, float stretch)
        {
            float r = angle * Mathf.Deg2Rad;
            Vector3 dir = Mathf.Cos(r) * inward + Mathf.Sin(r) * Vector3.up;
            Vector3 up = -Mathf.Sin(r) * inward + Mathf.Cos(r) * Vector3.up;
            Place(a, at, dir, up, stretch);
        }

        // How an arm comes up out of the sea: the fold at the waterline takes BendSpan metres of arm and
        // starts FoldDepth under the water, so a 90-degree fold lays the rest of the arm along the surface.
        const float BendSpan = 6.5f;
        static float FoldRadius { get { return BendSpan / (Mathf.PI * 0.5f); } }
        static float FoldDepth { get { return FoldRadius * 0.9f; } }

        /// <summary>
        /// One of its arms coming up out of the sea at 'surface'. Everything below the fold stays straight
        /// and deep under the water, so you always see a whole arm reaching up out of the dark, never the
        /// cut end of one. 'visible' metres show past the fold; 'bendDeg' folds them over toward 'inward'
        /// (0 = standing straight up, 90 = lying along the water, reaching FoldRadius + visible from
        /// 'surface'); 'under' pushes the whole arm down that many metres (rising out, sinking back).
        /// </summary>
        static void Emerge(Arm a, Vector3 surface, Vector3 inward, float visible, float bendDeg, float under, TentacleRig.Pose pose)
        {
            inward.y = 0f;
            if (inward.sqrMagnitude < 1e-4f) inward = Vector3.back;
            inward.Normalize();
            visible = Mathf.Clamp(visible, 3f, ArmLength - BendSpan - 0.5f);
            float rootLength = ArmLength - BendSpan - visible;
            pose.root = rootLength / ArmLength;
            pose.bend = bendDeg * Mathf.Deg2Rad;
            pose.bendSpan = BendSpan / ArmLength;
            Vector3 at = new Vector3(surface.x, Water(surface) - FoldDepth - rootLength - Mathf.Max(0f, under), surface.z);
            Raise(a, at, inward, 90f, 1f);
            a.rig.pose = pose;
        }

        static TentacleRig.Pose ArmPose(float curl, float tipCurl, float wave, float waveSpeed)
        {
            TentacleRig.Pose p = TentacleRig.Pose.Rest;
            p.curl = curl; p.tipCurl = tipCurl; p.tipPower = 3f;
            p.wave = wave; p.sway = wave * 0.6f; p.waveSpeed = waveSpeed; p.waveLength = 1.1f;
            return p;
        }

        // A hit from one of its arms (or webs): true if it landed.
        bool Strike(BossDirector d, float damage)
        {
            return d.StrikeAt(BoatPos, 6f, damage);
        }

        static void Splash(Vector3 p, float r)
        {
            p.y = Water(p);
            SeaEventDirector.Ripple(p, r, 3f, 0.7f);
            if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.splash, p);
        }

        // ------------------------------------------------------------------ the driver (every frame, all fight)

        IEnumerator Drive(BossDirector d)
        {
            while (d.Current == this && head != null)
            {
                float dt = Time.deltaTime;
                // Head: holds ahead of the boat (or beside it), rising and sinking.
                headUp = Mathf.MoveTowards(headUp, headUpWant, dt / 1.4f);
                headX = Mathf.MoveTowards(headX, wantX, headSpeed * dt);
                headZ = Mathf.MoveTowards(headZ, wantZ, headSpeed * 1.5f * dt);
                Vector3 p = new Vector3(headX, 0f, BoatZ + headZ);
                float up = Mathf.SmoothStep(0f, 1f, headUp);
                p.y = Water(p) - eyeHeight + EyeAbove - (1f - up) * (eyeHeight + 16f) + Mathf.Sin(Time.time * 0.4f) * 0.25f;
                head.position = p;
                // The eye follows the boat.
                Vector3 to = BoatPos - p; to.y = 0f;
                float look = to.sqrMagnitude > 0.1f ? Mathf.Clamp(Vector3.SignedAngle(Vector3.back, to, Vector3.up), -80f, 80f) : 0f;
                head.rotation = Quaternion.Slerp(head.rotation, Quaternion.Euler(0f, yaw0 + look, 0f), 1f - Mathf.Exp(-2f * dt));
                Vector3 eyeAt = eye != null ? eye.transform.position : p + Vector3.up * eyeHeight;
                if (body != null) body.transform.position = new Vector3(p.x, 0f, p.z);
                if (eyeBody != null) eyeBody.transform.position = new Vector3(eyeAt.x, 0f, eyeAt.z);

                // Mood: crimson to calm blue with the Calm meter; crimson again for a moment when it rages.
                if (d.Rage > lastRage) { lastRage = d.Rage; flushUntil = Time.time + 3f; }
                float moodWant = moodLock >= 0f ? moodLock : Time.time < flushUntil ? 0f : d.Calm;
                mood = Mathf.MoveTowards(mood, moodWant, dt * 0.6f);
                lid = Mathf.MoveTowards(lid, lidWant, dt / 0.6f);
                ApplySkin();
                foreach (Arm a in arms) if (a.busy) a.rig.Mood = mood;

                // Ink.
                ink = Mathf.MoveTowards(ink, inkWant, dt / 2.5f);
                SkyController sky = SkyController.Instance;
                if (sky != null)
                {
                    sky.eventDim = ink * 0.75f;
                    sky.eventFog = ink * 0.6f;
                    if (fogSet) sky.eventFogColor = ink > 0.01f ? InkFog : fogWas;
                }
                LightVision.EventDarkness = ink * 0.3f;
                yield return null;
            }
        }

        void ApplySkin()
        {
            if (block == null) return;
            foreach (Renderer r in skin)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetFloat(MoodId, mood);
                if (r == eye) { block.SetFloat(LidId, lid); block.SetFloat(PupilId, pupil); }
                r.SetPropertyBlock(block);
            }
        }

        // ------------------------------------------------------------------ intro

        public override IEnumerator Intro(BossDirector d)
        {
            Build(d);
            if (head == null) yield break;
            quiet = true;
            mood = 0f;
            // The island rises 60 m ahead, water pouring off it, and opens one eye.
            wantX = 0f; headX = 0f; headZ = Rise; wantZ = Rise; headUpWant = 1f;
            BossKit.Cue(AudioManager.SeaCue.BigSplash, BoatPos + Vector3.forward * Rise, 1.5f);
            BossMoves.Rumble(0.6f);
            float start = Time.time, nextSplash = 0f;
            var tips = new List<Arm>();
            while (Time.time - start < 6f)
            {
                float t = Time.time - start;
                if (t < 2.4f && t > nextSplash)
                {
                    nextSplash = t + 0.25f;
                    Splash(new Vector3(headX + GameRandom.Encounter.Range(-12f, 12f), 0f, BoatZ + headZ + GameRandom.Encounter.Range(-7f, 7f)), 8f);
                }
                if (t > 2.4f && lidWant != 0f) { lidWant = 0f; BossMoves.Rumble(0.45f); BossKit.Cue(AudioManager.SeaCue.EyeOpen, BoatPos + Vector3.forward * Ahead, 1.4f); }
                if (t > 3f) wantZ = Ahead;
                // Eight arm tips rise in a ring round the lane far ahead, and sink again.
                if (t > 2.8f && tips.Count == 0)
                {
                    for (int i = 0; i < 8; i++) { Arm a = TakeArm(); if (a != null) { tips.Add(a); Show(a, true); } }
                    BossMoves.Rumble(0.5f);
                    BossKit.Cue(AudioManager.SeaCue.ArmRise, BoatPos + Vector3.forward * 50f, 1.1f);
                }
                for (int i = 0; i < tips.Count; i++)
                {
                    float ang = (i / 8f) * Mathf.PI * 2f + 0.3f;
                    Vector3 surf = new Vector3(Mathf.Cos(ang) * (Lane + 12f), 0f, BoatZ + headZ + 10f + Mathf.Sin(ang) * 20f);
                    float k = t < 4.6f ? Mathf.SmoothStep(0f, 1f, (t - 2.8f) / 1.1f) : 1f - Mathf.SmoothStep(0f, 1f, (t - 4.6f) / 1.2f);
                    Vector3 inward = new Vector3(-surf.x, 0f, BoatZ + headZ - surf.z);
                    float visible = 20f + (i % 3) * 2.5f;
                    Emerge(tips[i], surf, inward, visible, 8f + 8f * Mathf.Sin(Time.time * 1.1f + i), (1f - k) * (visible + 6f),
                           ArmPose(1.4f + 0.5f * Mathf.Sin(Time.time * 1.3f + i), 7f, 0.5f, 2.2f));
                }
                yield return null;
            }
            foreach (Arm a in tips) Release(a);
            quiet = false;
        }

        // ------------------------------------------------------------------ phases

        public override IEnumerator Phase(int phase, BossDirector d)
        {
            if (head == null) Build(d);
            switch (phase)
            {
                case 0: yield return ArmsWake(d); break;
                case 1: yield return Sweeps(d); break;
                case 2: yield return InkAndEye(d); break;
                default: yield return Embraces(d); break;
            }
        }

        // ---- 1. The Arms Wake ----

        IEnumerator ArmsWake(BossDirector d)
        {
            quiet = true;
            int pairs = d.Rage > 0 ? 6 : 5;
            float warn = Telegraph * 1.2f + 1.4f;
            float gap = d.Rage > 0 ? 1.7f : 2.0f;
            // Every gate is somewhere new: a good step to one side of the last one (mostly zigzagging), so
            // no straight line runs through them and you have to steer for each.
            float edge = Lane * 0.38f;   // near enough the middle that an arm from either edge always reaches it
            float prev = Mathf.Clamp(BoatX, -edge, edge);
            float dir = prev > 1f ? -1f : prev < -1f ? 1f : (GameRandom.Encounter.Value < 0.5f ? -1f : 1f);
            int done = 0;
            for (int k = 0; k < pairs && Live(d); k++)
            {
                float shift = GameRandom.Encounter.Range(7.5f, 13f);
                if (Mathf.Abs(prev + dir * shift) > edge) dir = -dir;
                float gx = Mathf.Clamp(prev + dir * shift, -edge, edge);
                if (Mathf.Abs(gx - prev) < 6f) gx = Mathf.Clamp(prev - dir * shift, -edge, edge);
                prev = gx;
                if (GameRandom.Encounter.Value < 0.7f) dir = -dir;
                running.Add(d.StartCoroutine(Gate(d, k, pairs, warn, gx, () => done++)));
                yield return BossDirector.Pause(gap);
            }
            float end = Time.time + warn + 2f;
            while (done < pairs && Time.time < end && Live(d)) yield return null;
            quiet = false;
        }

        IEnumerator Gate(BossDirector d, int k, int pairs, float warn, float gx, System.Action finished)
        {
            float width = Mathf.Lerp(9f, 6.5f, k / (float)Mathf.Max(1, pairs - 1));
            float z = BoatZ + Tide * warn;
            Arm armL = TakeArm(), armR = TakeArm();
            var pair = new[] { armL, armR };
            float[] baseX = { -Lane - 2.5f, Lane + 2.5f };
            float[] reach = { (gx - width * 0.5f) - baseX[0], baseX[1] - (gx + width * 0.5f) };
            var lines = new Dots(d.Props, Red, 0.3f);
            var pts = new List<Vector3>();
            EventProps.Prop goldL = d.Props.Glow(new Vector3(gx - width * 0.5f, 0.5f, z), Gold, 0.7f, 0f, Vector3.zero, 1.6f, 0.6f, PropShape.Orb);
            EventProps.Prop goldR = d.Props.Glow(new Vector3(gx + width * 0.5f, 0.5f, z), Gold, 0.7f, 0f, Vector3.zero, 1.6f, 0.6f, PropShape.Orb);
            if (goldL != null) goldL.withTide = false;
            if (goldR != null) goldR.withTide = false;
            foreach (Arm a in pair) if (a != null) Show(a, true);
            BossKit.Cue(AudioManager.SeaCue.MediumSplash, new Vector3(0f, 0f, z), 0.9f);
            BossKit.Cue(AudioManager.SeaCue.ArmRise, new Vector3(gx, 0f, z), 0.9f);
            float start = Time.time;
            const float RiseTime = 0.7f, SlamTime = 0.32f, LieTime = 0.45f, SinkTime = 0.7f;
            bool struck = false, splashed = false;
            while (Live(d))
            {
                float el = Time.time - start, dt = Time.deltaTime;
                z -= Tide * dt;
                float left = warn - el;
                if (left < -(LieTime + SinkTime)) break;
                // The landing lines (red, hotter as the slam nears) and the gate's gold lights.
                pts.Clear();
                if (left > 0f)
                {
                    for (int s = 0; s < 2; s++)
                    {
                        float from = s == 0 ? -Lane : gx + width * 0.5f + 0.6f, to = s == 0 ? gx - width * 0.5f - 0.6f : Lane;
                        for (float x = from; x <= to; x += 1.25f) pts.Add(new Vector3(x, Water(new Vector3(x, 0f, z)) + 0.12f, z));
                    }
                    if (left < 0.5f) lines.Recolor(RedLocked);
                }
                lines.Show(pts);
                if (goldL != null && goldL.Alive) goldL.t.position = new Vector3(gx - width * 0.5f, 0.6f, z);
                if (goldR != null && goldR.Alive) goldR.t.position = new Vector3(gx + width * 0.5f, 0.6f, z);
                // The arms: rise up out of the deep at the lane edges and rear up, arching in over the lane
                // with a colour wave running down them, then fold over at the waterline and slam down
                // across the water to the gate, lie there a moment and slide back under.
                for (int s = 0; s < 2; s++)
                {
                    Arm a = pair[s];
                    if (a == null) continue;
                    Vector3 surf = new Vector3(baseX[s], 0f, z);
                    Vector3 inward = new Vector3(s == 0 ? 1f : -1f, 0f, 0f);
                    float visible = reach[s] - FoldRadius;
                    float bend, under = 0f;
                    TentacleRig.Pose pose;
                    if (el < RiseTime)
                    {
                        float k2 = Mathf.SmoothStep(0f, 1f, el / RiseTime);
                        bend = 10f; under = (1f - k2) * (visible + 6f);
                        pose = ArmPose(0.9f, 6f, 0.4f, 2.5f);
                    }
                    else if (left > SlamTime)
                    {
                        bend = 10f + 5f * Mathf.Sin(Time.time * 2.3f + s);
                        pose = ArmPose(1.3f + 0.3f * Mathf.Sin(Time.time * 5f + s), 7f, 0.35f, 4f);
                        a.rig.Wave = Mathf.Repeat(el * 1.6f, 1.25f) - 0.1f;
                    }
                    else if (left > 0f)
                    {
                        float k2 = 1f - left / SlamTime;
                        bend = Mathf.Lerp(10f, 92f, k2 * k2);
                        pose = TentacleRig.Pose.Lerp(ArmPose(1.3f, 7f, 0.3f, 4f), ArmPose(0.03f, 2f, 0.05f, 2f), k2);
                        a.rig.Wave = -1f;
                    }
                    else if (left > -LieTime)
                    {
                        bend = 92f;
                        pose = ArmPose(0.04f, 2.5f + Mathf.Sin(Time.time * 7f), 0.1f, 3f);
                    }
                    else
                    {
                        float k2 = Mathf.Clamp01((-left - LieTime) / SinkTime);
                        bend = Mathf.Lerp(92f, 100f, k2); under = k2 * 4f;
                        pose = ArmPose(0.2f, 4f, 0.1f, 3f);
                    }
                    Emerge(a, surf, inward, visible, bend, under, pose);
                    if (!struck && left < SlamTime * 0.4f && left > -LieTime && a.rig.Hits(BoatPos, 0.6f) && Strike(d, 0.2f)) struck = true;
                }
                if (left <= 0f && !splashed)
                {
                    splashed = true;
                    lines.Clear();
                    for (int s = 0; s < 2; s++)
                        for (int i = 1; i <= 4; i++) Splash(new Vector3(Mathf.Lerp(baseX[s], s == 0 ? gx - width * 0.5f : gx + width * 0.5f, i / 4f), 0f, z), 3.6f);
                    BossMoves.Rumble(0.5f);
                    BossKit.Cue(AudioManager.SeaCue.BigSplash, new Vector3(gx, 0f, z), 1f);
                    BossKit.Cue(AudioManager.SeaCue.Slam, new Vector3(gx, 0f, z), 0.8f);
                }
                // Warn while the boat is not in the gate.
                if (left > 0f)
                {
                    float bx = BoatX;
                    float out_ = bx < gx - width * 0.5f ? (gx - width * 0.5f) - bx : bx > gx + width * 0.5f ? bx - (gx + width * 0.5f) : 0f;
                    if (out_ > 0f) BossDirector.Warn(new Vector3(bx, 0f, z), Mathf.Clamp01(el / warn), left, out_ + 0.8f);
                }
                yield return null;
            }
            lines.Clear();
            d.Props.Kill(goldL); d.Props.Kill(goldR);
            foreach (Arm a in pair) Release(a);
            finished();
        }

        // ---- 2. The Sweep ----

        IEnumerator Sweeps(BossDirector d)
        {
            quiet = true;
            float side = Mathf.Abs(BoatX) > 2f ? Mathf.Sign(BoatX) : (GameRandom.Encounter.Value < 0.5f ? -1f : 1f);
            yield return Sweep(d, new[] { side });
            yield return BossDirector.Pause(0.7f);
            if (Live(d)) yield return Sweep(d, new[] { -side });
            yield return BossDirector.Pause(0.7f);
            if (Live(d)) yield return Sweep(d, new[] { -1f, 1f });
            quiet = false;
        }

        IEnumerator Sweep(BossDirector d, float[] sides)
        {
            int n = sides.Length;
            bool both = n > 1;
            float warn = Telegraph * 1.3f + 1.2f;
            float sweepTime = d.Rage > 0 ? 0.75f : 0.9f;
            float gapWidth = Mathf.Lerp(8f, 6f, AttackDirector.Heat);
            var arm = new Arm[n];
            var reach = new float[n];
            var lastPhi = new float[n];
            var arcs = new Dots[n];
            var posts = new EventProps.Prop[n];
            var pts = new List<Vector3>();
            AttackDirector.AimMode mode = BossMoves.PickAim();
            float gapX = Mathf.Clamp(SeaEventDirector.AimX(warn, mode), -Lane + gapWidth * 0.5f + 1f, Lane - gapWidth * 0.5f - 1f);
            for (int i = 0; i < n; i++)
            {
                arm[i] = TakeArm();
                if (arm[i] != null) Show(arm[i], true);
                arcs[i] = new Dots(d.Props, Red, 0.28f);
                posts[i] = d.Props.Column(new Vector3(0f, 0f, BoatZ), Gold, 0.3f, 3.2f, 0f);
                if (posts[i] != null) posts[i].withTide = false;
            }
            float start = Time.time;
            bool locked = false, struck = false;
            BossKit.Cue(AudioManager.SeaCue.WaveSweep, BoatPos, 0.9f);
            while (Live(d))
            {
                float el = Time.time - start;
                float left = warn - el;
                if (left < -(sweepTime + 0.9f)) break;
                float rowZ = BoatZ + 2f;
                // The reach follows you (or the middle gap follows you) until the caution sign shows.
                if (!locked)
                {
                    AttackDirector a = AttackDirector.Instance;
                    float escapeNow = both ? gapWidth * 0.5f : 3.5f;
                    if (a != null && left <= a.CautionWindow(escapeNow)) locked = true;
                    float aim = SeaEventDirector.AimX(Mathf.Max(0.1f, left), mode);
                    if (both) gapX = Mathf.MoveTowards(gapX, Mathf.Clamp(aim, -Lane + gapWidth * 0.5f + 1f, Lane - gapWidth * 0.5f - 1f), 8f * Time.deltaTime);
                    for (int i = 0; i < n; i++)
                    {
                        float bx = sides[i] * (Lane + 1.5f);
                        float want = both ? Mathf.Abs((gapX - sides[i] * gapWidth * 0.5f) - bx) : Mathf.Abs(aim - bx) + 3.5f;
                        want = Mathf.Clamp(want, 6f, Lane + 6f);   // never the whole lane: the far side is always out of reach
                        reach[i] = el < 0.05f ? want : Mathf.MoveTowards(reach[i], want, 10f * Time.deltaTime);
                    }
                }
                for (int i = 0; i < n; i++)
                {
                    float s = sides[i];
                    Vector3 basePos = new Vector3(s * (Lane + 1.5f), 0f, rowZ);
                    basePos.y = Water(basePos) + 0.15f;
                    Vector3 inward = new Vector3(-s, 0f, 0f);
                    // The reach: a red arc on the water and a gold post where it ends on your row.
                    if (left > 0f)
                    {
                        pts.Clear();
                        int count = Mathf.Clamp(Mathf.RoundToInt(reach[i] * Mathf.PI / 1.6f), 8, 28);
                        for (int j = 0; j <= count; j++)
                        {
                            float phi = j / (float)count * Mathf.PI;
                            Vector3 q = basePos + (Mathf.Cos(phi) * Vector3.forward + Mathf.Sin(phi) * inward) * reach[i];
                            q.y = Water(q) + 0.12f;
                            pts.Add(q);
                        }
                        arcs[i].Show(pts);
                        if (locked) arcs[i].Recolor(RedLocked);
                    }
                    else arcs[i].Show(new List<Vector3>());
                    if (posts[i] != null && posts[i].Alive) posts[i].t.position = new Vector3(basePos.x + inward.x * (reach[i] + 0.8f), 0f, rowZ);
                    Arm a = arm[i];
                    if (a == null) continue;
                    // Surfaces along the lane edge pointing ahead (out of the deep, folded flat at the
                    // waterline), a colour wave running down it; then sweeps round across your row to point
                    // behind; then slides under.
                    float visible = reach[i] - FoldRadius;
                    float phiNow, under = 0f;
                    TentacleRig.Pose pose;
                    if (left > 0f)
                    {
                        phiNow = -0.08f + 0.05f * Mathf.Sin(Time.time * 3f);
                        under = (1f - Mathf.SmoothStep(0f, 1f, el / 0.6f)) * 4f;
                        a.rig.Wave = Mathf.Repeat(el * 1.8f, 1.25f) - 0.1f;
                        pose = ArmPose(0.05f, 3f + Mathf.Sin(Time.time * 4f), 0.12f, 3f);
                    }
                    else
                    {
                        float k = Mathf.Clamp01(-left / sweepTime);
                        phiNow = Mathf.SmoothStep(0f, 1f, k) * Mathf.PI;
                        a.rig.Wave = -1f;
                        pose = ArmPose(0.03f, 2f, 0.06f, 2f);
                        if (k >= 1f) under = Mathf.Clamp01((-left - sweepTime) / 0.8f) * 3f;
                        // Hit if the arm swept past the boat this frame and the boat is within its reach
                        // (worked out from angles, so a fast sweep can't skip over the boat between frames).
                        Vector3 rel = BoatPos - basePos; rel.y = 0f;
                        float phiBoat = Mathf.Atan2(Vector3.Dot(rel, inward), Vector3.Dot(rel, Vector3.forward));
                        if (!struck && phiBoat > lastPhi[i] && phiBoat <= phiNow + 0.02f && rel.magnitude < reach[i] + 0.7f && Strike(d, 0.2f)) struck = true;
                    }
                    lastPhi[i] = Mathf.Max(0f, phiNow);
                    Vector3 dir = Mathf.Cos(phiNow) * Vector3.forward + Mathf.Sin(phiNow) * inward;
                    Emerge(a, basePos, dir, visible, 90f, under, pose);
                    if (left > 0f)
                    {
                        float dist = Mathf.Abs(BoatX - basePos.x);
                        if (dist < reach[i] + 0.6f) BossDirector.Warn(new Vector3(BoatX, 0f, rowZ), Mathf.Clamp01(el / warn), left + sweepTime * 0.5f, reach[i] + 0.8f - dist);
                    }
                }
                yield return null;
            }
            for (int i = 0; i < n; i++) { arcs[i].Clear(); d.Props.Kill(posts[i]); Release(arm[i]); }
        }

        // ---- 3. Ink and the Eye ----

        IEnumerator InkAndEye(BossDirector d)
        {
            quiet = true;
            inkWant = 1f;
            Hint(d, "It hides in its ink. Watch for the red paths");
            yield return BossDirector.Pause(2f);
            OctopusCreatures.Prewarm();
            // Den arms out of the dark, and ringlets hunting.
            for (int i = 0; i < 4; i++)
            {
                Octopus o = OctopusCreatures.Spawn(Octopus.Kind.Reacher, new Vector3(0f, 0f, SeaEventDirector.SpawnZ));
                if (o != null) { o.BeginReacher(1, 0.4f + i * 1.8f); minions.Add(o); }
            }
            int ringlets = d.Rage > 0 ? 5 : 4;
            for (int i = 0; i < ringlets; i++)
            {
                Octopus o = OctopusCreatures.Spawn(Octopus.Kind.Ringlet, new Vector3(GameRandom.Encounter.Range(-Lane, Lane), 0f, SeaEventDirector.SpawnZ - 30f + i * 9f));
                if (o != null) { o.BeginRinglet((i % 3 - 1) * 2.8f); minions.Add(o); }
            }
            float end = Time.time + 14f;
            while (Time.time < end && Live(d))
            {
                bool any = false;
                foreach (Octopus o in minions) if (o != null && o.isActiveAndEnabled && o.kind == Octopus.Kind.Reacher) { any = true; break; }
                if (!any) break;
                yield return null;
            }
            if (!Live(d)) yield break;
            // The eye surfaces beside you: the one time light can reach it (the ringlets slip away first).
            foreach (Octopus o in minions) if (o != null && o.isActiveAndEnabled && !o.IsStunned) o.SendAway(BoatPos);
            headUpWant = 0f;
            yield return BossDirector.Pause(1.3f);
            float side = BoatX > 0f ? -1f : 1f;
            // Close beside you and a little ahead, where you can see it (the ink thins so the eye shows).
            headX = wantX = Mathf.Clamp(BoatX + side * 17f, -Lane, Lane);
            headZ = wantZ = 22f;
            headUpWant = 1f;
            inkWant = 0.55f;
            Splash(new Vector3(headX, 0f, BoatZ + headZ), 10f);
            BossMoves.Rumble(0.5f);
            BossKit.Cue(AudioManager.SeaCue.BigSplash, new Vector3(headX, 0f, BoatZ + headZ), 1.1f);
            yield return BossDirector.Pause(1f);
            if (HudView.Instance != null) HudView.Instance.Popup("<color=#FFD27A>ITS EYE IS UP!</color>  Stun it");
            if (eyeBody != null) eyeBody.open = true;
            BossKit.Cue(AudioManager.SeaCue.EyeOpen, new Vector3(headX, 0f, BoatZ + headZ), 1f);
            float shut = Time.time + 5f;
            while (Time.time < shut && Live(d)) yield return null;
            if (eyeBody != null) eyeBody.open = false;
            headUpWant = 0f;
            yield return BossDirector.Pause(1.4f);
            headX = wantX = 0f;
            headZ = wantZ = Ahead + 10f;
            wantZ = Ahead;
            headUpWant = 1f;
            inkWant = 0f;
            yield return BossDirector.Pause(1.5f);
            quiet = false;
        }

        public override void Stunned(BossDirector d)
        {
            // Only the eye can be stunned: it flinches shut and shakes loose some light.
            lid = 1f;
            if (eyeBody != null && OrbSpawner.Instance != null) OrbSpawner.Instance.SpawnDrop(BoatPos + new Vector3(0f, 0f, 4f), 4);
            if (head != null) AbilityFx.Flare(eye != null ? eye.transform.position : head.position, 4f, new Color(2.4f, 1.8f, 0.6f), 0.4f);
        }

        // ---- 4. The Embrace ----

        IEnumerator Embraces(BossDirector d)
        {
            quiet = true;
            float side = BoatX > 0f ? -1f : 1f;   // the first way out is toward the open water
            yield return Embrace(d, side);
            yield return BossDirector.Pause(0.6f);
            if (Live(d)) yield return Embrace(d, -side);
            if (d.Rage > 0 && Live(d)) { yield return BossDirector.Pause(0.5f); yield return Embrace(d, side); }
            yield return BossDirector.Pause(0.4f);
            if (Live(d)) yield return GreatSlam(d);
            quiet = false;
        }

        IEnumerator Embrace(BossDirector d, float openSide)
        {
            const int Slots = 10;
            const float R0 = 12f, REnd = 2.4f, RiseTime = 0.8f, HalfGap = 18f;
            float close = (Telegraph * 1.6f + 2.4f) * (d.Rage > 0 ? 0.8f : 1f);
            float cx = BoatX;
            float openBase = openSide > 0f ? 0f : 180f;
            var ring = new Arm[Slots];
            // Each arm a little off its slot, its own height and its own lean, so the ring reads as one
            // animal closing its arms rather than a fence of posts.
            var jitter = new float[Slots];
            var tall = new float[Slots];
            var lean = new float[Slots];
            for (int i = 1; i < Slots; i++)
            {
                ring[i] = TakeArm();
                if (ring[i] != null) Show(ring[i], true);
                jitter[i] = GameRandom.Encounter.Range(-7f, 7f);
                tall[i] = GameRandom.Encounter.Range(-1.5f, 2.5f);
                lean[i] = GameRandom.Encounter.Range(-0.3f, 0.3f);
            }
            var web = new Dots(d.Props, Red, 0.26f);
            var pts = new List<Vector3>();
            EventProps.Prop goldA = d.Props.Glow(BoatPos, Gold, 0.75f, 0f, Vector3.zero, 1.6f, 0.6f, PropShape.Orb);
            EventProps.Prop goldB = d.Props.Glow(BoatPos, Gold, 0.75f, 0f, Vector3.zero, 1.6f, 0.6f, PropShape.Orb);
            if (goldA != null) goldA.withTide = false;
            if (goldB != null) goldB.withTide = false;
            BossKit.Cue(AudioManager.SeaCue.BigSplash, BoatPos, 1f);
            float start = Time.time;
            bool struck = false, shut = false;
            while (Live(d))
            {
                float el = Time.time - start;
                float t = el - RiseTime;
                float left = close - t;
                if (left < -1.2f) break;
                float R = t <= 0f ? R0 : Mathf.Lerp(R0, REnd, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / close)));
                float openAt = openBase + 30f * Mathf.Sin(el * 0.9f);
                Vector3 c = new Vector3(cx, 0f, BoatZ);
                // The boat, relative to the ring.
                Vector3 rel = BoatPos - c; rel.y = 0f;
                float rB = rel.magnitude;
                float aB = Mathf.Atan2(rel.z, rel.x) * Mathf.Rad2Deg;
                bool inOpening = Mathf.Abs(Mathf.DeltaAngle(aB, openAt)) < HalfGap;
                // The arms come up out of the sea round the ring, one after another, and arch in over you,
                // tips coiled, each writhing on its own and leaning further in as the ring tightens; at the
                // end they fold down over the middle, coiling, like a hand closing. The web between them glows red.
                for (int i = 1; i < Slots; i++)
                {
                    Arm a = ring[i];
                    if (a == null) continue;
                    float ang = (openAt + i * 360f / Slots + jitter[i]) * Mathf.Deg2Rad;
                    Vector3 radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 surf = c + radial * R;
                    float visible = 10f + tall[i];
                    float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((el - i * 0.045f) / RiseTime));
                    float wob = Mathf.Sin(Time.time * 1.7f + i * 1.3f);
                    float bend, under = (1f - rise) * (visible + 6f);
                    TentacleRig.Pose pose;
                    if (left > 0f)
                    {
                        float tight = Mathf.Clamp01(t / close);
                        bend = 16f + 16f * tight + 5f * wob;
                        pose = ArmPose(1.6f + 0.4f * wob, 8f, 0.35f, 3f);
                    }
                    else
                    {
                        float k = Mathf.Clamp01(-left / 0.3f);
                        bend = Mathf.Lerp(32f + 5f * wob, 100f, k * k);
                        pose = TentacleRig.Pose.Lerp(ArmPose(1.6f, 8f, 0.3f, 3f), ArmPose(0.8f, 10f, 0.15f, 2f), k);
                        if (-left > 0.6f) under = (-left - 0.6f) * 6f;
                    }
                    pose.side = lean[i];
                    Emerge(a, surf, -radial, visible, bend, under, pose);
                    a.rig.Wave = left > 0f && left < 1.2f ? Mathf.Repeat(el * 2.4f, 1.25f) - 0.1f : -1f;
                    if (!struck && el > RiseTime && left > -0.5f && a.rig.Hits(BoatPos, 0.4f) && Strike(d, 0.2f)) struck = true;
                }
                if (left > 0f)
                {
                    pts.Clear();
                    float from = openAt + HalfGap, span = 360f - 2f * HalfGap;
                    int count = Mathf.Clamp(Mathf.RoundToInt(R * span * Mathf.Deg2Rad / 1.4f), 10, 48);
                    for (int j = 0; j <= count; j++)
                    {
                        float ang = (from + span * j / count) * Mathf.Deg2Rad;
                        Vector3 q = c + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * R;
                        q.y = Water(q) + 0.12f;
                        pts.Add(q);
                    }
                    web.Show(pts);
                    if (left < 0.8f) web.Recolor(RedLocked);
                    float ga = (openAt - HalfGap) * Mathf.Deg2Rad, gb = (openAt + HalfGap) * Mathf.Deg2Rad;
                    if (goldA != null && goldA.Alive) goldA.t.position = c + new Vector3(Mathf.Cos(ga), 0f, Mathf.Sin(ga)) * R + Vector3.up * 0.6f;
                    if (goldB != null && goldB.Alive) goldB.t.position = c + new Vector3(Mathf.Cos(gb), 0f, Mathf.Sin(gb)) * R + Vector3.up * 0.6f;
                    // Touching the web is a hit (the opening is the way out).
                    if (!struck && el > RiseTime && !inOpening && Mathf.Abs(rB - R) < 0.8f && Strike(d, 0.18f)) struck = true;
                    if (rB < R) BossDirector.Warn(BoatPos, Mathf.Clamp01(t / close), left, R - rB + 1f);
                }
                else
                {
                    web.Show(new List<Vector3>());
                    if (goldA != null) { d.Props.Kill(goldA); goldA = null; }
                    if (goldB != null) { d.Props.Kill(goldB); goldB = null; }
                    // The ring slams shut on whatever is still inside.
                    if (!shut && left < -0.15f)
                    {
                        shut = true;
                        if (!struck && rB < R + 1f && Strike(d, 0.25f)) struck = true;
                        BossMoves.Rumble(0.5f);
                        Splash(c, R + 3f);
                    }
                }
                yield return null;
            }
            web.Clear();
            d.Props.Kill(goldA); d.Props.Kill(goldB);
            foreach (Arm a in ring) Release(a);
        }

        IEnumerator GreatSlam(BossDirector d)
        {
            // One great arm rises far ahead and comes down along the lane on a line that follows you, then locks.
            float warn = Telegraph * 1.3f + 1.5f;
            AttackDirector.AimMode mode = BossMoves.PickAim();
            var mark = new BossMoves.Mark(d, SeaEventDirector.AimX(warn, mode), 2.3f, 10f, Red, warn);   // as wide as the arm
            Arm a = TakeArm();
            if (a != null) Show(a, true);
            BossKit.Cue(AudioManager.SeaCue.WhaleSong, BoatPos + Vector3.forward * 30f, 0.8f);
            BossKit.Cue(AudioManager.SeaCue.ArmRise, BoatPos + Vector3.forward * 30f, 1f);
            float start = Time.time;
            bool struck = false, landed = false;
            while (Live(d))
            {
                float el = Time.time - start, left = warn - el;
                if (left < -1.1f) break;
                if (left > 0f)
                {
                    mark.Step();
                    AttackDirector director = AttackDirector.Instance;
                    if (director != null && left > director.CautionWindow(2.2f)) mark.Follow(left, mode); else mark.Lock();
                }
                if (a != null)
                {
                    // Rises out of the deep far ahead, rears back curling over the lane, then folds at the
                    // waterline and comes down along the mark toward you.
                    Vector3 surf = new Vector3(mark.at.x, 0f, mark.at.z + mark.rz + 3f);
                    float visible = mark.rz * 2f + 3f - FoldRadius;
                    float bend, under = 0f;
                    TentacleRig.Pose pose;
                    if (left > 0.3f)
                    {
                        under = (1f - Mathf.SmoothStep(0f, 1f, el / 0.8f)) * (visible + 6f);
                        bend = -10f + 3f * Mathf.Sin(Time.time * 2f);
                        pose = ArmPose(1f + 0.25f * Mathf.Sin(Time.time * 4f), 7f, 0.35f, 4f);
                        a.rig.Wave = Mathf.Repeat(el * 1.5f, 1.25f) - 0.1f;
                    }
                    else
                    {
                        float k = Mathf.Clamp01((0.3f - left) / 0.3f);
                        bend = Mathf.Lerp(-10f, 92f, k * k);
                        pose = TentacleRig.Pose.Lerp(ArmPose(1f, 7f, 0.3f, 4f), ArmPose(0.03f, 2.5f, 0.06f, 2f), k);
                        a.rig.Wave = -1f;
                        if (left < -0.5f) under = (-left - 0.5f) * 5f;
                    }
                    Emerge(a, surf, Vector3.back, visible, bend, under, pose);
                }
                if (!landed && left <= 0f)
                {
                    landed = true;
                    if (!struck && mark.Hits(BoatPos, 0.6f) && Strike(d, 0.25f)) struck = true;
                    mark.Close();
                    for (int i = -2; i <= 2; i++) Splash(new Vector3(mark.at.x, 0f, mark.at.z + i * 4f), 3f);
                    BossMoves.Rumble(0.7f);
                    BossKit.Cue(AudioManager.SeaCue.Slam, mark.at, 1.3f);
                }
                yield return null;
            }
            mark.Close();
            Release(a);
        }

        static void Hint(BossDirector d, string text)
        {
            if (VoyageHud.Instance != null && d.Current != null) VoyageHud.Instance.SetObjective(text, d.Current.Tint, 0f);
        }

        // ------------------------------------------------------------------ outro

        public override IEnumerator Outro(BossDirector d)
        {
            quiet = true;
            inkWant = 0f;
            if (eyeBody != null) eyeBody.open = false;
            if (head == null) yield break;
            // Calm blue, a last look at the boat, the pupil rounding out.
            moodLock = 1f;
            lidWant = 0f;
            float start = Time.time;
            while (Time.time - start < 1.6f)
            {
                pupil = Mathf.Lerp(0.18f, 0.95f, (Time.time - start) / 1.6f);
                yield return null;
            }
            // A cloud of glowing ink that bursts into motes, and a ring of orbs.
            Vector3 at = eye != null ? eye.transform.position : head.position;
            AbilityFx.Flare(at, 8f, new Color(0.6f, 1.8f, 3.6f), 0.6f);
            AbilityFx.Motes(at + Vector3.forward * -4f, 70, new Color(0.5f, 1.6f, 3.4f), 9f, 3f, 0.6f);
            Vector3 boat = BoatPos;
            for (int i = 0; i < 8; i++)
            {
                float ang = i / 8f * Mathf.PI * 2f;
                BossKit.Orb(boat + new Vector3(Mathf.Cos(ang) * 4.5f, 0f, 9f + Mathf.Sin(ang) * 4.5f), 1.5f);
            }
            BossKit.Cue(AudioManager.SeaCue.WhaleSong, at, 0.7f);
            yield return BossDirector.Pause(0.8f);
            // It sinks, the moon comes back, and argonauts surface round the boat.
            headUpWant = 0f;
            for (int i = 0; i < 4; i++)
            {
                float s = i % 2 == 0 ? -1f : 1f;
                ArgonautDrifter g = ArgonautDrifter.Spawn(boat + new Vector3(s * (2.6f + i), 0f, 26f + i * 6f));
                if (g != null) g.Ride(s, 3.5f + i);
            }
            yield return BossDirector.Pause(2.6f);
        }

        // ------------------------------------------------------------------ cleanup

        public override void Cleanup(BossDirector d)
        {
            foreach (Coroutine c in running) if (c != null) d.StopCoroutine(c);
            running.Clear();
            Vector3 from = BoatPos;
            foreach (Octopus o in minions) if (o != null && o.isActiveAndEnabled && !o.IsStunned) o.SendAway(from);
            minions.Clear();
            foreach (Arm a in arms) if (a.mount != null) Object.Destroy(a.mount.gameObject);
            arms.Clear();
            if (head != null) Object.Destroy(head.gameObject);
            head = null;
            if (eyeBody != null) Object.Destroy(eyeBody.gameObject);
            eyeBody = null;
            SkyController sky = SkyController.Instance;
            if (sky != null)
            {
                sky.eventDim = 0f; sky.eventFog = 0f;
                if (fogSet) sky.eventFogColor = fogWas;
            }
            LightVision.EventDarkness = 0f;
            quiet = false;
            built = false;
        }
    }
}
