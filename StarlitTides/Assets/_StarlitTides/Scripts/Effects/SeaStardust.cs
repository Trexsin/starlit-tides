// SeaStardust: now and then, a drift of tiny motes of light rises off the sea around the boat.
//
// Soft multicolour specks (ice blue, white, pale gold, rose, lilac) rise slowly
// off the water, wander on a gentle noise, twinkle and fade, and drift back
// with the tide like everything else on the sea. It's a rare moment: a few
// seconds of motes once every three to six minutes, nothing in between. Made at
// runtime (added by RunSystems), using VfxLibrary's plankton-spark material.

using UnityEngine;

namespace StarlitTides
{
    public class SeaStardust : MonoBehaviour
    {
        public static SeaStardust Instance { get; private set; }

        [Tooltip("Motes born per second during a drift (halved on Low quality).")]
        public float rate = 7f;
        [Tooltip("Seconds a drift keeps rising.")]
        public float driftLength = 4f;
        [Tooltip("Seconds of plain sea between drifts (random in this range).")]
        public Vector2 driftGap = new Vector2(180f, 360f);

        ParticleSystem motes;
        float nextDrift, driftUntil, rateShown = -1f;

        void OnEnable() { Instance = this; }
        void OnDisable() { if (Instance == this) Instance = null; }

        void Start()
        {
            Material mat = null;
            VfxLibrary lib = VfxLibrary.Instance;
            if (lib != null && lib.splash != null)
            {
                Transform s = lib.splash.transform.Find("Plankton Sparks");
                if (s != null && s.GetComponent<ParticleSystemRenderer>() != null) mat = s.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            }
            if (mat == null) { enabled = false; return; }

            motes = gameObject.AddComponent<ParticleSystem>();
            motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = motes.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.3f);
            main.gravityModifier = -0.012f;            // they float up, very slowly
            main.maxParticles = 160;
            Gradient tints = new Gradient();
            tints.SetKeys(new[]
            {
                new GradientColorKey(new Color(0.65f, 0.95f, 1f), 0f),
                new GradientColorKey(new Color(1f, 1f, 1f), 0.3f),
                new GradientColorKey(new Color(1f, 0.82f, 0.45f), 0.55f),
                new GradientColorKey(new Color(1f, 0.6f, 0.85f), 0.8f),
                new GradientColorKey(new Color(0.8f, 0.65f, 1f), 1f),
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(tints) { mode = ParticleSystemGradientMode.RandomColor };

            var emission = motes.emission;
            emission.rateOverTime = 0f;
            nextDrift = Time.time + Random.Range(driftGap.x, driftGap.y);

            var shape = motes.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(44f, 1.6f, 46f);

            // Wander softly.
            var noise = motes.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.15f;

            // Fade in, twinkle, fade out.
            var col = motes.colorOverLifetime;
            col.enabled = true;
            Gradient fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.18f), new GradientAlphaKey(0.75f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;
            var size = motes.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.3f), new Keyframe(0.2f, 1f), new Keyframe(0.35f, 0.6f), new Keyframe(0.5f, 1.1f),
                new Keyframe(0.65f, 0.55f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0.2f)));

            // The tide carries them past, like the sea under them.
            var vel = motes.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0f);
            vel.y = new ParticleSystem.MinMaxCurve(0f);
            vel.z = new ParticleSystem.MinMaxCurve(0f);

            ParticleSystemRenderer r = GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            Follow();
            motes.Play();
        }

        void LateUpdate()
        {
            if (motes == null) return;
            Follow();
            if (Time.time >= nextDrift)
            {
                driftUntil = Time.time + driftLength;
                nextDrift = driftUntil + Random.Range(driftGap.x, driftGap.y);
            }
            float want = Time.time < driftUntil ? (Shader.IsKeywordEnabled("STARLIT_QUALITY_LOW") ? rate * 0.5f : rate) : 0f;
            if (want != rateShown)
            {
                rateShown = want;
                var emission = motes.emission;
                emission.rateOverTime = want;
            }
            float tide = OceanController.Instance != null ? OceanController.Instance.tideSpeed : 0f;
            var vel = motes.velocityOverLifetime;
            vel.z = new ParticleSystem.MinMaxCurve(-tide);
        }

        // Stay over the water ahead of and around the boat, about a metre up.
        void Follow()
        {
            Vector3 at = BoatController.Instance != null ? BoatController.Instance.transform.position : Vector3.zero;
            float sea = OceanController.Instance != null ? OceanController.Instance.transform.position.y : 0f;
            transform.position = new Vector3(at.x, sea + 1.1f, at.z + 14f);
        }
    }
}
