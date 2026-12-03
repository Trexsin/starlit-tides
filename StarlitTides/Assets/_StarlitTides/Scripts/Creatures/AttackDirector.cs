// AttackDirector: decides how hard the sea hunts you right now.
//
// Hunting creatures (SeaCreature, Jellyfish) ask it before every strike:
//   - Attack tokens: only a few creatures may strike at the same time (1 in the
//     first zones, up to 3 in Aurora Deep, more on later voyages). The others
//     keep circling until a token frees up, so a crowd stays readable.
//   - Strike spacing: two strikes never start within a fraction of a second of
//     each other, so their warnings don't overlap.
//   - Warning time: how long a strike is telegraphed (1.2 s early, 0.5 s late).
//   - Targeting: a model of how the boat is moving and how this player dodges.
//     It smooths the boat's velocity and acceleration (so a twitch doesn't
//     throw the aim), solves the real intercept for a charge of a given
//     speed, knows the boat can't leave the lane, and learns the player's
//     habit: which way they dodge and how far. Each attack picks an aim:
//       Lead    where the boat will be if it keeps doing what it's doing
//       Read    where this player usually dodges to (after a few dodges the
//               same way, the creatures start cutting them off)
//       Direct  where the boat is now (punishes dodging early)
//     Weaving back and forth fools a straight prediction, so it also watches
//     for that: when the boat keeps reversing, attacks aim at the middle of
//     the weave instead.
//     How much of the prediction is used grows through the voyage (35% in
//     Lantern Bay, 85% in Aurora Deep), so early zones forgive and late ones
//     don't. Every aim still locks before the attack comes in.
// Creatures also report their warnings here each frame; ThreatIndicators draws
// an arrow at the screen edge for any that are off screen.
//
// It isn't in the scene file: RunSystems adds it at runtime.

using System.Collections.Generic;
using UnityEngine;


namespace StarlitTides
{
    [DefaultExecutionOrder(-30)]
    public class AttackDirector : MonoBehaviour
    {
        public static AttackDirector Instance { get; private set; }

        public struct Warning
        {
            public Vector3 position;
            public float urgency;   // 0 = just started, 1 = about to strike
        }

        [Header("Per zone (Lantern Bay ... Aurora Deep)")]
        public int[] strikersPerZone = { 1, 1, 2, 2, 3, 3 };
        [Tooltip("Attempts each creature makes before it leaves (it also leaves as soon as it lands a hit).")]
        public int[] strikesPerHunter = { 1, 2, 2, 3, 3, 3 };
        [Tooltip("Warning time in the first zone (x) and in Aurora Deep (y).")]
        public Vector2 telegraph = new Vector2(1.2f, 0.55f);
        [Tooltip("Warnings never get shorter than this, however late the voyage.")]
        public float minTelegraph = 0.45f;

        [Header("Fairness")]
        [Tooltip("Seconds between the starts of two strikes.")]
        public float strikeSpacing = 0.45f;
        [Tooltip("How much of the prediction attacks use, per zone (1 = full).")]
        public float[] accuracyPerZone = { 0.35f, 0.45f, 0.55f, 0.65f, 0.75f, 0.85f };

        public enum AimMode { Lead, Read, Direct }

        // ---- the player model ----
        Vector3 smoothVel, smoothAcc, lastVel;
        float dodgeBias;        // -1 (dodges left) .. +1 (dodges right), decays toward 0
        float dodgeDistance = 3f;
        int dodgeCount;
        readonly Dictionary<MonoBehaviour, float> attackStartX = new Dictionary<MonoBehaviour, float>();
        readonly Queue<float> recentX = new Queue<float>();     // boat x every 0.1 s, last 2.5 s
        readonly Queue<float> reversals = new Queue<float>();   // times the boat changed sideways direction
        float sampleTimer, lastDir;

        readonly List<MonoBehaviour> holders = new List<MonoBehaviour>();
        readonly List<Warning> warnings = new List<Warning>();
        float lastGrant = -10f;

        /// <summary>Warnings reported this frame (cleared after ThreatIndicators draws them).</summary>
        public IReadOnlyList<Warning> Warnings { get { return warnings; } }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable() { GameManager.OnRunStarted += Clear; }
        void OnDisable() { GameManager.OnRunStarted -= Clear; }

        void Clear()
        {
            dodgeBias = 0f; dodgeDistance = 3f; dodgeCount = 0;
            recentX.Clear(); reversals.Clear(); lastDir = 0f;
            attackStartX.Clear();
            holders.Clear();
            warnings.Clear();
            lastGrant = -10f;
        }

        // ------------------------------------------------------------------ difficulty

        static int ZoneIndex
        {
            get
            {
                VoyageDirector v = VoyageDirector.Instance;
                if (v != null) return v.ZoneIndex;
                DifficultyManager d = DifficultyManager.Instance;
                return d != null ? Mathf.RoundToInt(d.Level * 5f) : 0;
            }
        }

