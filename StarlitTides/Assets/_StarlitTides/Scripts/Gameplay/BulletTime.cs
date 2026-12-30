// BulletTime: the Night Blade's own ability, from its second form on (SkinForms). It isn't a card and
// has no key: it sets itself off when an attack is about to land on the boat (a creature's, a boss's or
// a sea event's, never a rock: AttackDirector.SecondsToStrike).
//
// For 1.2 seconds of the player's time (1.6 in the third form) the whole sea runs at a third of its
// speed while the boat steers and dashes at full speed (BoatController uses Pace). It blocks nothing:
// a captain who stays put is still hit.

using UnityEngine;

namespace StarlitTides
{
    public class BulletTime : Ability
    {
        public const string CardId = "bullet_time";

        public BulletTime(AbilitySystem s) : base(s) { }
        public override string Id { get { return CardId; } }
        public override bool FromCard { get { return false; } }
        public override int HeldRank { get { return SkinForms.ButtonRank(CardId); } }
        public override int Key { get { return -1; } }
        public override bool Recharges { get { return false; } }
        public override bool Echoes { get { return false; } }

        const float Slow = 0.35f;            // the sea's speed
        const float Before = 0.45f;          // seconds before the strike lands that it begins
        const float EaseIn = 0.08f, EaseOutTime = 0.3f;
        static readonly Color Neon = new Color(1.6f, 0.5f, 2.6f);

        static bool active;
        float left, age;                     // in the player's seconds
        bool hit;                            // the boat was hit while it ran
        bool told;                           // its name is shown once a voyage

        public static bool Active { get { return active; } }

        /// <summary>How much faster the boat's own movement runs than the slowed sea (1: no Bullet Time).</summary>
        public static float Pace { get { return active && Time.timeScale > 0f ? Mathf.Clamp(1f / Time.timeScale, 1f, 1f / Slow) : 1f; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { active = false; }

        protected override void OnGained() { told = false; BoatController.OnHit -= HandleHit; BoatController.OnHit += HandleHit; }

        void HandleHit(Obstacle o) { hit = true; }

        public override void Tick(float dt, bool playing, BoatController boat)
        {
            cooldown = R(40f, 30f);
            if (!playing) return;            // (cards, pause: it goes on where it was)
            if (!active)
            {
                wait -= dt * Haste;
                if (wait <= 0f && Danger(boat)) Begin(boat);
                return;
            }

            float real = Time.timeScale > 0f ? dt / Time.timeScale : 0f;
            age += real;
            left -= real;
            if (left <= 0f && !boat.IsDashing) { End(); if (!hit) SkinForms.Count(SkinForms.On.Slowed); return; }   // (a dash is let finish)
            float pull = Mathf.Min(Mathf.Clamp01(age / EaseIn), left <= 0f ? 0.1f : Mathf.Clamp01(left / EaseOutTime + 0.1f));
            TimeEffects.Set(TimeEffect.BulletTime, Mathf.Lerp(1f, Slow, pull));
        }

        static bool Danger(BoatController boat)
        {
            AttackDirector attacks = AttackDirector.Instance;
            return attacks != null && attacks.SecondsToStrike < Before && !boat.IsInvulnerable && !boat.IsDashing && !boat.IsHeld;
        }

        void Begin(BoatController boat)
        {
            active = true;
            wait = cooldown;
            LastFired = Time.time;
            left = R(1.2f, 1.6f);
            age = 0f;
            hit = false;
            Vector3 p = boat.transform.position + Vector3.up * 0.7f;
            AbilityFx.Flare(p, 6f, Neon, 0.25f);
            AbilityFx.Sparks(p, 24, Neon, 7f, 0.4f, 0.14f);
            AbilitySystem.Ripple(boat.transform.position, 6f, 1.6f, 1.2f);
            Haptics.Play(Haptics.Kind.Light);
            if (!told && HudView.Instance != null) HudView.Instance.Popup("Bullet time");
            told = true;
        }

        void End()
        {
            if (!active) return;
            active = false;
            TimeEffects.Clear(TimeEffect.BulletTime);
        }

        public override void Hide() { End(); }
        protected override void OnLost() { End(); BoatController.OnHit -= HandleHit; }
    }
}
