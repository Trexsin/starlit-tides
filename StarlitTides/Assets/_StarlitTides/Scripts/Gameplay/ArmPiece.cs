// ArmPiece: poses the Kraken's arms on a course piece (ObstacleKit.Kraken) from the piece's own state.
//
// The course piece (CourseObstacle) keeps all the timing, warnings and colliders; this only makes
// the arms act it out:
//   Sway     a slow writhe (arm tips, the arch, the wrapped hull, the argonaut's little arms)
//   Topple   tenses and curls tighter while it warns, a colour wave running down it; straightens as it slams
//   Rise     a colour wave runs up and down it while it waits under the water
//   Spin     the suckers' light chases round with the sweep
//   Grasp    raised apart; flickers and tenses before it closes, snaps shut across the channel while on

using UnityEngine;

namespace StarlitTides
{
    public class ArmPiece : MonoBehaviour
    {
        public enum Role { Sway, Topple, Rise, Spin, Grasp }

        public CourseObstacle ob;
        public Role role;
        public TentacleRig[] rigs = new TentacleRig[0];
        public TentacleRig.Pose[] rest = new TentacleRig.Pose[0];
        [Tooltip("Grasp: the arms' mounts (their yaw is kept, their pitch opens and closes).")]
        public Transform[] mounts = new Transform[0];
        [Tooltip("An arm that reaches for the boat (ArmReach) poses itself while it does.")]
        public ArmReach reachBy;

        float close;
        float[] mountYaw;

        void OnEnable()
        {
            float offset = Random.Range(0f, 30f);
            for (int i = 0; i < rigs.Length; i++)
                if (rigs[i] != null) { rigs[i].timeOffset = offset + i * 0.7f; rigs[i].Wave = -1f; rigs[i].Mood = 0f; }
            close = 0f;
            if (mountYaw == null || mountYaw.Length != mounts.Length)
            {
                mountYaw = new float[mounts.Length];
                for (int i = 0; i < mounts.Length; i++) mountYaw[i] = mounts[i] != null ? mounts[i].localEulerAngles.y : 0f;
            }
        }

        void Update()
        {
            if (ob == null || (reachBy != null && reachBy.Busy)) return;
            CourseMotion m = ob.Motion;
            Role r = role;
            if (r == Role.Sway && m == CourseMotion.Rise) r = Role.Rise;
            switch (r)
            {
                case Role.Topple: Topple(); break;
                case Role.Rise: Rise(); break;
                case Role.Spin: Spin(); break;
                case Role.Grasp: Grasp(); break;
            }
        }

        void Topple()
        {
            if (rigs.Length == 0 || rigs[0] == null) return;
            TentacleRig rig = rigs[0];
            TentacleRig.Pose p = rest[0];
            float state = ob.MotionState;
            if (ob.Motion != CourseMotion.Topple)
            {
                rig.pose = p; rig.Wave = -1f;
                return;
            }
            if (ob.Warned && state <= 0f)
            {
                // Coiling to strike: tighter hook, a quicker writhe, a colour wave racing down to the tip.
                TentacleRig.Pose tense = p;
                tense.curl = p.curl + 0.35f; tense.tipCurl = p.tipCurl + 4f; tense.wave = p.wave * 1.6f; tense.waveSpeed = p.waveSpeed * 2.2f;
                rig.pose = tense;
                rig.Wave = Mathf.Repeat(Time.time * 1.7f, 1.25f) - 0.1f;
            }
            else if (state > 0f)
            {
                // The slam: it straightens as it comes down, then lies writhing on the water.
                TentacleRig.Pose flat = p;
                flat.curl = 0.05f; flat.tipCurl = 2f; flat.wave = 0.12f; flat.sway = 0.08f;
                rig.pose = TentacleRig.Pose.Lerp(p, flat, Mathf.Clamp01(state * 1.6f));
                rig.Wave = -1f;
            }
            else
            {
                rig.pose = p; rig.Wave = -1f;
            }
        }

        void Rise()
        {
            bool waiting = ob.Warned && ob.MotionState <= 0f;
            float w = waiting ? Mathf.Repeat(Time.time * 1.4f, 1.3f) - 0.15f : -1f;
            foreach (TentacleRig rig in rigs) if (rig != null) rig.Wave = w;
        }

        void Spin()
        {
            float w = Mathf.Repeat(Time.time * 0.8f, 1.4f) - 0.2f;
            foreach (TentacleRig rig in rigs) if (rig != null) rig.Wave = w;
        }

        void Grasp()
        {
            bool on = ob.Motion == CourseMotion.Pulse ? ob.Armed : true;
            bool warn = ob.Motion == CourseMotion.Pulse && ob.PulseWarning;
            float target = on ? 1f : warn ? 0.18f : 0f;
            close = Mathf.MoveTowards(close, target, Time.deltaTime / (target > close ? 0.12f : 0.45f));
            float shiver = warn ? Mathf.Sin(Time.time * 40f) * 2.5f : 0f;
            float pitch = Mathf.Lerp(68f, 2f, close) + shiver;
            for (int i = 0; i < mounts.Length && i < mountYaw.Length; i++)
                if (mounts[i] != null) mounts[i].localRotation = Quaternion.Euler(-pitch, mountYaw[i], 0f);
            for (int i = 0; i < rigs.Length; i++)
            {
                if (rigs[i] == null) continue;
                TentacleRig.Pose p = rest[i];
                // Raised: curled back on itself; shut: straight out along the water.
                TentacleRig.Pose open = p; open.curl = -0.9f; open.tipCurl = -6f;
                rigs[i].pose = TentacleRig.Pose.Lerp(open, p, close);
                rigs[i].Wave = warn ? (Mathf.Sin(Time.time * 30f) > 0f ? 0.55f : -1f) : -1f;
                rigs[i].Mood = 0f;
            }
        }
    }
}