        static int Loop { get { VoyageDirector v = VoyageDirector.Instance; return v != null ? Mathf.Max(0, v.Voyage - 1) : 0; } }

        static int PerZone(int[] table, int fallback)
        {
            if (table == null || table.Length == 0) return fallback;
            return table[Mathf.Clamp(ZoneIndex, 0, table.Length - 1)];
        }

        /// <summary>How many creatures may be striking at once.</summary>
        public int MaxStrikers { get { return Mathf.Max(1, PerZone(strikersPerZone, 1) + Loop + RunModifiers.StrikersAdd + PressureStrikers); } }

        // The rising dark (past par) and the swarm beat each let one more hunter in.
        static int PressureStrikers
        {
            get
            {
                VoyageDirector v = VoyageDirector.Instance;
                PacingDirector p = PacingDirector.Instance;
                return (v != null ? v.DarkStrikers : 0) + (p != null ? p.ExtraStrikers : 0);
            }
        }

        /// <summary>How many times one hunter attacks before it gives up.</summary>
        public int StrikesPerHunter { get { return Mathf.Clamp(PerZone(strikesPerHunter, 2) + (Loop > 0 ? 1 : 0), 1, 3); } }

        /// <summary>Seconds a strike is telegraphed for.</summary>
        public float TelegraphTime
        {
            get
            {
                float t = Mathf.Lerp(telegraph.x, telegraph.y, ZoneIndex / 5f) * Mathf.Pow(0.9f, Loop);
                return Mathf.Max(minTelegraph, t) * RunModifiers.TelegraphMul;
            }
        }

        /// <summary>0 in Lantern Bay, 1 in Aurora Deep, above 1 on later voyages: scales creature speeds.</summary>
        public float Pressure { get { return ZoneIndex / 5f + Loop * 0.2f; } }

        /// <summary>Scales the pauses between attacks: 1 in Lantern Bay, 0.45 in Aurora Deep, shorter on later voyages.
        /// Creatures attack sooner and recover faster as the voyage goes on.</summary>
        public float Haste { get { return Mathf.Max(0.3f, 1f - 0.55f * Pressure); } }

        // ------------------------------------------------------------------ tokens

        /// <summary>Asks to start a strike. True = go (the token is held until EndStrike).</summary>
        public bool TryBeginStrike(MonoBehaviour who)
        {
            holders.RemoveAll(h => h == null || !h.isActiveAndEnabled);
            if (holders.Contains(who)) return true;
            if (holders.Count >= MaxStrikers) return false;
            if (Time.time - lastGrant < strikeSpacing) return false;
            holders.Add(who);
            lastGrant = Time.time;
            return true;
        }

        public void EndStrike(MonoBehaviour who)
        {
            holders.Remove(who);
        }

        public int ActiveStrikes { get { holders.RemoveAll(h => h == null || !h.isActiveAndEnabled); return holders.Count; } }

        // ------------------------------------------------------------------ aiming and warnings

        void LateUpdate()
        {
            // Smooth the boat's motion: velocity over ~0.2 s, acceleration over ~0.35 s.
            BoatController boat = BoatController.Instance;
            float dt = Time.deltaTime;
            if (boat == null || dt <= 0f) return;
            Vector3 v = boat.Velocity + boat.ExternalVelocity; v.y = 0f;
            smoothVel = Vector3.Lerp(smoothVel, v, 1f - Mathf.Exp(-dt / 0.2f));
            Vector3 acc = (v - lastVel) / dt;
            lastVel = v;
            acc = Vector3.ClampMagnitude(acc, 40f);
            smoothAcc = Vector3.Lerp(smoothAcc, acc, 1f - Mathf.Exp(-dt / 0.35f));
            dodgeBias = Mathf.MoveTowards(dodgeBias, 0f, dt * 0.03f);   // habits fade if not repeated

            // Weaving: sample the boat's x and note each change of sideways direction.
            sampleTimer -= dt;
            if (sampleTimer <= 0f)
            {
                sampleTimer = 0.1f;
                recentX.Enqueue(boat.transform.position.x);
                while (recentX.Count > 25) recentX.Dequeue();
            }
            if (Mathf.Abs(smoothVel.x) > 3f)
            {
                float dir = Mathf.Sign(smoothVel.x);
                if (lastDir != 0f && dir != lastDir) reversals.Enqueue(Time.time);
                lastDir = dir;
            }
            while (reversals.Count > 0 && Time.time - reversals.Peek() > 2.5f) reversals.Dequeue();
        }

        /// <summary>True while the boat keeps weaving back and forth.</summary>
        public bool Weaving { get { return reversals.Count >= 2; } }

