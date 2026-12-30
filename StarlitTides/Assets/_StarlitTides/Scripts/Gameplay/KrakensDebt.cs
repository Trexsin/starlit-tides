// KrakensDebt: the Drowned Wanderer's own ability, from its second form on (SkinForms). It isn't a card: it
// has a key of its own (StarlitInput.PowerKey) and takes no slot.
//
// The kraken that sank the ship still owes it. An arm comes up beside the hunter that is the greatest
// danger, winds round it and drags it under for good; the third form sends two arms, for two hunters.
//   - one that is attacking goes first, then the nearest
//   - the hunter goes limp at once, so an attack is broken off the moment the key goes down
//   - guardians, rocks, waves and shoals are too much for it
// With no hunter in reach the key does nothing and costs nothing.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class KrakensDebt : Ability
    {
        public const string CardId = "krakens_debt";

        public KrakensDebt(AbilitySystem s) : base(s) { }
        public override string Id { get { return CardId; } }
        public override bool FromCard { get { return false; } }
        public override int HeldRank { get { return SkinForms.ButtonRank(CardId); } }
        public override int Key { get { return StarlitInput.PowerKey; } }
        public override bool Recharges { get { return false; } }
        public override bool Echoes { get { return false; } }

        const float Reach = 34f, Behind = 4f;                         // how far ahead and astern it can take one (metres)
        const float RiseTime = 0.3f, WindTime = 0.4f, HoldUntil = 1f, Gone = 2.7f;
        const float Length = 9f, Rooted = 2.6f;                       // the arm, and how much of it stays under water
        static readonly Color Ghost = new Color(0.45f, 2.4f, 1.3f);

        /// <summary>The ship's own colours: black weed-green skin with the ghost light of its lanterns in it.</summary>
        static readonly OctopusKit.Palette Skin = new OctopusKit.Palette
        {
            name = "KrakensDebt",
            skinDark = new Color(0.015f, 0.04f, 0.035f), pigment = new Color(0.07f, 0.2f, 0.13f),
            oral = new Color(0.32f, 0.42f, 0.32f), cups = new Color(0.74f, 0.84f, 0.68f),
            angry = new Color(0.4f, 2.9f, 1.4f), calm = new Color(0.4f, 2.9f, 1.4f), sucker = new Color(0.6f, 3.2f, 1.7f),
            cellSize = 0.15f, cellAmount = 0.8f, veins = 0.5f, veinScale = 0.55f, specks = 0.7f, cloudFreq = 0.3f, cloudSpeed = 0.5f,
            seamLight = 1.2f, seamBeads = 2.6f, subsurface = new Color(0.05f, 0.4f, 0.2f),
            rim = 0.5f, rimPower = 4f, iridescence = 0.15f, bump = 0.09f, suckerLight = 1.1f,
        };

        class Arm
        {
            public Transform mount;
            public TentacleRig rig;
            public Obstacle prey;
            public Vector3 at;            // the water over the hunter
            public Vector3 away;          // from the hunter to where the arm comes up
            public float age = 99f, size = 1f, bubbles;
            public bool wound, under;
        }

        readonly List<Arm> arms = new List<Arm>();
        readonly List<Obstacle> found = new List<Obstacle>();

        // Built when the voyage begins, not at the first press: making the arms takes a moment.
        protected override void OnGained() { while (arms.Count < HeldRank) arms.Add(NewArm(arms.Count)); }

        // ------------------------------------------------------------------ who it takes

        static bool CanTake(Obstacle o)
        {
            return o != null && o.isActiveAndEnabled && o.IsCreature && !(o is BossBody) && !(o is FlyingFish) && o.Stunnable && o.IsHostile;
        }

        static float Danger(Obstacle o, Vector3 b)
        {
            Vector3 d = o.transform.position - b; d.y = 0f;
            return d.magnitude - (o.IsThreatening ? 100f : 0f);
        }

        // Every hunter in reach, the greatest danger first.
        void Look(Vector3 b)
        {
            found.Clear();
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (!CanTake(o)) continue;
                Vector3 d = o.transform.position - b;
                if (d.z < -Behind || d.z > Reach || Mathf.Abs(d.x) > Reach * 0.6f) continue;
                found.Add(o);
            }
            found.Sort((p, q) => Danger(p, b).CompareTo(Danger(q, b)));
        }

        protected override bool CanCast()
        {
            if (BoatController.Instance == null) return false;
            Look(BoatController.Instance.transform.position);
            return found.Count > 0;
        }

        // An attack is on its way.
        public override bool WouldCatch(Vector3 b) { return HuntersWithin(b, 22f, 2); }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(45f, 40f);
            if (!playing) return;            // (cards, pause: the arms stay as they are)
            wait -= dt * Haste;
            Vector3 b = boat.transform.position;
            if (Called()) Collect(b);
            foreach (Arm a in arms) if (a.age < Gone) Pull(a, dt);
        }

        void Collect(Vector3 b)
        {
            Look(b);
            if (found.Count == 0) return;    // (it got away between the press and now: nothing is spent)
            wait = cooldown;
            LastFired = Time.time;
            int taken = Mathf.Min(Mathf.Min(Rank, arms.Count), found.Count);
            for (int i = 0; i < taken; i++)
            {
                Obstacle o = found[i];
                Seize(arms[i], o, b);
                o.DragUnder(b);
                SkinForms.Count(SkinForms.On.Drag);
            }
            found.Clear();
            Haptics.Play(Haptics.Kind.Heavy);
            if (HudView.Instance != null) HudView.Instance.Popup("Dragged under");
        }

        // ------------------------------------------------------------------ the arm

        Arm NewArm(int i)
        {
            var a = new Arm { mount = new GameObject("Kraken's Debt Arm").transform };
            a.mount.SetParent(sys.transform, false);
            a.rig = TentacleRig.Create(a.mount, new TentacleRig.Shape
            {
                length = Length, baseRadius = 0.62f, tipRadius = 0.07f, taper = 0.9f, joints = 34, sides = 12,
                suckerSize = 0.45f, suckerSpacing = 2.6f, suckerTo = 0.86f, seed = 610 + i,
            }, OctopusKit.MaterialFor(Skin));
            a.mount.gameObject.SetActive(false);
            return a;
        }

        void Seize(Arm a, Obstacle o, Vector3 b)
        {
            a.prey = o;
            a.at = o.transform.position;
            a.size = Mathf.Clamp(0.85f + o.radius * 0.22f, 0.95f, 1.6f);
            // It comes up on the far side, a little to the outside, so it is seen over the hunter and not in the lane.
            float side = a.at.x >= b.x ? 1f : -1f;
            a.away = new Vector3(side * 0.75f, 0f, 0.66f) * (0.75f * a.size + Mathf.Min(o.radius, 2.2f) * 0.45f);
            a.age = 0f; a.bubbles = 0f;
            a.wound = a.under = false;
            a.rig.timeOffset = Random.Range(0f, 20f);
            a.mount.gameObject.SetActive(true);
            Pull(a, 0f);
            Vector3 up = Surface(a.at + a.away);
            SplashFx.Play(up, 1.5f * a.size, 7f, false);
            AbilitySystem.Ripple(up, 4f * a.size, 2.4f, 0.9f);
            AbilityFx.Flare(up + Vector3.up, 4f * a.size, Ghost, 0.35f);
            AbilityFx.Sparks(up + Vector3.up * 0.4f, 22, Ghost, 7f, 0.6f, 0.2f);
        }

        static Vector3 Surface(Vector3 p) { p.y = AbilitySystem.WaterHeight(p); return p; }

        // Up in a rush, round the hunter, a moment's hold, then down with it.
        void Pull(Arm a, float dt)
        {
            a.age += dt;
            if (a.age >= Gone) { Drop(a); return; }
            if (a.prey != null && a.prey.isActiveAndEnabled) { a.at.x = a.prey.transform.position.x; a.at.z = a.prey.transform.position.z; }
            else { a.prey = null; a.at += Vector3.back * (OceanController.Instance != null ? OceanController.Instance.tideSpeed : 8f) * dt; }

            float rise = EaseOut(a.age / RiseTime);
            float wind = Mathf.SmoothStep(0f, 1f, (a.age - RiseTime * 0.6f) / WindTime);
            float down = Mathf.Max(0f, a.age - HoldUntil) / (Gone - HoldUntil);
            float tall = (Length - Rooted) * a.size;
            Vector3 root = Surface(a.at + a.away * Mathf.Lerp(1.5f, 1f, wind));
            root.y += -Rooted * a.size - tall * (1f - rise) - (tall + 1f) * down * down * (1.6f - 0.6f * down);
            a.mount.SetPositionAndRotation(root, Quaternion.LookRotation(Vector3.up, a.away));
            a.mount.localScale = Vector3.one * a.size;

            TentacleRig.Pose p = TentacleRig.Pose.Rest;
            p.root = Rooted / Length;
            p.curl = Mathf.Lerp(-0.5f, 2.5f, wind);
            p.tipCurl = Mathf.Lerp(-1.5f, 7.5f, wind);
            p.tipPower = 2f;
            p.wave = Mathf.Lerp(0.5f, 0.16f, wind);
            p.sway = 0.2f;
            p.waveSpeed = 3.2f;
            a.rig.pose = p;

            if (!a.wound && wind >= 0.8f)
            {
                a.wound = true;
                SplashFx.Play(Surface(a.at), 1.1f * a.size, 5f, false);
                AbilityFx.Motes(Surface(a.at) + Vector3.up * 0.6f, 8, Ghost, 1.4f, 1.6f, 0.36f);
            }
            if (!a.under && down > 0.45f)
            {
                a.under = true;
                Vector3 hole = Surface(a.at);
                SplashFx.Play(hole, 1.6f * a.size, 6f);
                AbilitySystem.Ripple(hole, 6f * a.size, 2.2f, 1.2f);
            }
            a.bubbles -= dt;
            if (a.bubbles > 0f || a.age < HoldUntil) return;
            a.bubbles = 0.1f;
            AbilityFx.Bubbles(Surface(a.at), 1.1f * a.size, 4);
        }

        void Drop(Arm a)
        {
            a.age = 99f;
            a.prey = null;
            a.mount.gameObject.SetActive(false);
        }

        public override void Hide() { foreach (Arm a in arms) Drop(a); }
    }
}
