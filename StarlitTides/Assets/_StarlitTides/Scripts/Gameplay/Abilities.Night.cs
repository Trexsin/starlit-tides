// Dark Lantern, Little Mimic and Tide Memory (see the list in Abilities.cs): hide, copy and undo.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    // ------------------------------------------------------------------------ Dark Lantern
    // Active. The lantern shuts for a few seconds, and whatever hunts the boat loses sight of it: every attack
    // (creature, boss or sea event) that aims in that time goes for where the boat was last seen
    // (AttackDirector.LoseSight). A glimmer marks that spot. It isn't a shield: steer away from there, or
    // the strike still lands. While it is shut, orbs give no light, so it is never free.
    // Midnight Sail: dark for longer, sooner again, and orbs still give their light.
    public class DarkLantern : Ability
    {
        public DarkLantern(AbilitySystem s) : base(s) { }
        public override string Id { get { return "dark_lantern"; } }

        /// <summary>The lantern is shut and takes in no light (Orb).</summary>
        public static bool Shut { get; private set; }

        static readonly Color Indigo = new Color(0.4f, 0.5f, 1.5f);
        static readonly Color Lure = new Color(2f, 1.3f, 0.55f);
        const float ShutTime = 0.12f, OpenTime = 0.35f, Earshot = 22f;
        GameObject lure;
        Material lureMat;
        Light lureLight;
        Vector3 seen;
        float left, moteTimer;

        float Seconds { get { return Evolved ? 4.5f : R(2.5f, 2.75f, 3f, 3.25f, 3.5f); } }

        // An attack is on its way.
        public override bool WouldCatch(Vector3 b)
        {
            int attacking;
            AbilitySystem.CountHostile(b, Earshot, out attacking);
            return attacking > 0 || (AttackDirector.Instance != null && AttackDirector.Instance.SecondsToStrike < 2f);
        }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = Evolved ? 20f : R(38f, 36f, 34f, 32f, 30f);
            if (playing)
            {
                wait -= dt * Haste;
                if (left > 0f && (left -= dt) <= 0f) Open(boat);
                if (Called())
                {
                    wait = cooldown;
                    LastFired = Time.time;
                    Close(boat, Seconds);
                }
            }
            bool dark = left > 0f;
            Shut = dark && !Evolved;
            if (boat.lightMeter != null) boat.lightMeter.Shutter = Mathf.MoveTowards(boat.lightMeter.Shutter, dark ? 1f : 0f, dt / (dark ? ShutTime : OpenTime));
            if (!dark) return;

            float flicker = 0.8f + 0.2f * Mathf.Sin(Time.time * 13f);
            lure.transform.position = new Vector3(seen.x, AbilitySystem.WaterHeight(seen) + 0.9f, seen.z);
            lure.transform.localScale = Vector3.one * 0.5f * flicker;
            lureMat.SetFloat(AbilitySystem.FadeId, Mathf.Clamp01(left / 0.4f));
            lureLight.intensity = 2f * flicker * Mathf.Clamp01(left / 0.4f);
            if (!playing) return;
            moteTimer -= dt;
            if (moteTimer > 0f) return;
            moteTimer = 0.09f;
            AbilityFx.Motes(boat.transform.position, 1, Indigo * 0.5f, 1.3f, 0.7f, 0.3f);
        }

        void Close(BoatController boat, float seconds)
        {
            left = seconds;
            seen = boat.transform.position; seen.y = 0f;
            AttackDirector.LoseSight(seen);
            if (lure == null)
            {
                lureMat = sys.Glow(Lure, 1.4f, 0.6f, 0f, 0f, 0.5f);
                lure = sys.Shape("Dark Lantern Lure", lureMat);
                lureLight = sys.PointLight(lure, new Color(1f, 0.72f, 0.4f), 6f, 0f);
            }
            lure.SetActive(true);
            AbilitySystem.Ripple(seen, 3f, 0.9f, 0.8f);
            AbilityFx.Motes(seen, 18, Indigo * 0.7f, 1.5f, 1.2f, 0.32f);
        }

        void Open(BoatController boat)
        {
            left = 0f;
            AttackDirector.Sight();
            if (lure != null) lure.SetActive(false);
            AbilityFx.Glow(boat.transform.position + Vector3.up * 0.8f, 3f, Lure * 0.4f, 0.35f);
        }

        // Dark once more, for part of the time.
        public override bool Repeat(BoatController boat, float k)
        {
            if (left > 0f || !WouldCatch(boat.transform.position)) return false;
            Close(boat, Seconds * k);
            return true;
        }

        public override void Hide()
        {
            if (left > 0f) { left = 0f; AttackDirector.Sight(); }
            Shut = false;
            if (lure != null && lure.activeSelf) lure.SetActive(false);
            BoatController boat = BoatController.Instance;
            if (boat != null && boat.lightMeter != null) boat.lightMeter.Shutter = 0f;
        }
    }

    // ------------------------------------------------------------------------ Little Mimic
    // Passive, and only of use next to an active ability. A tame mimic swims behind the boat and learns the
    // active ability used last. When there is trouble that ability is for, it does it once more, weaker
    // (Ability.Repeat). It then has to rest and to see an ability used again. It shows what it knows by
    // glowing in that card's colour.
    // Perfect Mimic: at full strength, and sooner.
    public class LittleMimic : Ability
    {
        public LittleMimic(AbilitySystem s) : base(s) { }
        public override string Id { get { return "little_mimic"; } }

        const float Watch = 1.5f;   // it lets the real one finish first
        static readonly Color Skin = new Color(1f, 0.55f, 0.75f);
        // Brighter than the wild Dumbo octopus, so a tame one is never taken for a threat.
        static readonly OctopusKit.Palette Coat = new OctopusKit.Palette
        {
            name = "Little Mimic",
            skinDark = new Color(0.85f, 0.42f, 0.62f), pigment = new Color(1f, 0.62f, 0.78f),
            oral = new Color(1f, 0.85f, 0.9f), cups = new Color(1f, 0.92f, 0.94f),
            angry = new Color(2.2f, 1.1f, 1.8f), calm = new Color(2.2f, 1.1f, 1.8f), sucker = new Color(2.2f, 1.2f, 1.8f),
            iris = new Color(2.2f, 2f, 1.4f), irisDeep = new Color(0.8f, 0.6f, 0.4f), rings = new Color(2f, 1f, 1.6f),
            cellSize = 0.06f, cellAmount = 0.3f, veins = 0f, specks = 0.8f, cloudStrength = 0.6f, iridescence = 0.6f,
            rim = 1.1f, scowl = 0f, bump = 0.02f, subsurface = new Color(1f, 0.4f, 0.6f),
        };
        OctopusModel model;
        Light light;
        MeshRenderer halo;
        Vector3 at;
        Ability learned;
        Color colour = Skin;
        float sawAt, hop;

        /// <summary>The ability it will repeat (null: none seen yet).</summary>
        public Ability Learned { get { return learned; } }
        float Strength { get { return Evolved ? 1f : R(0.5f, 0.55f, 0.6f, 0.65f, 0.7f); } }

        /// <summary>The player used an active ability.</summary>
        public void Saw(Ability a)
        {
            learned = a;
            sawAt = Time.time;
            colour = Cards.Find(a.Id).color;
            hop = Mathf.Max(hop, 0.5f);
        }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = Evolved ? 24f : R(40f, 37.5f, 35f, 32.5f, 30f);
            if (learned != null && learned.Rank <= 0) learned = null;   // that card was given up
            if (model == null) Build();
            if (playing)
            {
                wait -= dt * Haste;
                if (wait <= 0f && learned != null && Time.time - sawAt > Watch && learned.Repeat(boat, Strength)) Copied(boat);
            }

            Vector3 b = boat.transform.position, want = b + new Vector3(-1.7f, 0f, -2.2f);
            at = (at - want).sqrMagnitude > 100f ? want : Vector3.Lerp(at, want, 1f - Mathf.Exp(-dt * 4.5f));
            hop = Mathf.MoveTowards(hop, 0f, dt * 1.6f);
            Transform t = model.transform;
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            t.position = new Vector3(at.x, AbilitySystem.WaterHeight(at) + 0.12f + boat.Lift + 0.9f * Mathf.Sin(hop * Mathf.PI), at.z);
            t.rotation = Quaternion.Euler(0f, 8f * Mathf.Sin(Time.time * 0.9f) - (at.x - want.x) * 12f, 0f);
            model.LookAt(b + Vector3.up * 0.5f);

            bool set = learned != null && wait <= 0f;
            float glow = set ? 1f : 0.25f;
            model.Glow = glow;
            light.color = Color.Lerp(light.color, learned != null ? colour : Skin, 1f - Mathf.Exp(-dt * 6f));
            light.intensity = (set ? 2.2f : 0.5f) + hop;
            AbilityFx.SetHalo(halo, light.color * (set ? 0.35f : 0.08f));
        }

        void Copied(BoatController boat)
        {
            wait = cooldown;
            LastFired = Time.time;
            hop = 1f;
            Vector3 p = model.transform.position + Vector3.up * 0.4f;
            AbilityFx.Flare(p, 3f, colour, 0.3f);
            AbilityFx.Sparks(p, 16, colour * 1.4f, 5f, 0.7f, 0.18f);
            for (int i = 1; i <= 3; i++) AbilityFx.Glow(Vector3.Lerp(p, boat.transform.position + Vector3.up * 0.6f, i / 3f), 1.6f, colour * 0.5f, 0.25f + 0.08f * i);
            learned = null;
        }

        void Build()
        {
            OctopusKit.Spec spec = OctopusKit.SmallSpec("Little Mimic", 0.55f, Coat, 53);
            spec.armJoints = 12; spec.armSides = 6; spec.armDroop = 40f; spec.armLength = 1.5f; spec.eyeSize = 0.13f;
            model = OctopusKit.Build(spec, sys.transform);
            model.idleWrithe = 0.8f;
            GameObject lamp = new GameObject("Mimic Light");
            lamp.transform.SetParent(model.transform, false);
            lamp.transform.localPosition = Vector3.up * 0.35f;
            light = sys.PointLight(lamp, Skin, 4f, 0f);
            halo = AbilityFx.Halo(lamp.transform, 2.4f, Skin * 0.1f);
        }

        protected override void OnGained() { at = Vector3.one * 1000f; }
        protected override void OnLost() { learned = null; }
        public override void Hide() { if (model != null && model.gameObject.activeSelf) model.gameObject.SetActive(false); }
    }

    // ------------------------------------------------------------------------ Tide Memory
    // Active. The tide carries the boat back along its own wake to where it was three seconds ago, and gives
    // back the light that hits have cost it since. Only hits: light that faded, or orbs that were missed,
    // stay lost, so it undoes a mistake and never heals. It can't help once the light is out.
    // A folded boat of light shows where it would take you, while there is a hit to undo.
    // Turning Tide: five seconds, and sooner again.
    public class TideMemory : Ability
    {
        public TideMemory(AbilitySystem s) : base(s) { }
        public override string Id { get { return "tide_memory"; } }

        static readonly Color Violet = new Color(1.2f, 0.8f, 2.2f);
        const float Step = 0.05f, Longest = 5f, RewindTime = 0.35f, Safe = 0.6f, Moved = 2f;

        struct Mark { public float t; public Vector3 p; }
        readonly List<Mark> path = new List<Mark>();
        readonly List<Mark> hurts = new List<Mark>();   // p.x: the light it cost
        GameObject ghost;
        Material ghostMat;
        float clock, rewind = -1f, moteTimer;

        float Back { get { return Evolved ? 5f : 3f; } }

        /// <summary>The light hits have cost in the last few seconds.</summary>
        public float Lost
        {
            get
            {
                float sum = 0f;
                foreach (Mark h in hurts) if (h.t >= clock - Back) sum += h.p.x;
                return sum;
            }
        }

        public override void OnHurt(float amount, BoatController boat) { hurts.Add(new Mark { t = clock, p = new Vector3(amount, 0f, 0f) }); }

        public override bool WouldCatch(Vector3 b) { return Lost > 0f; }

        protected override bool CanCast()
        {
            BoatController boat = BoatController.Instance;
            if (boat == null || boat.IsAirborne || rewind >= 0f || path.Count == 0 || (boat.lightMeter != null && boat.lightMeter.Burning)) return false;
            Vector3 d = Where(clock - Back) - boat.transform.position; d.y = 0f;
            return Lost > 0f || d.magnitude > Moved;
        }

        // Where the boat was at that time (the oldest mark, if it hasn't been sailing that long).
        Vector3 Where(float t)
        {
            for (int i = path.Count - 1; i > 0; i--)
                if (path[i - 1].t <= t) return Vector3.Lerp(path[i - 1].p, path[i].p, Mathf.InverseLerp(path[i - 1].t, path[i].t, t));
            return path[0].p;
        }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = Evolved ? 50f : R(90f, 84f, 78f, 71f, 65f);
            if (playing)
            {
                wait -= dt * Haste;
                if (rewind >= 0f) Rewind(dt, boat);
                else
                {
                    clock += dt;
                    if (path.Count == 0 || clock - path[path.Count - 1].t >= Step) path.Add(new Mark { t = clock, p = boat.transform.position });
                    while (path.Count > 2 && path[1].t < clock - Longest) path.RemoveAt(0);
                    hurts.RemoveAll(h => h.t < clock - Longest);
                    if (Called() && CanCast()) Begin(boat);
                }
            }

            bool show = rewind < 0f && wait <= 0f && path.Count > 0 && Lost > 0f;
            if (!show) { if (ghost != null) ghost.SetActive(false); return; }
            if (ghost == null) Build();
            Vector3 g = Where(clock - Back);
            ghost.SetActive(true);
            ghost.transform.position = new Vector3(g.x, AbilitySystem.WaterHeight(g) + 0.1f, g.z);
            ghostMat.SetFloat(AbilitySystem.FadeId, 0.55f + 0.25f * Mathf.Sin(Time.time * 7f));
        }

        void Begin(BoatController boat)
        {
            wait = cooldown;
            LastFired = Time.time;
            rewind = 0f;
            float lost = Lost;
            hurts.Clear();
            boat.GrantInvulnerability(RewindTime + Safe);
            Give(boat, lost);
            AbilityFx.Flare(boat.transform.position + Vector3.up * 0.8f, 5f, Violet, 0.35f);
            AbilitySystem.Ripple(boat.transform.position, 4f, 1.2f, 0.9f);
        }

        static void Give(BoatController boat, float light)
        {
            if (light <= 0f || boat.lightMeter == null) return;
            boat.lightMeter.Add(light);
            if (HudView.Instance != null) HudView.Instance.Popup("<color=#C9A8FF>Undone</color>  +" + Mathf.RoundToInt(light * 100f) + "% light");
        }

        // Back along its own wake.
        void Rewind(float dt, BoatController boat)
        {
            rewind += dt / RewindTime;
            Vector3 p = Where(clock - Back * Mathf.SmoothStep(0f, 1f, rewind));
            boat.CarryTo(p);
            moteTimer -= dt;
            if (moteTimer <= 0f) { moteTimer = 0.03f; AbilityFx.Motes(boat.transform.position, 2, Violet * 0.7f, 0.8f, 0.8f, 0.3f); }
            if (rewind < 1f) return;
            rewind = -1f;
            path.Clear();
            AbilitySystem.Ripple(boat.transform.position, 3.5f, 1.4f, 0.8f);
            AbilityFx.Sparks(boat.transform.position + Vector3.up * 0.4f, 24, Violet, 5f, 0.6f, 0.2f);
        }

        // The mimic remembers less: the next hit, or part of it.
        public override bool Repeat(BoatController boat, float k)
        {
            float lost = Lost;
            if (rewind >= 0f || lost <= 0f || (boat.lightMeter != null && boat.lightMeter.Burning)) return false;
            for (int i = 0; i < hurts.Count; i++) { Mark h = hurts[i]; h.p.x *= 1f - k; hurts[i] = h; }
            Give(boat, lost * k);
            return true;
        }

        void Build()
        {
            ghostMat = sys.Glow(Violet, 0.12f, 0.6f, 0f, 0f, 0.3f);
            ghost = new GameObject("Tide Memory");
            ghost.transform.SetParent(sys.transform, false);
            PropLook.Child(ghost.transform, "Boat", PaperDouble.Folded, ghostMat).transform.localScale = Vector3.one * 1.7f;
        }

        protected override void OnGained() { path.Clear(); hurts.Clear(); }

        public override void Hide()
        {
            if (ghost != null && ghost.activeSelf) ghost.SetActive(false);
            rewind = -1f;
            if (path.Count > 0) path.Clear();
            if (hurts.Count > 0) hurts.Clear();
        }
    }
}
