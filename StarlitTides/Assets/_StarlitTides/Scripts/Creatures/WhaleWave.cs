// WhaleWave: one piece of a glowing wave pushed out by the whale.
//
// It's an Obstacle (crash into it and you lose light), but it rolls toward you
// faster than the tide and rises up and settles as it travels.

using UnityEngine;

namespace StarlitTides
{
    public class WhaleWave : Obstacle
    {
        [Tooltip("How much faster than the tide the wave rolls toward you.")]
        public float surgeSpeed = 6f;
        public float lifeTime = 9f;
        [Tooltip("Height of the crest (1 = as built). The Rogue Wave sea event raises it after spawning.")]
        public float heightScale = 1f;
        [Tooltip("Brightness of the crest and of the sea glow under it (1 = as built). The Rogue Wave sea event dims it after spawning, so the gap is harder to read from far off.")]
        public float glow = 1f;

        Vector3 baseScale = Vector3.one;
        Renderer[] crests;
        WaterDisturber seaGlow;
        MaterialPropertyBlock block;
        Color baseColor, baseFoam;
        float shownGlow = 1f;
        static readonly int ColorId = Shader.PropertyToID("_Color"), FoamId = Shader.PropertyToID("_FoamColor");

        protected override void Awake()
        {
            base.Awake();
            if (visual != null) baseScale = visual.localScale;
            crests = visual != null ? visual.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            seaGlow = GetComponent<WaterDisturber>();
            Material m = crests.Length > 0 ? crests[0].sharedMaterial : null;
            baseColor = m != null && m.HasProperty(ColorId) ? m.GetColor(ColorId) : Color.white;
            baseFoam = m != null && m.HasProperty(FoamId) ? m.GetColor(FoamId) : Color.white;
        }

        protected override void OnSpawned()
        {
            base.OnSpawned();
            transform.rotation = Quaternion.identity;   // always faces down the lane
            extraDrift = new Vector3(0f, 0f, -surgeSpeed);
            heightScale = 1f;
            glow = 1f;
            ApplyGlow(1f);   // pooled: undo a dimmed glow from its last use
        }

        void ApplyGlow(float g)
        {
            shownGlow = g;
            if (seaGlow != null) seaGlow.strengthMultiplier = g;
            if (crests == null) return;
            if (g >= 0.999f) { foreach (Renderer r in crests) r.SetPropertyBlock(null); return; }
            if (block == null) block = new MaterialPropertyBlock();
            block.SetColor(ColorId, baseColor * g);
            block.SetColor(FoamId, baseFoam * g);
            foreach (Renderer r in crests) r.SetPropertyBlock(block);
        }

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            if (glow != shownGlow) ApplyGlow(glow);

            // Rise up quickly, then slowly shrink away.
            float age = Time.time - SpawnTime;
            float grow = Mathf.Clamp01(age / 0.6f);
            float fade = 1f - Mathf.Clamp01((age - lifeTime * 0.7f) / (lifeTime * 0.3f));
            if (visual != null) visual.localScale = new Vector3(baseScale.x, baseScale.y * grow * fade * heightScale, baseScale.z * Mathf.Lerp(1f, heightScale, 0.5f));

            if (age > lifeTime) Despawn();
        }
    }
}
