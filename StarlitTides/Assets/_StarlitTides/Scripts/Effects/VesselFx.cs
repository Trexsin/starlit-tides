// VesselFx: brings a baked boat skin to life (BoatModel puts it on the vessel). The bake leaves
// its moving parts as children named "FX ...":
//
//   FX Mote        small glow sprites: turn to the camera, twinkle and drift (embers rise
//                  on the phoenix, snow falls round the crane, wisps climb the Wanderer's
//                  rigging, the wyrm's stars wheel round it)
//   FX Glow        large soft glows and mist: turn to the camera and breathe
//   FX Petal       blossom petals in the air: fall, sway and tumble, then start again
//   FX Spin Ring   rune rings turn about their own axis
//   FX Spin Disc   rune circles on the water turn, the two in opposite ways
//   FX Light       lantern lights breathe a little; each is dimmed to what the surfaces
//                  round it can take, so a light tucked in a lantern or among blossoms
//                  never burns its neighbours white
//   FX Lantern     the Wayfarer's spirit lantern: its paper, crystal, halo, fireflies and
//                  light all burn with the boat's light meter, bright when it is full and
//                  down to an ember when it runs low (full in the Shipyard preview)
//   FX Anchor ...  empty markers for effects made at runtime
//
// The boat's own light is moved clear of a tall vessel (VesselFx.Lights). Every skin has its
// own dash (VesselFx.Legend, VesselFx.Motion); the Legendary and Mythic vessels also get
// particles that are always on.

using System.Collections.Generic;
using UnityEngine;

namespace StarlitTides
{
    public partial class VesselFx : MonoBehaviour
    {
        public string skinId;
        /// <summary>The form it is drawn in (1 to 3): the dragon's effects take their colours from it.</summary>
        public int form = 1;
        public Camera previewCamera;

        struct Part { public Transform t; public Vector3 home; public Quaternion rot; public Vector3 scale; public float phase; public bool lantern; }
        readonly List<Part> motes = new List<Part>(), glows = new List<Part>(), petals = new List<Part>(), spins = new List<Part>();
        readonly List<Light> lights = new List<Light>();
        readonly List<float> lightBase = new List<float>();
        readonly List<bool> lightLantern = new List<bool>();
        readonly List<Renderer> lanternGlass = new List<Renderer>();
        readonly List<Color> lanternEmit = new List<Color>();
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock block;
        LightMeter meter;
        float level = 1f, petalTime, rousedUntil, roused;
        Vector3 calmScale, calmAt;
        bool begun;

        void Start() { Begin(); }

