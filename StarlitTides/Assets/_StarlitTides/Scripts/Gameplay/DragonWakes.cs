// DragonWakes: the Celestial Wyrm's own ability, from its second form on (SkinForms). It isn't a
// card: it has a key of its own (StarlitInput.PowerKey) and takes no slot.
//
// For 6 seconds (8 in the third form) the dragon wakes: it grows, lightning falls round it (gold, and fire in the third form), and
//   - creatures that hunt the boat flee (bosses don't: light can't stun them either)
//   - loose rocks in its way shatter, as with Breakwater, which it builds on (but pay no orb)
//   - orbs fly in from further off (Orb reads OrbPull)
// Islands, gates, waves and boss attacks still hurt. Starcall and Echo Lantern don't recharge it.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public class DragonWakes : Breakwater
    {
        public const string CardId = "dragon_wakes";

        public DragonWakes(AbilitySystem s) : base(s) { }
        public override string Id { get { return CardId; } }
        public override bool FromCard { get { return false; } }
        public override int HeldRank { get { return SkinForms.ButtonRank(CardId); } }
        public override int Key { get { return StarlitInput.PowerKey; } }
        public override bool Recharges { get { return false; } }
        public override bool Echoes { get { return false; } }

        /// <summary>How far off orbs are drawn to the boat while the dragon is awake (0: asleep).</summary>
        public static float OrbPull { get; private set; }

        Color Storm { get { return Rank >= 2 ? new Color(3f, 1.25f, 0.35f) : new Color(2.8f, 2f, 0.9f); } }
        const float FleeRadius = 22f, BoltLife = 0.22f;
        const int Bolts = 6, BoltPoints = 9;

        class Bolt { public LineRenderer line; public float age = 9f; }

        readonly List<Obstacle> near = new List<Obstacle>();
        readonly HashSet<Obstacle> scared = new HashSet<Obstacle>();   // since it woke: each counts once for the quest
        readonly List<Bolt> bolts = new List<Bolt>();
        int nextBolt;
        float strikeTimer, lookTimer;

        protected override Color Inside { get { return Storm; } }

        public override bool WouldCatch(Vector3 b)
        {
            int attacking;
            return left <= 0f && (AbilitySystem.CountHostile(b, FleeRadius, out attacking) >= 2 || attacking > 0 || InPath(BoatController.Instance, 0.9f) != null);
        }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = Rank >= 2 ? 75f : 90f;
            if (!playing) return;
            wait -= dt * Haste;
            MoveChunks(dt);
            FadeBolts(dt);
            Vector3 b = boat.transform.position;
            if (Called()) Wake(b, boat);
            if (left <= 0f) { OrbPull = 0f; return; }

            left -= dt;
            OrbPull = Rank >= 2 ? 13f : 10f;
            for (int i = 0; i < 3; i++)
            {
                Obstacle rock = InPath(boat, RamLead);
                if (rock == null) break;
                Strike(rock.transform.position);
                Smash(rock);
                SkinForms.Count(SkinForms.On.Shatter);
            }
            lookTimer -= dt;
            if (lookTimer <= 0f) { lookTimer = 0.15f; ScareAll(b); }

            // Lightning on the open water round it.
            strikeTimer -= dt;
            if (strikeTimer > 0f) return;
            strikeTimer = Random.Range(0.35f, 0.6f);
            float side = Random.value < 0.5f ? -1f : 1f;
            Strike(b + new Vector3(side * Random.Range(4f, 10f), 0f, Random.Range(-2f, 14f)));
            AbilityFx.Sparks(b + Vector3.up * 0.8f, 8, Storm, 4f, 0.5f, 0.16f);
        }

        public override bool TryBlock(Obstacle rock)
        {
            if (!base.TryBlock(rock)) return false;
            SkinForms.Count(SkinForms.On.Shatter);
            return true;
        }

        void Wake(Vector3 b, BoatController boat)
        {
            wait = cooldown;
            LastFired = Time.time;
            left = Rank >= 2 ? 8f : 6f;
            paid = true;   // (its rocks leave no orb)
            strikeTimer = 0.25f;
            lookTimer = 0f;
            scared.Clear();
            VesselFx look = boat.GetComponentInChildren<VesselFx>();
            if (look != null) look.Rouse(left);
            AbilityFx.Flare(b + Vector3.up, 8f, Storm, 0.45f);
            AbilityFx.Pillar(b, 20f, 1.8f, Storm * 0.7f, 0.7f);
            AbilityFx.Sparks(b + Vector3.up * 0.8f, 40, Storm, 9f, 0.6f, 0.22f);
            AbilitySystem.Ripple(b, 7f, 2f, 1.2f);
            if (HitFeedback.Instance != null) HitFeedback.Instance.Rumble(0.3f);
            Haptics.Play(Haptics.Kind.Heavy);
            if (HudView.Instance != null) HudView.Instance.Popup("The dragon wakes");
        }

        void ScareAll(Vector3 b)
        {
            near.Clear();
            foreach (DriftingObject thing in DriftingObject.Active)
            {
                Obstacle o = thing as Obstacle;
                if (o == null || !o.isActiveAndEnabled || !o.Stunnable || !(o.IsHostile || o.IsThreatening)) continue;
                Vector3 d = o.transform.position - b; d.y = 0f;
                if (d.magnitude - o.radius * 0.6f <= FleeRadius) near.Add(o);
            }
            foreach (Obstacle o in near)   // (one that leaves can change the active list)
            {
                Strike(Vector3.MoveTowards(o.transform.position, b, 1.5f + o.radius));
                o.Scare(b);
                if (scared.Add(o)) SkinForms.Count(SkinForms.On.Scare);
            }
        }

        // ------------------------------------------------------------------ lightning

        void Strike(Vector3 at)
        {
            at.y = AbilitySystem.WaterHeight(at);
            Bolt bolt;
            if (bolts.Count < Bolts) { bolt = new Bolt { line = NewLine() }; bolts.Add(bolt); }
            else { bolt = bolts[nextBolt]; nextBolt = (nextBolt + 1) % Bolts; }
            Vector3 top = at + new Vector3(Random.Range(-3f, 3f), 15f, Random.Range(-1f, 3f));
            for (int i = 0; i < BoltPoints; i++)
            {
                float t = i / (BoltPoints - 1f);
                Vector3 p = Vector3.Lerp(top, at, t);
                if (i > 0 && i < BoltPoints - 1) p += new Vector3(Random.Range(-0.8f, 0.8f), 0f, Random.Range(-0.4f, 0.4f));
                bolt.line.SetPosition(i, p);
            }
            bolt.age = 0f;
            bolt.line.gameObject.SetActive(true);
            AbilityFx.Flare(at + Vector3.up * 0.4f, 3f, Storm, 0.2f);
            AbilityFx.Sparks(at + Vector3.up * 0.2f, 10, Storm, 6f, 0.7f, 0.18f);
            AbilitySystem.Ripple(at, 2.2f, 1.2f, 0.7f);
        }

        LineRenderer NewLine()
        {
            var go = new GameObject("Dragon Bolt");
            go.transform.SetParent(sys.transform, false);
            LineRenderer l = go.AddComponent<LineRenderer>();
            l.sharedMaterial = AbilityFx.RibbonMaterial;
            l.useWorldSpace = true;
            l.positionCount = BoltPoints;
            l.widthCurve = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(1f, 0.3f));
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            l.receiveShadows = false;
            return l;
        }

        void FadeBolts(float dt)
        {
            foreach (Bolt b in bolts)
            {
                if (!b.line.gameObject.activeSelf) continue;
                b.age += dt;
                float k = 1f - b.age / BoltLife;
                if (k <= 0f) { b.line.gameObject.SetActive(false); continue; }
                Color c = Color.Lerp(Rank >= 2 ? new Color(1f, 0.45f, 0.12f) : new Color(1f, 0.75f, 0.35f), Color.white, k);
                c.a = k;
                b.line.startColor = b.line.endColor = c;
            }
        }

        public override void Hide()
        {
            base.Hide();
            OrbPull = 0f;
            foreach (Bolt b in bolts) if (b.line != null) b.line.gameObject.SetActive(false);
        }
    }
}
