// Moon Mirror and Bottled Light: the two abilities that ask for good sailing (see the list in Abilities.cs).
// Both work in a boss fight too, where stuns, pushes, charms and decoys don't.

using UnityEngine;

namespace StarlitTides
{
    // ------------------------------------------------------------------------ Moon Mirror
    // Active, and the one ability that is all timing. For a moment a disc of moonlight stands at the bow: an
    // attack that lands on it is turned back, and a creature gives up its hunt (as after any hit). A good
    // parry pays back half of the recharge, a press at the wrong moment costs all of it. A turned boss
    // strike also calms the boss a little.
    // The window is wider than a dash's 0.2 s, but the caution sign shows 0.6-1 s ahead (measured), so a press
    // the instant it appears is nearly always too early at rank 1, and mostly at rank 5. Rocks, islands and gates are not attacks: steer round those.
    // Eclipse: a longer window, and after a parry the mirror stands for another second.
    public class MoonMirror : Ability
    {
        public MoonMirror(AbilitySystem s) : base(s) { }
        public override string Id { get { return "moon_mirror"; } }

        static readonly Color Silver = new Color(1.1f, 1.35f, 1.9f);
        static readonly Color Corona = new Color(1.5f, 0.9f, 0.35f);
        const float ParryRefund = 0.5f;                   // of the full recharge
        const float BossCalm = 0.04f, MostCalm = 0.12f;   // a parry, and at most this much in one boss fight
        const float HoldAfter = 1f;                       // Eclipse
        const float Size = 3.6f;

        /// <summary>When an attack was last turned back (the AudioManager plays it instead of the plain block).</summary>
        public static float LastTurned { get; private set; } = -99f;

        GameObject disc;
        Material mat, rimMat;
        Light light;
        float open, shown, calmed;
        bool turned;

        float Window { get { return Evolved ? 0.5f : R(0.3f, 0.325f, 0.35f, 0.375f, 0.4f); } }

        // An attack is on its way. It says that one is coming, not when to press.
        public override bool WouldCatch(Vector3 b)
        {
            int attacking;
            AbilitySystem.CountHostile(b, 14f, out attacking);
            if (attacking > 0) return true;
            if (AttackDirector.Instance == null) return false;
            foreach (AttackDirector.Warning w in AttackDirector.Instance.Warnings)
            {
                Vector3 d = w.position - b; d.y = 0f;
                if (d.magnitude < 14f) return true;
            }
            return false;
        }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = Evolved ? 22f : R(36f, 34f, 32f, 30f, 28f);
            if (BossDirector.Instance == null || !BossDirector.Instance.Busy) calmed = 0f;
            Vector3 b = boat.transform.position;
            if (playing)
            {
                wait -= dt * Haste;
                if (open > 0f) open -= dt;
                if (Called())
                {
                    wait = cooldown;
                    LastFired = Time.time;
                    open = Window;
                    turned = false;
                    AbilitySystem.Ripple(b + Vector3.forward * 1.6f, 2f, 0.8f, 0.5f);
                }
            }

            // It is there exactly while it works, then fades quickly.
            shown = open > 0f ? 1f : Mathf.MoveTowards(shown, 0f, dt / 0.18f);
            if (shown <= 0f) { if (disc != null) disc.SetActive(false); return; }
            if (disc == null) Build();
            disc.SetActive(true);
            disc.transform.position = new Vector3(b.x, AbilitySystem.WaterHeight(b) + 1.2f + boat.Lift, b.z + 1.7f);
            disc.transform.localScale = new Vector3(Size, Size, 0.25f) * (0.85f + 0.15f * shown);
            Color c = Evolved ? Corona : Silver;
            mat.SetColor("_Color", c);
            rimMat.SetColor("_Color", c);
            mat.SetFloat(AbilitySystem.FadeId, shown);
            rimMat.SetFloat(AbilitySystem.FadeId, shown);
            light.intensity = 2.5f * shown;
        }

        void Build()
        {
            mat = sys.Glow(Silver, 0.05f, 0.9f, 1.4f, 0f, 0.5f);
            mat.SetFloat("_Iridescence", 0.35f);
            disc = sys.Shape("Moon Mirror", mat);
            rimMat = sys.Glow(Silver, 0.9f, 0.5f, 0f, 0f, 0.2f);
            Transform rim = PropLook.Child(disc.transform, "Moon Mirror Rim", PropMeshes.Ring, rimMat).transform;
            rim.localRotation = Quaternion.Euler(90f, 0f, 0f);   // the ring lies flat as built
            light = sys.PointLight(disc, new Color(0.75f, 0.85f, 1f), 8f, 0f);
        }

        // It goes up by itself as the next attack lands, for less time, and pays nothing back.
        public override bool Repeat(BoatController boat, float k)
        {
            float w = Window * k;
            if (open > 0f || AttackDirector.Instance == null || AttackDirector.Instance.SecondsToStrike > w * 0.5f) return false;
            open = w;
            turned = true;
            return true;
        }

