// Orb: a glowing ball of plankton light that refills the boat's light.
//
// It floats just above the water, spins and pulses. When the boat touches it:
// light comes back, points are added, sparks burst out, a glowing ripple
// spreads on the sea, and the orb goes back to the pool.
//
// The look is dressed in code (no prefab rebuild): a faceted gem of light
// inside two thin rings that precess like an astrolabe, and a four-ray star
// flare that twinkles. It's the one round, ringed thing on the sea, so it
// never reads as a lantern, a warning light or a creature's glow.
// Golden orbs (the Starburst trail) swap the gem for a little gold star.

using System;
using UnityEngine;

namespace StarlitTides
{
    public class Orb : DriftingObject
    {
        public static event Action<Orb> OnCollected;

        [Header("Orb")]
        [Tooltip("How much light it gives back (0.12 = 12% of the meter).")]
        public float lightValue = 0.12f;
        public float spinSpeed = 90f;
        public Transform visual;
        public float pulseAmount = 0.08f;

        // Hidden orbs stay invisible until the lighthouse beam finds them.
        [HideInInspector] public bool isHidden;
        // True if this orb started hidden (it's worth a bonus even after it's revealed).
        public bool IsSecret { get; private set; }
        /// <summary>Which orb chain this orb belongs to (0 = none). Set by the OrbSpawner.</summary>
        [NonSerialized] public int chainId;

        /// <summary>XP this orb gives (LevelSystem). Orbs dropped by stunned creatures give half.</summary>
        [NonSerialized] public float xpValue = 1f;

        /// <summary>A dare orb: the last orb of some chains, close to a rock, worth more light (rose-gold rings).</summary>
        public bool IsDare { get; private set; }

        /// <summary>A golden orb from the Starburst trail (bonus points, gold look).</summary>
        public bool IsGolden { get; private set; }
        [NonSerialized] public int goldenBonus = 40;

        Vector3 baseScale = Vector3.one;
        bool collected;
        protected Transform ringA, ringB, twinkle;
        protected MeshRenderer ringARenderer, ringBRenderer, twinkleRenderer;
        MeshRenderer coreRenderer;
        Mesh coreMesh;
        Material coreMaterial;
        bool canBeGolden;
        protected float ringTilt = 1f;
        static Mesh gemMesh;
        Collider[] colliders;
        WaterDisturber glow;
        float defaultLightValue;

        void Awake()
        {
            if (visual == null && transform.childCount > 0) visual = transform.GetChild(0);
            if (visual != null) baseScale = visual.localScale;
            colliders = GetComponentsInChildren<Collider>(true);
            glow = GetComponent<WaterDisturber>();
            defaultLightValue = lightValue;
            if (visual != null) Dress();
        }

        static Color RingCyan { get { return new Color(0.45f, 1.9f, 2.4f); } }
        static Color RingGold { get { return new Color(2.6f, 1.75f, 0.5f); } }

        /// <summary>Builds the orb's look on top of the prefab's gem and halo.</summary>
        protected virtual void Dress()
        {
            Transform crystal = visual.Find("Crystal");
            coreRenderer = crystal != null ? crystal.GetComponent<MeshRenderer>() : null;
            if (coreRenderer != null)
            {
                MeshFilter mf = coreRenderer.GetComponent<MeshFilter>();
                if (gemMesh == null)
                {
                    var mb = new MeshBuilder(1);
                    ProcMesh.Icosphere(mb, 0, Vector3.zero, 0.3f, 2, 5, 0.04f);
                    gemMesh = mb.ToMesh("Orb Gem");
                }
                if (mf != null) { mf.sharedMesh = gemMesh; coreMesh = gemMesh; }
                coreMaterial = coreRenderer.sharedMaterial;
                canBeGolden = true;
            }
            AddRings(0.95f, 0.76f, 1.75f, RingCyan, new Color(0.7f, 1.9f, 2.3f));
        }

        protected void AddRings(float sizeA, float sizeB, float twinkleSize, Color ring, Color flare)
        {
            ringARenderer = PropLook.Child(visual, "Ring A", PropMeshes.Ring, PropLook.Shared(ring, 1.3f, 0.5f));
            ringBRenderer = PropLook.Child(visual, "Ring B", PropMeshes.Ring, PropLook.Shared(ring * 0.8f, 1.1f, 0.5f));
            ringA = ringARenderer.transform; ringA.localScale = Vector3.one * sizeA;
            ringB = ringBRenderer.transform; ringB.localScale = Vector3.one * sizeB;
            twinkleRenderer = PropLook.Child(visual, "Twinkle", PropMeshes.Twinkle, PropLook.Shared(flare, 1f, 0f));
            twinkle = twinkleRenderer.transform; twinkle.localScale = Vector3.one * twinkleSize;
            twinkle.gameObject.AddComponent<FaceCamera>();
        }

        /// <summary>Gold look and bonus points (the Starburst trail). Reset when the orb goes back to the pool.</summary>
        public void SetGolden(bool golden)
        {
            if (!canBeGolden) return;
            IsGolden = golden;
            Material gold = golden ? GoldMaterial() : null;
            if (coreRenderer != null)
            {
                MeshFilter mf = coreRenderer.GetComponent<MeshFilter>();
                bool star = golden && gold != null;
                if (mf != null) mf.sharedMesh = star ? PropMeshes.Get(PropShape.Star) : coreMesh;
                coreRenderer.sharedMaterial = star ? gold : coreMaterial;
                coreRenderer.transform.localScale = Vector3.one * (star ? 0.85f : 1f);
            }
            Color ring = golden ? RingGold : RingCyan;
            if (ringARenderer != null) ringARenderer.sharedMaterial = PropLook.Shared(ring, 1.3f, 0.5f);
            if (ringBRenderer != null) ringBRenderer.sharedMaterial = PropLook.Shared(ring * 0.8f, 1.1f, 0.5f);
            if (twinkleRenderer != null)
                twinkleRenderer.sharedMaterial = PropLook.Shared(golden ? new Color(2.4f, 1.6f, 0.6f) : new Color(0.7f, 1.9f, 2.3f), 1f, 0f);
        }

