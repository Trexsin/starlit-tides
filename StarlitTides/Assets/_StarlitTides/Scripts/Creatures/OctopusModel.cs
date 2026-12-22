// OctopusModel: a built octopus (OctopusKit) at run time: its body, eyes and
// arms, and the living details that make it read as an animal rather than a
// prop: the mantle breathes, the eyes follow what they watch (and blink), and
// the arms writhe slowly on their own until a behaviour takes one over.
//
// Behaviours drive it through:
//   arms[i]            a TentacleRig: set its pose, or its transform for the base
//   Hold(i, true)      stop the idle writhe on that arm (the behaviour poses it)
//   LookAt(target)     the eyes turn to it (within what an eye can turn)
//   Mood / Glow        0 angry .. 1 calm; glow 1 .. 0 (stunned, sinking)
//   Pupil / Lid        the pupil opens wide in the dark or narrows to a slot

using UnityEngine;

namespace StarlitTides
{
    public class OctopusModel : MonoBehaviour
    {
        public TentacleRig[] arms = new TentacleRig[0];
        public Transform body;
        public Transform[] eyes = new Transform[0];
        [Tooltip("How far the arms writhe when no behaviour holds them.")]
        public float idleWrithe = 1f;
        public float idleCurl = 0.7f;
        public float idleTipCurl = 8f;
        [Tooltip("Mantle breathing (share of its size).")]
        public float breath = 0.025f;
        public float breathRate = 0.22f;

        public float Mood { get { return mood; } set { mood = value; dirty = true; } }
        public float Glow { get { return glow; } set { glow = value; dirty = true; } }
        public float Pupil { get { return pupil; } set { pupil = value; dirty = true; } }
        public float Lid { get { return lid; } set { lid = value; dirty = true; } }

        bool[] held = new bool[0];
        Quaternion[] eyeRest = new Quaternion[0];
        Vector3 bodyScale = Vector3.one;
        Renderer bodyRenderer;
        Renderer[] eyeRenderers = new Renderer[0];
        MaterialPropertyBlock block;
        Vector3? look;
        float mood, glow = 1f, pupil = 0.35f, lid, blink = -1f, nextBlink;
        float seed;
        bool dirty = true;

        static readonly int MoodId = Shader.PropertyToID("_Mood"), FadeId = Shader.PropertyToID("_GlowFade"),
            PupilId = Shader.PropertyToID("_Pupil"), LidId = Shader.PropertyToID("_EyeLid");

        public void Init(Transform body, Transform[] eyes, TentacleRig[] arms)
        {
            this.body = body; this.eyes = eyes; this.arms = arms;
            held = new bool[arms.Length];
            eyeRest = new Quaternion[eyes.Length];
            eyeRenderers = new Renderer[eyes.Length];
            for (int i = 0; i < eyes.Length; i++) { eyeRest[i] = eyes[i].localRotation; eyeRenderers[i] = eyes[i].GetComponentInChildren<Renderer>(); }
            bodyRenderer = body != null ? body.GetComponent<Renderer>() : null;
            bodyScale = body != null ? body.localScale : Vector3.one;
            block = new MaterialPropertyBlock();
            seed = Random.value * 100f;
            nextBlink = Time.time + Random.Range(3f, 7f);
            foreach (TentacleRig a in arms) a.animate = false;
        }

        // A pooled copy (Instantiate of a built template) has the references but none of the private state: rebuild it.
        void Awake()
        {
            if (arms != null && arms.Length > 0 && held.Length != arms.Length) Init(body, eyes, arms);
        }

        /// <summary>A behaviour takes the arm (no idle writhe) or gives it back.</summary>
        public void Hold(int arm, bool on) { if (arm >= 0 && arm < held.Length) held[arm] = on; }
        public void LookAt(Vector3 target) { look = target; }
        public void LookAway() { look = null; }

        void LateUpdate() { Step(Time.time, Time.deltaTime); }

        /// <summary>Moves everything on to time 't' (the look-check renders call this directly).</summary>
        public void Step(float t, float dt)
        {
            // The mantle breathes: it swells and narrows a little, slowly.
            if (body != null)
            {
                float b = Mathf.Sin((t + seed) * breathRate * Mathf.PI * 2f);
                body.localScale = new Vector3(bodyScale.x * (1f + b * breath), bodyScale.y * (1f - b * breath * 0.5f), bodyScale.z * (1f + b * breath));
            }

            for (int i = 0; i < arms.Length; i++)
            {
                TentacleRig a = arms[i];
                if (a == null) continue;
                if (!held[i])
                {
                    float ph = seed + i * 1.7f;
                    TentacleRig.Pose p = a.pose;
                    p.curl = idleCurl + 0.35f * idleWrithe * Mathf.Sin(t * 0.43f + ph);
                    p.tipCurl = idleTipCurl * (0.8f + 0.25f * Mathf.Sin(t * 0.31f + ph * 1.3f));
                    p.tipPower = 3f;
                    p.side = 0.35f * idleWrithe * Mathf.Sin(t * 0.27f + ph * 0.7f);
                    p.twist = 0.5f * Mathf.Sin(t * 0.19f + ph);
                    p.wave = 0.55f * idleWrithe; p.sway = 0.35f * idleWrithe;
                    p.waveLength = 1.15f; p.waveSpeed = 1.5f; p.phase = ph;
                    a.pose = p;
                }
                a.Mood = mood;
                a.Glow = glow;
                a.Refresh(t + i * 0.37f);
            }

            // Eyes: turn toward what they watch, within reach of the socket; blink now and then.
            for (int i = 0; i < eyes.Length; i++)
            {
                Transform e = eyes[i];
                if (e == null) continue;
                Quaternion want = eyeRest[i];
                if (look.HasValue && e.parent != null)
                {
                    Vector3 toLocal = e.parent.InverseTransformDirection(look.Value - e.position);
                    Quaternion aim = Quaternion.LookRotation(toLocal.normalized, eyeRest[i] * Vector3.up);
                    want = Quaternion.RotateTowards(eyeRest[i], aim, 32f);
                }
                e.localRotation = dt > 0f ? Quaternion.Slerp(e.localRotation, want, 1f - Mathf.Exp(-dt * 4f)) : want;
            }
            float blinkLid = 0f;
            if (t >= nextBlink && blink < 0f) blink = t;
            if (blink >= 0f)
            {
                float k = (t - blink) / 0.35f;
                blinkLid = k < 1f ? Mathf.Sin(k * Mathf.PI) : 0f;
                if (k >= 1f) { blink = -1f; nextBlink = t + Random.Range(4f, 9f); }
                dirty = true;
            }
            if (dirty) Apply(Mathf.Max(lid, blinkLid));
        }

        void Apply(float lidNow)
        {
            dirty = false;
            if (block == null) block = new MaterialPropertyBlock();
            if (bodyRenderer != null)
            {
                bodyRenderer.GetPropertyBlock(block);
                block.SetFloat(MoodId, mood); block.SetFloat(FadeId, glow);
                bodyRenderer.SetPropertyBlock(block);
            }
            foreach (Renderer r in eyeRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetFloat(MoodId, mood); block.SetFloat(FadeId, glow);
                block.SetFloat(PupilId, pupil); block.SetFloat(LidId, lidNow);
                r.SetPropertyBlock(block);
            }
        }
    }
}