        /// <summary>A strike of any kind (creature, boss, sea event), and not something the boat sailed into.</summary>
        static bool IsAttack(Obstacle o)
        {
            if (o is CourseObstacle) return o.GetComponentInChildren<ArmReach>() != null;   // an arm that grabs
            return !o.Breakable || !Breakwater.Solid(o);
        }

        public override bool TryBlock(Obstacle attack)
        {
            if (open <= 0f || attack.lightDamage <= 0f || !IsAttack(attack)) return false;
            if (!turned) wait = Mathf.Min(wait, cooldown * (1f - ParryRefund));
            turned = true;
            open = Evolved ? Mathf.Max(open, HoldAfter) : 0f;
            LastTurned = Time.time;

            BossDirector boss = BossDirector.Instance;
            bool atBoss = boss != null && boss.Busy;
            float calm = atBoss ? Mathf.Min(BossCalm, MostCalm - calmed) : 0f;
            if (calm > 0.001f) { calmed += calm; boss.AddCalm(calm); }
            else if (HudView.Instance != null) HudView.Instance.Popup("Turned back");

            BoatController boat = BoatController.Instance;
            if (boat != null)
            {
                Vector3 p = boat.transform.position;
                Vector3 back = attack.transform.position - p; back.y = 0f;
                if (back.sqrMagnitude < 0.5f) back = Vector3.forward;
                back.Normalize();
                Color c = (Evolved ? Corona : Silver) * 1.3f;
                AbilityFx.Flare(p + back * 1.5f + Vector3.up * 0.9f, 6f, c, 0.28f);
                AbilityFx.Sparks(p + back * 2f + Vector3.up * 0.8f, 30, c, 9f, 0.35f, 0.2f);
                for (int i = 1; i <= 5; i++)   // the light goes back the way the attack came
                    AbilityFx.Glow(p + back * (1.5f + i * 1.6f) + Vector3.up * 0.7f, 2.6f - i * 0.3f, c * 0.5f, 0.2f + i * 0.06f);
                AbilitySystem.Ripple(p + back * 2f, 4f, 1.5f, 0.8f);
            }
            if (HitFeedback.Instance != null) HitFeedback.Instance.Flash(0.25f, 0.3f);
            return true;
        }