        static Color RingDare { get { return new Color(2.7f, 1.35f, 1.75f); } }

        /// <summary>Rose-gold rings and a bigger flare, so the risky orb beside a rock reads as worth the risk.</summary>
        public void SetDare(bool dare)
        {
            if (!canBeGolden) return;
            IsDare = dare;
            Color ring = dare ? RingDare : RingCyan;
            if (ringARenderer != null) ringARenderer.sharedMaterial = PropLook.Shared(ring, 1.3f, 0.5f);
            if (ringBRenderer != null) ringBRenderer.sharedMaterial = PropLook.Shared(ring * 0.8f, 1.1f, 0.5f);
            if (twinkleRenderer != null)
                twinkleRenderer.sharedMaterial = PropLook.Shared(dare ? new Color(2.6f, 1.6f, 1.9f) : new Color(0.7f, 1.9f, 2.3f), 1f, 0f);
            if (ringA != null) ringA.localScale = Vector3.one * (dare ? 1.15f : 0.95f);
            if (ringB != null) ringB.localScale = Vector3.one * (dare ? 0.92f : 0.76f);
        }

        static Material goldMaterial;
        static Material GoldMaterial()
        {
            if (goldMaterial != null) return goldMaterial;
            PowerUpManager power = PowerUpManager.Instance;
            if (power == null || power.starPickupPrefab == null) return null;
            Transform crystal = power.starPickupPrefab.transform.Find("Visual/Crystal");
            MeshRenderer r = crystal != null ? crystal.GetComponent<MeshRenderer>() : null;
            goldMaterial = r != null ? r.sharedMaterial : null;
            return goldMaterial;
        }

        protected override void OnSpawned()
        {
            // Pooled orbs are re-used, so reset everything a hidden orb may have changed.
            collected = false;
            chainId = 0;
            lightValue = defaultLightValue;
            IsSecret = false;
            xpValue = 1f;
            SetHidden(false);
            if (IsGolden) SetGolden(false);
            if (IsDare) SetDare(false);
        }

        // Hidden orbs can't be seen or collected and don't glow on the water.
        public void SetHidden(bool hidden)
        {
            isHidden = hidden;
            if (hidden) IsSecret = true;
            if (visual != null) visual.gameObject.SetActive(!hidden);
            if (colliders != null)
                foreach (Collider c in colliders) c.enabled = !hidden;
            if (glow != null) glow.enabled = !hidden;
        }

        protected override void Tick(float dt)
        {
            // Moon Magnet: orbs near the boat drift into it (faster the closer they get).
            float magnet = RunModifiers.MagnetRadius;
            // Starburst pulls nearby orbs in too, so the double points are easy to gather.
            if (PowerUpManager.Instance != null && PowerUpManager.Instance.StarburstActive) magnet = Mathf.Max(magnet, 4.5f);
            BoatController boat = BoatController.Instance;
            if (magnet > 0f && !isHidden && !collected && boat != null)
            {
                Vector3 to = boat.transform.position - transform.position; to.y = 0f;
                float d = to.magnitude;
                if (d < magnet && d > 0.05f)
                {
                    float pull = Mathf.Lerp(20f, 7f, d / magnet);
                    transform.position += to / d * Mathf.Min(d, pull * dt);
                }
            }

            if (visual == null) return;

            visual.Rotate(0f, spinSpeed * dt, 0f, Space.World);
            float pulse = 1f + Mathf.Sin((Time.time + Seed) * 4f) * pulseAmount;
            visual.localScale = baseScale * pulse;

            // The rings precess like an astrolabe; the flare twinkles now and then.
            float t = Time.time + Seed;
            if (ringA != null) ringA.localRotation = Quaternion.Euler(68f * ringTilt + Mathf.Sin(t * 1.3f) * 10f, t * 150f, 0f);
            if (ringB != null) ringB.localRotation = Quaternion.Euler(-56f * ringTilt + Mathf.Cos(t * 1.1f) * 12f, -t * 105f, 0f);
            if (twinkle != null)
            {
                float flash = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 1.7f)), 6f);
                twinkle.localScale = Vector3.one * TwinkleSize * (IsDare ? 1.45f : 1f) * (0.65f + flash * 0.55f);
            }
        }

        protected virtual float TwinkleSize { get { return 1.75f; } }

        // "virtual" so special pickups (like the golden star) can do something else.
        public virtual void Collect(BoatController boat)
        {
            if (collected) return;
            collected = true;

            if (boat != null && boat.lightMeter != null) boat.lightMeter.Add(lightValue);
            if (ScoreManager.Instance != null)
            {
                ScoreManager.Instance.AddOrb();
                if (IsGolden) ScoreManager.Instance.AddBonus(goldenBonus);
            }

            Vector3 position = transform.position;
            if (VfxLibrary.Instance != null) VfxLibrary.Instance.Play(VfxLibrary.Instance.orbBurst, position);
            if (OceanController.Instance != null) OceanController.Instance.AddRipple(position, 2.2f, 2.2f, 1.4f);

            if (OnCollected != null) OnCollected(this);
            Despawn();
        }
    }
}
