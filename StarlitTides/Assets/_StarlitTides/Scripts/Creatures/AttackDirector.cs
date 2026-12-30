// AttackDirector: decides how hard the sea hunts you right now.
//
// Heat: one smooth difficulty value for the whole run. It rises with every
// metre sailed (VoyageDirector.Progress), slowly at first and faster later:
// about 0.06 at the end of Lantern Bay, 0.17 after Glow Reef, 0.33 after
// Sunset Channel, 0.52 after Orca Strait, 0.75 after Storm Reach and 1 at the
// end of Aurora Deep. It stays there on later voyages, which add their own
// step on top. Creature numbers, warning time, aim and damage all follow it,
// and so do the sea events' lashes and the bosses' strikes, so the game gets a
// little harder all the time instead of jumping at each zone.
//
// Hunting creatures (SeaCreature, Jellyfish) ask it before every strike:
//   - Attack tokens: only a few creatures may strike at the same time (1 at
//     the start, up to 4 by the end of Aurora Deep, more on later voyages). The others
//     keep circling until a token frees up, so a crowd stays readable.
//   - Strike spacing: two strikes never start within a fraction of a second of
//     each other, so their warnings don't overlap.
//   - Warning time: how long a strike is telegraphed (0.8 s at the start,
//     0.4 s by the end of Aurora Deep). Kept short on purpose: Night Eyes
//     is what buys more time. The on-screen caution sign is sized per attack:
//     the time to react and steer clear of that attack's danger area, x1.3
//     at the start to x1.05 at the end (CautionWindow).
//   - Damage: creature hits cost more light as Heat rises (x1 at the start,
//     x1.6 by the end of Aurora Deep, more on later voyages).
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
//     How much of the prediction is used grows with Heat (40% at the start,
//     95% by the end of Aurora Deep). Every aim still locks before the attack comes in.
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

        [Header("Along the voyage (stepped evenly from the start to the end of Aurora Deep)")]
        public int[] strikersPerZone = { 1, 1, 2, 2, 3, 4 };
        [Tooltip("Attempts each creature makes before it leaves (it also leaves as soon as it lands a hit).")]
        public int[] strikesPerHunter = { 1, 2, 2, 3, 3, 4 };
        [Header("From the start (x) to the end of Aurora Deep (y)")]
        [Tooltip("Warning time.")]
        public Vector2 telegraph = new Vector2(0.8f, 0.4f);
        [Tooltip("Warnings never get shorter than this, however late the voyage.")]
        public float minTelegraph = 0.34f;
        [Tooltip("Seconds a player needs to see the caution sign and start steering.")]
        public float reactionTime = 0.3f;
        [Tooltip("The caution sign shows for the bare time it takes to react and steer clear of that attack, times this: start (x) to the end of Aurora Deep (y). Night Eyes stretches it.")]
        public Vector2 cautionSlack = new Vector2(1.3f, 1.05f);

        [Header("Fairness")]
        [Tooltip("Seconds between the starts of two strikes.")]
        public float strikeSpacing = 0.4f;
        [Tooltip("How much of the prediction attacks use (1 = full).")]
        public Vector2 accuracy = new Vector2(0.4f, 0.95f);
        [Tooltip("Furthest (m) a read attack leans toward the player's usual dodge side, so it still hits a boat that stays put.")]
        public float readLean = 1.4f;
        [Tooltip("Creature damage multiplier.")]
        public Vector2 damage = new Vector2(1f, 1.6f);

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

        void OnEnable() { GameManager.OnRunStarted += Clear; GameManager.OnRevived += Clear; }
        void OnDisable() { GameManager.OnRunStarted -= Clear; GameManager.OnRevived -= Clear; }

        void Clear()
        {
            dodgeBias = 0f; dodgeDistance = 3f; dodgeCount = 0;
            recentX.Clear(); reversals.Clear(); lastDir = 0f;
            attackStartX.Clear();
            holders.Clear();
            decoys.Clear();
            fooledUntil.Clear();
            unseen = false;
            strikeSeen = -1f;
            warnings.Clear();
            lastGrant = -10f;
        }

        // ------------------------------------------------------------------ difficulty

        static int Loop { get { VoyageDirector v = VoyageDirector.Instance; return v != null ? Mathf.Max(0, v.Voyage - 1) : 0; } }

        /// <summary>The run's difficulty, 0 at the start, rising smoothly to 1 at the end of Aurora Deep (see the top).</summary>
        public static float Heat
        {
            get
            {
                VoyageDirector v = VoyageDirector.Instance;
                // Progress is 1 on reaching Aurora Deep, 1.2 at its end. Eased in, so the first zones stay gentle.
                if (v != null) return Mathf.Pow(Mathf.Clamp01(v.Progress / 1.2f), 1.6f);
                DifficultyManager d = DifficultyManager.Instance;
                return d != null ? d.Level : 0f;
            }
        }

        /// <summary>Later voyages: 1 on the second, 2 on the third...</summary>
        public static int Voyages { get { return Loop; } }

        static int PerZone(int[] table, int fallback)
        {
            if (table == null || table.Length == 0) return fallback;
            return table[Mathf.Clamp(Mathf.FloorToInt(Heat * (table.Length - 1) + 0.001f), 0, table.Length - 1)];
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
        public int StrikesPerHunter { get { return Mathf.Clamp(PerZone(strikesPerHunter, 2) + (Loop > 0 ? 1 : 0), 1, 4); } }

        /// <summary>Multiplies the light a creature's hit takes.</summary>
        public float CreatureDamage { get { return Mathf.Lerp(damage.x, damage.y, Heat) + Loop * 0.15f; } }

        /// <summary>Seconds a strike is telegraphed for.</summary>
        public float TelegraphTime
        {
            get
            {
                float t = Mathf.Lerp(telegraph.x, telegraph.y, Heat) * Mathf.Pow(0.9f, Loop);
                return Mathf.Max(minTelegraph, t) * RunModifiers.TelegraphMul;
            }
        }

        /// <summary>0.1 at the start, 1 by the end of Aurora Deep, above 1 on later voyages: scales creature speeds.</summary>
        public float Pressure { get { return 0.1f + Heat * 0.9f + Loop * 0.2f; } }

        /// <summary>Scales the pauses between attacks: 0.95 at the start, 0.45 by the end of Aurora Deep, shorter on later voyages.
        /// Creatures attack sooner and recover faster as the voyage goes on.</summary>
        public float Haste { get { return Mathf.Max(0.3f, 1f - 0.55f * Pressure); } }

        // ------------------------------------------------------------------ tokens

        /// <summary>Asks to start a strike. True = go (the token is held until EndStrike).</summary>
        public bool TryBeginStrike(MonoBehaviour who)
        {
            holders.RemoveAll(h => h == null || !h.isActiveAndEnabled);
            if (holders.Contains(who)) return true;
            if (IceRoad.Under) return false;   // (no creature sets out for a boat on the ice)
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
                return Mathf.Clamp01(Mathf.Lerp(accuracy.x, accuracy.y, Heat) + Loop * 0.05f);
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

        // ---- Paper Double: a boat of paper that a hunter takes for the real one ----

        /// <summary>A decoy on the water. The first hunter to aim an attack while it is out goes for it, and
        /// for that attack only sees the decoy. Bosses and the sea itself are not fooled.</summary>
        public sealed class Decoy
        {
            public Vector3 position;
            /// <summary>The hunter that fell for it (null = nobody yet).</summary>
            public MonoBehaviour hunter;
            /// <summary>Its hunter's attack is over.</summary>
            public bool spent;
            /// <summary>How far ahead of the boat its hunter wants it (a dolphin pass crosses the whole lane).</summary>
            public float ahead;
        }

        static readonly List<Decoy> decoys = new List<Decoy>();
        public static Decoy AddDecoy(Vector3 at) { Decoy d = new Decoy { position = at }; decoys.Add(d); return d; }
        public static void RemoveDecoy(Decoy d) { decoys.Remove(d); }

        const float LetGo = 1.5f;   // seconds a fooled hunter needs to see that it was paper
        static readonly Dictionary<MonoBehaviour, float> fooledUntil = new Dictionary<MonoBehaviour, float>();

        /// <summary>This hunter is after a decoy, or was a moment ago: its way may cross the boat, but it doesn't see it.</summary>
        public static bool Fooled(MonoBehaviour who)
        {
            float until;
            if (fooledUntil.TryGetValue(who, out until) && Time.time < until) return true;
            foreach (Decoy d in decoys) if (d.hunter == who && !d.spent) return true;
            return false;
        }

        /// <summary>The decoy this hunter is after, or the free one it falls for now (null = it aims at the boat).</summary>
        public static Decoy DecoyFor(MonoBehaviour who)
        {
            if (who == null || decoys.Count == 0) return null;
            foreach (Decoy d in decoys) if (d.hunter == who) return d.spent ? null : d;
            foreach (Decoy d in decoys) if (d.hunter == null && !d.spent) { d.hunter = who; return d; }
            return null;
        }

        // ---- Dark Lantern: nothing sees the boat, so everything aims at where it last was ----

        static bool unseen;
        static Vector3 lastSeen;
        /// <summary>From now on every attack goes for 'at', until Sight().</summary>
        public static void LoseSight(Vector3 at) { unseen = true; lastSeen = at; }
        public static void Sight() { unseen = false; }

        float strikeAt = -1f, strikeSeen = -1f;
        /// <summary>Seconds until the next attack that will land where the boat is now (99: none on its way).</summary>
        public float SecondsToStrike { get { return Time.time - strikeSeen < 0.1f ? Mathf.Max(0f, strikeAt - Time.time) : 99f; } }

        /// <summary>Where to aim an attack that arrives in 'seconds'. A hunter passes itself as 'who' while it
        /// aims at the boat: a decoy can draw it off.</summary>
        public Vector3 Aim(float seconds, AimMode mode, MonoBehaviour who = null)
        {
            BoatController boat = BoatController.Instance;
            if (boat == null) return Vector3.zero;
            Decoy decoy = DecoyFor(who);
            if (decoy != null) return new Vector3(decoy.position.x, 0f, decoy.position.z);
            if (unseen) return new Vector3(lastSeen.x, 0f, lastSeen.z);
            Vector3 p = boat.transform.position; p.y = 0f;
            float t = Mathf.Min(seconds, 2.5f);
            // Wind and waves carry the boat even with hands off the helm: that drift is the sea's, not
            // the player's, so every attack follows it in full (a still boat is never missed because of it).
            Vector3 drift = boat.SeaDrift;
            p.x += drift.x * t;
            p.z += drift.z * t;
            if (mode != AimMode.Direct)
            {
                float k = Accuracy;
                // Constant acceleration for a short look-ahead (turns), easing to constant velocity.
                Vector3 accel = smoothAcc * Mathf.Clamp01(1f - t / 1.5f);
                Vector3 move = smoothVel * t + 0.5f * accel * t * t;
                p.x += move.x * k;
                p.z += move.z * k * 0.5f;
                // A read leans toward the side the player likes to dodge to, but only so far that a boat
                // which doesn't move is still inside the strike: reads punish habits, not standing firm.
                if (mode == AimMode.Read) p.x += Mathf.Clamp(dodgeBias * Mathf.Min(dodgeDistance, 5f) * k, -readLean, readLean);
                if (Weaving) p.x = Mathf.Lerp(p.x, WeaveCentre(), 0.75f * k + 0.2f);
            }
            float half = PlayArea.HalfWidth;
            Vector2 laneZ = PlayArea.LaneZ;
            p.x = Mathf.Clamp(p.x, -half + 0.5f, half - 0.5f);   // the boat can't leave the lane
            p.z = Mathf.Clamp(p.z, laneZ.x, laneZ.y);
            return p;
        }

        /// <summary>Where a charge from 'from' at 'speed' m/s (after 'delay' seconds) meets the boat.</summary>
        public Vector3 Intercept(Vector3 from, float speed, float delay, AimMode mode, MonoBehaviour who = null)
        {
            Vector3 target = Aim(delay, mode, who);
            for (int i = 0; i < 4; i++)
            {
                float travel = Vector3.Distance(new Vector3(from.x, 0f, from.z), target) / Mathf.Max(1f, speed);
                target = Aim(delay + travel, mode, who);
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
            foreach (Decoy d in decoys) if (d.hunter == who && !d.spent) { d.spent = true; hit = true; fooledUntil[who] = Time.time + LetGo; }   // it went for the decoy: nothing learned
            BoatController boat = BoatController.Instance;
            if (boat == null || !attackStartX.TryGetValue(who, out startX)) return;
            attackStartX.Remove(who);
            if (hit || unseen) return;   // (in the dark it learned nothing either)
            float moved = boat.transform.position.x - startX;
            if (Mathf.Abs(moved) < 1f) return;   // didn't really dodge sideways
            dodgeCount++;
            dodgeBias = Mathf.Clamp(dodgeBias * 0.7f + Mathf.Sign(moved) * 0.35f, -1f, 1f);
            dodgeDistance = Mathf.Lerp(dodgeDistance, Mathf.Abs(moved), 0.3f);
        }

        /// <summary>When a caution sign last showed (the AudioManager rings a soft warning when one appears).</summary>
        public static float LastWarnTime = -10f;

        /// <summary>A strike is being telegraphed at 'position' this frame.</summary>
        public void Warn(Vector3 position, float urgency)
        {
            LastWarnTime = Time.time;
            warnings.Add(new Warning { position = position, urgency = Mathf.Clamp01(urgency) });
        }

        /// <summary>Seconds before impact that the caution sign appears for an attack the boat has to move
        /// 'escape' metres sideways to get clear of: just enough to react and steer out at full speed,
        /// with a little slack early on and almost none late (Night Eyes widens it). Creatures show
        /// their intent earlier with their own body language; the sign is the last call.</summary>
        public float CautionWindow(float escape)
        {
            BoatController boat = BoatController.Instance;
            float speed = boat != null ? Mathf.Max(1f, boat.lateralSpeed) : 12.5f;
            // React, about 0.15 s to get up to steering speed, then cross the danger.
            float need = reactionTime + 0.15f + Mathf.Max(0f, escape) / speed;
            return need * Mathf.Lerp(cautionSlack.x, cautionSlack.y, Heat) * Mathf.Pow(0.95f, Loop) * RunModifiers.TelegraphMul;
        }

        /// <summary>For tests: the last caution window shown, and the escape distance it was sized for.</summary>
        public static System.Action<Vector3, float, float, float> OnCaution;

        /// <summary>A strike lands at 'position' in 'secondsLeft', and the boat must move 'escape' metres to
        /// get clear: the caution sign shows only inside CautionWindow(escape), its ring closing over it.</summary>
        public void Warn(Vector3 position, float urgency, float secondsLeft, float escape)
        {
            float w = CautionWindow(escape);
            if (secondsLeft > w) return;
            if (OnCaution != null) OnCaution(position, secondsLeft, w, escape);
            BoatController boat = BoatController.Instance;
            if (boat != null)
            {
                Vector3 off = position - boat.transform.position; off.y = 0f;
                float at = Time.time + secondsLeft;
                if (off.magnitude < escape + 0.5f && (Time.time > strikeSeen || at < strikeAt)) { strikeAt = at; strikeSeen = Time.time; }
            }
            Warn(position, Mathf.Max(urgency, 1f - Mathf.Max(0f, secondsLeft) / w));
        }

        /// <summary>Called by ThreatIndicators once it has drawn this frame's warnings.</summary>
        public void ClearWarnings()
        {
            warnings.Clear();
        }
    }
}