        public override void Hide()
        {
            if (disc != null) disc.SetActive(false);
            open = shown = 0f;
        }
    }

    // ------------------------------------------------------------------------ Bottled Light
    // Active. An orb caught with a full lantern spills what doesn't fit. A bottle towed behind the boat keeps
    // half of that, until you pour it back. It has no recharge: only sailing with a full lantern fills it,
    // so it never makes light, it moves some from a good stretch to a bad one. Pouring takes only what fits.
    // Only orbs count: the big refills (a new zone, a calmed boss, prizes) would fill it for nothing.
    // Bottled Dawn: a bigger bottle that keeps all of it.
    public class BottledLight : Ability
    {
        public BottledLight(AbilitySystem s) : base(s) { }
        public override string Id { get { return "bottled_light"; } }

        static readonly Color Honey = new Color(1.25f, 0.6f, 0.1f);
        static readonly Color Dawn = new Color(1.25f, 0.4f, 0.28f);
        static readonly Color GlassTint = new Color(0.12f, 0.25f, 0.3f);
        const float Least = 0.02f;   // less than this isn't worth a press
        static Mesh bottleMesh;

        GuardedFloat stored;         // light, like the lantern's own
        GameObject bottle;
        Transform glow;
        Material glowMat;
        Light light;
        Vector3 at;
        float flash, poured;

        float Capacity { get { return Evolved ? 0.3f : R(0.1f, 0.125f, 0.15f, 0.175f, 0.2f); } }
        float Keeps { get { return Evolved ? 1f : 0.5f; } }

        /// <summary>How much light is in the bottle.</summary>
        public float Stored { get { return stored.Value; } }

        public override float Ready01 { get { return Mathf.Clamp01(stored.Value / Capacity); } }
        public override bool Usable { get { return stored.Value >= Least; } }
        public override bool Recharges { get { return false; } }
        public override bool Echoes { get { return false; } }
        public override void Echo() { }
        public override void Refund(float share) { }

        protected override void OnGained() { stored.Value = Capacity * 0.5f; at = Vector3.zero; }   // half full, so it is of use at once
        protected override void OnLost() { stored.Value = 0f; }

        static LightMeter Lantern { get { return GameManager.Instance != null ? GameManager.Instance.lightMeter : null; } }

        protected override bool CanCast()
        {
            LightMeter meter = Lantern;
            return Usable && meter != null && !meter.Burning && meter.Value < meter.MaxValue - Least;   // (From the Ashes takes in no light: it would be poured away)
        }

        public override bool WouldCatch(Vector3 b) { LightMeter m = Lantern; return m != null && !m.Burning && m.Value < 0.35f; }

        /// <summary>An orb brought more light than the lantern can hold.</summary>
        public void Spill(float light)
        {
            if (light <= 0f || stored.Value >= Capacity) return;
            stored.Value = Mathf.Min(Capacity, stored.Value + light * Keeps);
            flash = 1f;
        }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = 0.5f;   // only so one press can't pour twice
            if (playing)
            {
                wait -= dt;
                if (Called()) Pour(boat);
            }

            // It bobs along behind the boat, swinging out a little late in the turns.
            if (bottle == null) Build();
            Vector3 b = boat.transform.position;
            Vector3 want = b + new Vector3(1.3f, 0f, -2.5f);
            at = (at - want).sqrMagnitude > 100f ? want : Vector3.Lerp(at, want, 1f - Mathf.Exp(-dt * 5f));
            bottle.SetActive(true);
            bottle.transform.position = new Vector3(at.x, AbilitySystem.WaterHeight(at) + 0.12f, at.z);
            bottle.transform.rotation = Quaternion.Euler(62f + 7f * Mathf.Sin(Time.time * 1.9f), 12f * Mathf.Sin(Time.time * 1.1f), 0f);

            float full = Ready01;
            flash = Mathf.MoveTowards(flash, 0f, dt * 2.5f);
            glow.localScale = Vector3.one * (0.12f + 0.3f * full) * (1f + 0.25f * flash);
            glowMat.SetColor("_Color", (Evolved ? Dawn : Honey) * (0.6f + 0.4f * full + 0.4f * flash));
            glowMat.SetFloat(AbilitySystem.FadeId, full > 0.01f ? 1f : 0f);
            light.intensity = 1.6f * full + flash;
        }

        void Pour(BoatController boat)
        {
            LightMeter meter = Lantern;
            if (!CanCast()) return;
            float light = Mathf.Min(stored.Value, meter.MaxValue - meter.Value);
            stored.Value -= light;
            wait = cooldown;
            LastFired = Time.time;
            poured = light;
            Give(boat, meter, light);
        }

        // Part of the last pour again (at most 10%), once the lantern runs low. The bottle keeps what it has.
        const float MostAgain = 0.1f;
        public override bool Repeat(BoatController boat, float k)
        {
            LightMeter meter = Lantern;
            if (meter == null || !WouldCatch(boat.transform.position)) return false;
            Give(boat, meter, Mathf.Min(poured * k, MostAgain));
            return true;
        }

        void Give(BoatController boat, LightMeter meter, float light)
        {
            meter.Add(light);
            Vector3 p = boat.transform.position;
            Color c = Evolved ? Dawn : Honey;
            AbilityFx.Motes(at, 14, c * 0.8f, 0.8f, 1.8f, 0.3f);
            AbilityFx.Motes(p, 12, c * 0.8f, 1.4f, 1.4f, 0.3f);
            AbilityFx.Flare(p + Vector3.up * 0.8f, 5f, c, 0.35f);
            AbilitySystem.Ripple(p, 3f, 1f, 0.8f);
            if (HudView.Instance != null) HudView.Instance.Popup("+" + Mathf.RoundToInt(light * 100f) + "% light");
        }

        void Build()
        {
            if (bottleMesh == null)
            {
                var mb = new MeshBuilder(1);
                PropMeshes.Lathe(mb, new[]
                {
                    new Vector2(0f, -0.42f), new Vector2(0.24f, -0.4f), new Vector2(0.27f, -0.3f), new Vector2(0.27f, 0.12f),
                    new Vector2(0.2f, 0.25f), new Vector2(0.09f, 0.33f), new Vector2(0.09f, 0.5f), new Vector2(0.12f, 0.53f), new Vector2(0f, 0.55f),
                }, 14, 0f);
                bottleMesh = mb.ToMesh("Bottled Light");
            }
            bottle = new GameObject("Bottled Light");
            bottle.transform.SetParent(sys.transform, false);
            PropLook.Child(bottle.transform, "Glass", bottleMesh, sys.Glow(GlassTint, 0.08f, 1.1f, 0f, 0f, 0.2f));
            glowMat = sys.Glow(Honey, 1f, 0.6f, 0f, 0f, 0.5f);
            GameObject g = sys.Shape("Light", glowMat);
            glow = g.transform;
            glow.SetParent(bottle.transform, false);
            glow.localPosition = new Vector3(0f, -0.12f, 0f);
            g.SetActive(true);
            light = sys.PointLight(g, new Color(1f, 0.8f, 0.45f), 4f, 0f);
        }

        public override void Hide() { if (bottle != null) bottle.SetActive(false); }
    }
}