        float WeaveCentre()
        {
            if (recentX.Count == 0) return 0f;
            float sum = 0f;
            foreach (float x in recentX) sum += x;
            return sum / recentX.Count;
        }

        /// <summary>How much of the prediction attacks use right now (0..1).</summary>
        public float Accuracy
        {
            get
            {
                float a = accuracyPerZone != null && accuracyPerZone.Length > 0
                    ? accuracyPerZone[Mathf.Clamp(ZoneIndex, 0, accuracyPerZone.Length - 1)] : 0.6f;
                return Mathf.Clamp01(a + Loop * 0.05f);
            }
        }

        /// <summary>Picks how the next attack aims. Reads only once the player has a habit.</summary>
        public AimMode PickAim()
        {
            float r = GameRandom.Encounter.Value;
            bool habit = dodgeCount >= 3 && Mathf.Abs(dodgeBias) > 0.45f;
            if (habit && r < 0.35f) return AimMode.Read;
            if (r > 0.82f) return AimMode.Direct;
            return AimMode.Lead;
        }

        /// <summary>Where to aim an attack that arrives in 'seconds'.</summary>
        public Vector3 Aim(float seconds, AimMode mode)
        {
            BoatController boat = BoatController.Instance;
            if (boat == null) return Vector3.zero;
            Vector3 p = boat.transform.position; p.y = 0f;
            if (mode != AimMode.Direct)
            {
                float k = Accuracy;
                float t = Mathf.Min(seconds, 2.5f);
                // Constant acceleration for a short look-ahead (turns), easing to constant velocity.
                Vector3 accel = smoothAcc * Mathf.Clamp01(1f - t / 1.5f);
                Vector3 move = smoothVel * t + 0.5f * accel * t * t;
                p.x += move.x * k;
                p.z += move.z * k * 0.5f;
                if (mode == AimMode.Read) p.x += dodgeBias * Mathf.Min(dodgeDistance, 5f) * k;
                if (Weaving) p.x = Mathf.Lerp(p.x, WeaveCentre(), 0.75f * k + 0.2f);
            }
            float half = PlayArea.HalfWidth;
            Vector2 laneZ = PlayArea.LaneZ;
            p.x = Mathf.Clamp(p.x, -half + 0.5f, half - 0.5f);   // the boat can't leave the lane
            p.z = Mathf.Clamp(p.z, laneZ.x, laneZ.y);
            return p;
        }

        /// <summary>Where a charge from 'from' at 'speed' m/s (after 'delay' seconds) meets the boat.</summary>
        public Vector3 Intercept(Vector3 from, float speed, float delay, AimMode mode)
        {
            Vector3 target = Aim(delay, mode);
            for (int i = 0; i < 4; i++)
            {
                float travel = Vector3.Distance(new Vector3(from.x, 0f, from.z), target) / Mathf.Max(1f, speed);
                target = Aim(delay + travel, mode);
            }
            return target;
        }

        /// <summary>Backward-compatible: the boat's position in 'seconds' with the current accuracy.</summary>
        public static Vector3 PredictBoat(float seconds)
        {
            if (Instance != null) return Instance.Aim(seconds, AimMode.Lead);
            BoatController boat = BoatController.Instance;
            return boat != null ? boat.transform.position : Vector3.zero;
        }

        // ---- learning the player's dodge ----

        /// <summary>An attack's warning has started: remember where the boat was.</summary>
        public void ReportAttackStart(MonoBehaviour who)
        {
            BoatController boat = BoatController.Instance;
            if (boat != null) attackStartX[who] = boat.transform.position.x;
        }

        /// <summary>The attack is over: if the player dodged, learn which way and how far.</summary>
        public void ReportAttackEnd(MonoBehaviour who, bool hit)
        {
            float startX;
            BoatController boat = BoatController.Instance;
            if (boat == null || !attackStartX.TryGetValue(who, out startX)) return;
            attackStartX.Remove(who);
            if (hit) return;
            float moved = boat.transform.position.x - startX;
            if (Mathf.Abs(moved) < 1f) return;   // didn't really dodge sideways
            dodgeCount++;
            dodgeBias = Mathf.Clamp(dodgeBias * 0.7f + Mathf.Sign(moved) * 0.35f, -1f, 1f);
            dodgeDistance = Mathf.Lerp(dodgeDistance, Mathf.Abs(moved), 0.3f);
        }

        /// <summary>A strike is being telegraphed at 'position' this frame.</summary>
        public void Warn(Vector3 position, float urgency)
        {
            warnings.Add(new Warning { position = position, urgency = Mathf.Clamp01(urgency) });
        }

        /// <summary>Called by ThreatIndicators once it has drawn this frame's warnings.</summary>
        public void ClearWarnings()
        {
            warnings.Clear();
        }
    }
}
