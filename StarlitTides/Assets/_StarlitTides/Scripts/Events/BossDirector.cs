// Boss: the creature waiting at the end of a zone. BossDirector: runs it.
//
// When the boat reaches the end of a zone that has a boss, the zone holds
// (VoyageDirector.HoldProgress: the sea keeps moving, but the distance and the
// par clock stop) and the boss comes in. It attacks in phases. Each phase you
// survive calms it (fully if you took no hit, less if you did), and stunning
// the boss itself with a burst of light calms it more. When the Calm meter is
// full the boss leaves, the light is refilled, and you get a free card pick;
// then the next zone begins.
//
//   Lantern Bay     Old Bull and his pod   (dolphins: a teaching boss)
//   Glow Reef       The Jelly Queen        (a giant lion's mane)
//   Sunset Channel  The Manta Matriarch    (huge breaches out of her shadow)
//
// Zones 4-6 get theirs in milestone C. The big bosses are puppets: a creature
// prefab, scaled up, with its own behaviour switched off and moved by the
// boss's script, so every warning ring matches the real danger. A BossBody (an
// invisible stunnable Obstacle) follows the puppet so the abilities can target
// and stun it.
//
// Added at runtime by RunSystems.

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public abstract class Boss
    {
        public abstract string Title { get; }
        public abstract Color Tint { get; }
        public abstract int PhaseCount { get; }
        /// <summary>The line under the progress bar while the phase runs.</summary>
        public abstract string PhaseHint(int phase);
        /// <summary>How much of the Calm meter the phase is worth when survived without a hit.</summary>
        public abstract float PhaseCalm(int phase);
        public abstract IEnumerator Phase(int phase, BossDirector d);
        public virtual IEnumerator Intro(BossDirector d) { yield break; }
        /// <summary>The boss leaves (it is calm).</summary>
        public virtual IEnumerator Outro(BossDirector d) { yield break; }
        public virtual void Cleanup(BossDirector d) { }
        /// <summary>The boss itself was stunned.</summary>
        public virtual void Stunned(BossDirector d) { }
    }

    /// <summary>An invisible, stunnable obstacle that follows a boss puppet so the abilities can hit it.</summary>
    public class BossBody : Obstacle
    {
        public BossDirector director;

        public override bool Stunnable { get { return director != null && director.Busy; } }
        public override bool IsThreatening { get { return false; } }
        public override void Stun(float seconds, Vector3 from) { if (director != null) director.BossStunned(); }

        protected override void Update() { NearMissAwarded = true; }   // the boss script moves it; it never drifts
    }

    public class BossDirector : MonoBehaviour
    {
        public static BossDirector Instance { get; private set; }
        public static event Action<Boss> OnBossStarted;
        public static event Action<Boss> OnBossCalmed;

        [Tooltip("Calm added by stunning the boss itself.")]
        public float stunCalm = 0.15f;
        [Tooltip("Seconds before another stun of the boss counts.")]
        public float stunCooldown = 3f;
        [Tooltip("Share of a phase's calm you still get after one hit (two or more: half of that).")]
        public float hitCalm = 0.6f;
        [Tooltip("Rocks and logs during a boss, as a share of normal.")]
        public float bossFiller = 0.35f;

        public Boss Current { get; private set; }
        public bool Busy { get { return Current != null; } }
        public float Calm { get; private set; }
        public int Phase { get; private set; }
        public int HitsThisPhase { get; private set; }
        public int HitsThisBoss { get; private set; }

        int foughtStage = -1;
        Coroutine fight, phaseRoutine;
        bool phaseRunning;
        float lastStun = -10f;
        EventProps props;
        readonly List<GameObject> puppets = new List<GameObject>();
        readonly List<Obstacle> minions = new List<Obstacle>();

        void Awake()
        {
            Instance = this;
            props = gameObject.AddComponent<EventProps>();
            VoyageDirector.BossGate = Gate;
            VoyageDirector.BossAhead = Ahead;
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            VoyageDirector.BossGate = null;
            VoyageDirector.BossAhead = null;
        }

        void OnEnable()
        {
            GameManager.OnRunStarted += ResetDirector;
            GameManager.OnStateChanged += HandleState;
            BoatController.OnHit += HandleHit;
        }

        void OnDisable()
        {
            GameManager.OnRunStarted -= ResetDirector;
            GameManager.OnStateChanged -= HandleState;
            BoatController.OnHit -= HandleHit;
        }

        void ResetDirector() { StopBoss(); foughtStage = -1; }

        void HandleState(GameState state)
        {
            if (state != GameState.Playing && state != GameState.Paused && state != GameState.LevelUp) StopBoss();
        }

        void HandleHit(Obstacle o) { if (Busy) { HitsThisPhase++; HitsThisBoss++; } }

        static Boss For(int zoneIndex)
        {
            switch (zoneIndex)
            {
                case 0: return new OldBull();
                case 1: return new JellyQueen();
                case 2: return new MantaMatriarch();
            }
            return null;   // zones 4-6: milestone C
        }

        static bool HasBoss(int zoneIndex) { return zoneIndex >= 0 && zoneIndex <= 2; }

        // Is a boss still waiting at the end of this zone? (VoyageDirector holds the next zone's look until it's done.)
        bool Ahead()
        {
            VoyageDirector v = VoyageDirector.Instance;
            return v != null && (Busy || (HasBoss(v.ZoneIndex) && foughtStage != v.Stage));
        }

        // Called by VoyageDirector at the end of the zone: true holds the zone.
        bool Gate()
        {
            VoyageDirector v = VoyageDirector.Instance;
            if (v == null) return false;
            if (Busy) return true;
            if (foughtStage == v.Stage || !HasBoss(v.ZoneIndex)) return false;
            foughtStage = v.Stage;
            Begin(For(v.ZoneIndex));
            return Busy;
        }

        void Begin(Boss b)
        {
            if (b == null) return;
            Current = b;
            Calm = 0f; Phase = 0; HitsThisBoss = 0; HitsThisPhase = 0;
            VoyageDirector v = VoyageDirector.Instance;
            if (v != null) v.HoldProgress = true;
            if (DifficultyManager.Instance != null) DifficultyManager.Instance.FillerScale = bossFiller;
            if (VoyageHud.Instance != null) VoyageHud.Instance.SetBoss(b.Title.ToUpper(), b.Tint);
            if (HudView.Instance != null) HudView.Instance.Popup("<color=#" + ColorUtility.ToHtmlStringRGB(b.Tint) + ">" + b.Title.ToUpper() + "</color>");
            if (OnBossStarted != null) OnBossStarted(b);
            fight = StartCoroutine(Fight(b));
        }

        IEnumerator Fight(Boss b)
        {
            Hint("Calm it: survive its attacks, stun it with your light", 5f);
            yield return b.Intro(this);
            VoyageDirector v = VoyageDirector.Instance;
            float loop = v != null && v.Voyage > 1 ? 0.85f : 1f;   // later voyages: a longer fight
            for (int round = 0; round < 6 && Calm < 1f; round++)
                for (int i = 0; i < b.PhaseCount && Calm < 1f; i++)
                {
                    Phase = i;
                    HitsThisPhase = 0;
                    Hint(b.PhaseHint(i), 0f);
                    phaseRunning = true;
                    phaseRoutine = StartCoroutine(RunPhase(b, i));
                    while (phaseRunning && Calm < 1f) yield return null;
                    if (phaseRoutine != null) StopCoroutine(phaseRoutine);
                    phaseRoutine = null;
                    if (Calm >= 1f) break;
                    float share = HitsThisPhase == 0 ? 1f : HitsThisPhase == 1 ? hitCalm : hitCalm * 0.5f;
                    AddCalm(b.PhaseCalm(i) * share * loop, HitsThisPhase == 0 ? "Untouched" : null);
                    yield return SeaEventDirector.Wait(1.2f);
                }
            Calm = 1f;
            Hint("", 0f);
            CalmMinions();
            yield return b.Outro(this);
            fight = null;
            Calmed(b);
        }

        IEnumerator RunPhase(Boss b, int i)
        {
            yield return b.Phase(i, this);
            phaseRunning = false;
        }

        void Calmed(Boss b)
        {
            VoyageDirector v = VoyageDirector.Instance;
            int stage = v != null ? v.Stage : 0;
            GameManager game = GameManager.Instance;
            if (game != null && game.lightMeter != null) game.lightMeter.Add(1f);
            float points = 1500f * (1f + stage * 0.25f) * (HitsThisBoss == 0 ? 2f : 1f);
            if (ScoreManager.Instance != null) ScoreManager.Instance.AddBonus(points);
            if (HudView.Instance != null)
                HudView.Instance.Popup(b.Title.ToUpper() + " IS CALM  <color=#FFD27A>+" + Mathf.RoundToInt(points) + "</color>" + (HitsThisBoss == 0 ? "  FLAWLESS" : ""));
            Pearls.Earn(HitsThisBoss == 0 ? 5 : 3);
            SeaEventDirector.Burst(new Vector3(SeaEventDirector.BoatX, 0.5f, SeaEventDirector.BoatZ));
            End();
            ActivityDirector.FreeLevel();
            if (OnBossCalmed != null) OnBossCalmed(b);
        }

        void End()
        {
            Boss b = Current;
            if (b == null) return;
            b.Cleanup(this);
            props.Clear();
            foreach (GameObject p in puppets) if (p != null) Destroy(p);
            puppets.Clear();
            minions.Clear();
            Current = null;
            if (DifficultyManager.Instance != null) DifficultyManager.Instance.FillerScale = 1f;
            if (VoyageHud.Instance != null) { VoyageHud.Instance.ClearBoss(); VoyageHud.Instance.SetObjective(""); }
            VoyageDirector v = VoyageDirector.Instance;
            if (v != null) v.HoldProgress = false;   // the next frame, the zone ends
        }

        void StopBoss()
        {
            if (fight != null) StopCoroutine(fight);
            if (phaseRoutine != null) StopCoroutine(phaseRoutine);
            fight = phaseRoutine = null;
            phaseRunning = false;
            End();
        }

        public void AddCalm(float amount, string why)
        {
            if (!Busy || amount <= 0f) return;
            Calm = Mathf.Clamp01(Calm + amount);
            if (VoyageHud.Instance != null) VoyageHud.Instance.SetCalm(Calm);
            if (!string.IsNullOrEmpty(why) && HudView.Instance != null)
                HudView.Instance.Popup(why + "  <color=#FFD27A>+" + Mathf.RoundToInt(amount * 100f) + "% calm</color>");
        }

        public void BossStunned()
        {
            if (!Busy || Time.time - lastStun < stunCooldown) return;
            lastStun = Time.time;
            Current.Stunned(this);
            AddCalm(stunCalm, "Stunned");
        }

        // Anything the boss called in swims off peacefully once it's calm.
        void CalmMinions()
        {
            Vector3 boat = new Vector3(SeaEventDirector.BoatX, 0f, SeaEventDirector.BoatZ);
            foreach (Obstacle o in minions)
                if (o != null && o.gameObject.activeInHierarchy && o.Stunnable) o.Stun(1.5f, boat);
            minions.Clear();
        }

        void Hint(string text, float seconds)
        {
            if (VoyageHud.Instance != null && Current != null) VoyageHud.Instance.SetObjective(text, Current.Tint, seconds);
        }

        /// <summary>Fights a zone's boss now, wherever the boat is (testing).</summary>
        public void DebugStart(int zoneIndex)
        {
            StopBoss();
            VoyageDirector v = VoyageDirector.Instance;
            foughtStage = v != null ? v.Stage : 0;
            Begin(For(zoneIndex));
        }

        /// <summary>Ends any fight and lets this zone's boss come again (play-test shortcuts).</summary>
        public void DebugArm()
        {
            StopBoss();
            foughtStage = -1;
        }

        // ------------------------------------------------------------------ tools for bosses

        public EventProps Props { get { return props; } }

        /// <summary>A scaled-up copy of a creature with its own behaviour and colliders off, for the boss script to move.</summary>
        public GameObject Puppet(GameObject prefab, float scale, string name)
        {
            if (prefab == null) return null;
            GameObject go = Instantiate(prefab, new Vector3(0f, -20f, 120f), Quaternion.identity);
            go.name = name;
            foreach (DriftingObject d in go.GetComponentsInChildren<DriftingObject>(true)) d.enabled = false;
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>(true)) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            go.transform.localScale = prefab.transform.localScale * scale;
            go.SetActive(true);
            puppets.Add(go);
            return go;
        }

        /// <summary>A stunnable body for a puppet (move it with the puppet).</summary>
        public BossBody Body(float radius)
        {
            GameObject go = new GameObject("Boss Body");
            go.SetActive(false);
            BossBody b = go.AddComponent<BossBody>();
            b.director = this;
            b.radius = radius;
            b.type = ObstacleType.SeaCreature;
            b.lightDamage = 0f;
            go.transform.position = new Vector3(0f, 0f, 120f);
            go.SetActive(true);
            puppets.Add(go);
            return b;
        }

        /// <summary>A creature the boss calls in (pooled, behaves normally, calmed when the boss is).</summary>
        public T Minion<T>(GameObject prefab, Vector3 p) where T : Obstacle
        {
            T c = SeaEventDirector.Spawn<T>(prefab, p);
            if (c != null) minions.Add(c);
            return c;
        }

        /// <summary>Waits until all of these have left (or the time runs out).</summary>
        public IEnumerator WaitGone(List<Obstacle> list, float timeout)
        {
            float end = Time.time + timeout;
            while (Time.time < end)
            {
                bool any = false;
                foreach (Obstacle o in list) if (o != null && o.gameObject.activeInHierarchy) { any = true; break; }
                if (!any) yield break;
                yield return null;
            }
        }

        public bool StrikeAt(Vector3 p, float radius, float damage)
        {
            SeaEventDirector events = SeaEventDirector.Instance;
            return events != null && events.StrikeAt(p, radius, damage);
        }

        public static float Water(Vector3 p) { return OceanController.Instance != null ? OceanController.Instance.GetWaterHeight(p) : 0f; }
        public static float Telegraph { get { return AttackDirector.Instance != null ? AttackDirector.Instance.TelegraphTime : RunModifiers.TelegraphMul; } }
        public static void Warn(Vector3 p, float urgency) { if (AttackDirector.Instance != null) AttackDirector.Instance.Warn(p, urgency); }
    }
}