        public void Begin()
        {
            if (begun) return;
            begun = true;
            calmScale = transform.localScale;
            calmAt = transform.localPosition;
            int i = 0;
            BoatController boat = GetComponentInParent<BoatController>();
            if (boat == null && previewCamera == null) boat = BoatController.Instance;
            if (boat != null) meter = boat.lightMeter;
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                bool inLantern = InLantern(t);
                var p = new Part { t = t, home = t.localPosition, rot = t.localRotation, scale = t.localScale, phase = Hash(i++), lantern = inLantern };
                if (inLantern)
                {
                    Renderer r = t.GetComponent<MeshRenderer>();
                    if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty(EmissionId) && r.sharedMaterial.IsKeywordEnabled("_EMISSION"))
                    {
                        lanternGlass.Add(r);
                        lanternEmit.Add(r.sharedMaterial.GetColor(EmissionId));
                    }
                }
                switch (t.name)
                {
                    case "FX Mote": motes.Add(p); break;
                    case "FX Glow": glows.Add(p); break;
                    case "FX Petal": petals.Add(p); break;
                    case "FX Spin Ring":
                    case "FX Spin Disc": spins.Add(p); break;
                }
                if (t.name == "FX Light")
                {
                    Light l = t.GetComponent<Light>();
                    if (l != null) { lights.Add(l); lightBase.Add(l.intensity); lightLantern.Add(inLantern); }
                }
            }
            TameLights();
            BeginLegend();
        }

        /// <summary>The Dragon Wakes: it swells up in a blaze of its own dash effects, and stays so for 'seconds'.</summary>
        public void Rouse(float seconds)
        {
            rousedUntil = Time.time + seconds;
            StartDash(Vector3.forward);
        }

        // A roused dragon is a fifth larger; its waterline stays where it was.
        void Swell()
        {
            float want = Time.time < rousedUntil ? 1f : 0f;
            if (roused == want) return;
            roused = Mathf.MoveTowards(roused, want, Time.deltaTime / 0.35f);
            float grow = 1f + 0.2f * UiKit.EaseOutBack(roused);
            transform.localScale = calmScale * grow;
            transform.localPosition = calmAt + Vector3.down * (0.17f * calmScale.y * (grow - 1f));
        }

        void OnDestroy() { OnDestroyLegend(); OnDestroyLights(); }

        static bool InLantern(Transform t)
        {
            for (Transform p = t; p != null; p = p.parent) if (p.name == "FX Lantern") return true;
            return false;
        }

        /// <summary>The lantern's brightness from the light meter: 0.12 at an empty meter, 1 when full, more on a pickup.</summary>
        float LanternLevel(float t)
        {
            if (previewCamera != null || meter == null) return 1f + 0.04f * Mathf.Sin(t * 1.7f);
            return Mathf.Lerp(0.12f, 1f, Mathf.Clamp01(meter.Glow)) + Mathf.Max(0f, meter.Glow - 1f) * 0.8f;
        }

        static float Hash(int i) { return Mathf.Repeat(Mathf.Sin(i * 12.9898f) * 43758.5453f, 1f); }

        void LateUpdate()
        {
            Camera cam = previewCamera != null ? previewCamera : Camera.main;
            float t = Application.isPlaying ? Time.time : 0f;
            Quaternion face = cam != null ? cam.transform.rotation : Quaternion.identity;
            float dt = previewCamera != null ? Time.unscaledDeltaTime : Time.deltaTime;
            float want = LanternLevel(t) + (skinId == "wayfarer" ? DashPulse * 1.4f : 0f);   // the spirit lantern flares on a dash
            level = Mathf.Lerp(level, want, Application.isPlaying ? 1f - Mathf.Exp(-Time.deltaTime * 12f) : 1f);
            UpdateLantern();
            if (Application.isPlaying) { Swell(); UpdateLegend(dt); }
            float flare = 1f + DashPulse * 0.9f;                    // a dash makes the motes and glows flare
            spinAngle += dt * (18f + DashPulse * 320f);
            petalTime += dt * (1f + DashPulse * 5f);                 // a dash whirls the petals

            for (int i = 0; i < motes.Count; i++)
            {
                Part p = motes[i];
                if (p.t == null) continue;
                p.t.localPosition = MoteAt(p, t);
                float tw = 0.65f + 0.35f * Mathf.Sin(t * (2f + p.phase * 3f) + p.phase * 20f);
                if (p.lantern) tw *= Mathf.Lerp(0.2f, 1f, Mathf.Clamp01(level)) + Mathf.Max(0f, level - 1f) * 0.5f;
                p.t.localScale = p.scale * (tw * flare * MoteFade(p, t));
                p.t.rotation = face;
            }
            for (int i = 0; i < glows.Count; i++)
            {
                Part p = glows[i];
                if (p.t == null) continue;
                float breathe = 0.92f + 0.08f * Mathf.Sin(t * (p.lantern ? 2.3f : 0.7f) + p.phase * 6f);
                if (p.lantern) breathe *= Mathf.Lerp(0.3f, 1f, Mathf.Clamp01(level)) + Mathf.Max(0f, level - 1f) * 0.6f;
                p.t.localScale = p.scale * (breathe * flare);
                p.t.rotation = face;
                p.t.localPosition = p.home + SwayAt(p.t, p.home);          // the wyrm's glows ride its ripple
            }
            for (int i = 0; i < petals.Count; i++)
            {
                Part p = petals[i];
                if (p.t == null) continue;
                float pt = Application.isPlaying ? petalTime : 0f;
                float f = Mathf.Repeat(pt * 0.08f + p.phase, 1f);
                p.t.localPosition = p.home + new Vector3(Mathf.Sin(pt * 0.9f + p.phase * 9f) * 0.12f, 0.6f - f * 1.4f, Mathf.Cos(pt * 0.7f + p.phase * 7f) * 0.12f - f * 0.6f);
                p.t.localScale = p.scale * Ends(f);                   // shrink away before it starts again at the top
                p.t.localRotation = p.rot * Quaternion.Euler(pt * 70f * (0.5f + p.phase), pt * 40f, pt * 55f * p.phase);
            }
            for (int i = 0; i < spins.Count; i++)
            {
                Part p = spins[i];
                if (p.t == null) continue;
                if (p.t.name == "FX Spin Ring") { p.t.localRotation = p.rot * Quaternion.Euler(0f, spinAngle, 0f); p.t.localPosition = p.home + SwayAt(p.t, p.home); }
                else p.t.localRotation = Quaternion.Euler(0f, t * (i % 2 == 0 ? 9f : -13f), 0f) * p.rot;
            }
            for (int i = 0; i < lights.Count; i++)
                if (lights[i] != null) lights[i].intensity = lightBase[i] * (0.95f + 0.05f * Mathf.Sin(t * 1.3f + i * 2.1f)) * (lightLantern[i] ? level : 1f);
        }

        void UpdateLantern()
        {
            if (lanternGlass.Count == 0) return;
            if (block == null) block = new MaterialPropertyBlock();
            float k = Mathf.Lerp(0.15f, 1f, Mathf.Clamp01(level)) + Mathf.Max(0f, level - 1f);
            for (int i = 0; i < lanternGlass.Count; i++)
            {
                Renderer r = lanternGlass[i];
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(EmissionId, lanternEmit[i] * k);
                r.SetPropertyBlock(block);
            }
        }

        /// <summary>0 at both ends of a 0..1 loop, 1 in between: a looping sprite fades out and back in instead of jumping.</summary>
        static float Ends(float f) { return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(f, 1f - f) * 6f)); }

        /// <summary>The motes that loop (embers, wisps, snow) shrink to nothing where they wrap round.</summary>
        float MoteFade(Part p, float t)
        {
            switch (skinId)
            {
                case "phoenix": return Ends(Mathf.Repeat(t * 0.22f + p.phase, 1f));
                case "wanderer": return Ends(Mathf.Repeat(t * 0.08f + p.phase, 1f));
                case "crane": return Ends(Mathf.Repeat(t * 0.1f + p.phase, 1f));
                default: return 1f;
            }
        }

        Vector3 MoteAt(Part p, float t)
        {
            switch (skinId)
            {
                case "phoenix":                                             // embers rise and fade at the top
                {
                    float f = Mathf.Repeat(t * 0.22f + p.phase, 1f);
                    return p.home + new Vector3(Mathf.Sin(t * 1.3f + p.phase * 11f) * 0.06f, (f - 0.5f) * 1.2f, 0f);
                }
                case "wanderer":                                            // ghost-light wisps climb slowly
                {
                    float f = Mathf.Repeat(t * 0.08f + p.phase, 1f);
                    return p.home + new Vector3(Mathf.Sin(t * 0.8f + p.phase * 9f) * 0.08f, (f - 0.5f) * 0.9f, Mathf.Cos(t * 0.6f + p.phase * 7f) * 0.08f);
                }
                case "crane":                                               // snow falls
                {
                    float f = Mathf.Repeat(t * 0.1f + p.phase, 1f);
                    return p.home + new Vector3(Mathf.Sin(t * 0.7f + p.phase * 9f) * 0.05f, (0.5f - f) * 1.0f, 0f);
                }
                case "wyrm":                                                // stars wheel round the ship
                {
                    float a = t * 0.12f;
                    Vector3 h = p.home;
                    float c = Mathf.Cos(a), s = Mathf.Sin(a);
                    return new Vector3(h.x * c - h.z * s, h.y + Mathf.Sin(t + p.phase * 6f) * 0.04f, h.x * s + h.z * c);
                }
                case "wayfarer":                                            // fireflies loop round the lantern
                    return p.home + new Vector3(Mathf.Sin(t * 0.9f + p.phase * 9f) * 0.07f, Mathf.Sin(t * 1.3f + p.phase * 5f) * 0.05f, Mathf.Cos(t * 0.7f + p.phase * 7f) * 0.07f);
                default:                                                    // a gentle bob
                    return p.home + new Vector3(0f, Mathf.Sin(t * 0.9f + p.phase * 6f) * 0.04f, 0f);
            }
        }
    }
}
