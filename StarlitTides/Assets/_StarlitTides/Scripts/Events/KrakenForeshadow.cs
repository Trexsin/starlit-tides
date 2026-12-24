// KrakenForeshadow: the Kraken is there the whole time before you meet it.
//
//   arrival       the moon starts to sink and dim (SkyController.moonDim, up to 0.35 by 15% of the zone)
//   15-88%        the far band's giant arms may rise and sink on the horizon (GiantArmDecor.Allowed)
//   from 72%      the sea's glow pulses in a slow double beat, like a heartbeat (VoyageDirector.bioPulse)
//   92%           a dark "island" sits dead ahead in the lane, its eye shut: the Kraken's mantle.
//                 It sinks as you come close.
//   calmed        once the Kraken is calmed the moon comes back up
//
// It also builds Kraken Hollow's scenery set while Aurora Deep is still on, so the first rows of
// the new zone don't stutter.

using UnityEngine;

namespace StarlitTides
{
    public class KrakenForeshadow : MonoBehaviour
    {
        const int Zone = 6;
        const float MoonDim = 0.35f;
        static readonly int LidId = Shader.PropertyToID("_EyeLid");

        bool calmed, islandDone;
        float moon;
        Transform island;
        Renderer[] islandEyes;
        float islandTop, islandYaw, islandZ;
        bool islandLive, islandSplashed;

        void OnEnable()
        {
            VoyageDirector.OnZoneStarted += HandleZone;
            BossDirector.OnBossCalmed += HandleCalmed;
        }

        void OnDisable()
        {
            VoyageDirector.OnZoneStarted -= HandleZone;
            BossDirector.OnBossCalmed -= HandleCalmed;
            GiantArmDecor.Allowed = false;
            if (SkyController.Instance != null) SkyController.Instance.moonDim = 0f;
            if (VoyageDirector.Instance != null) VoyageDirector.Instance.bioPulse = 1f;
        }

        void OnDestroy()
        {
            if (island != null) Destroy(island.gameObject);
        }

        void HandleZone(VoyageDirector.Zone zone, int voyage)
        {
            VoyageDirector v = VoyageDirector.Instance;
            if (v == null) return;
            if (v.ZoneIndex == Zone - 1 || v.ZoneIndex == Zone)
            {
                if (AmbientSeaField.Instance != null) AmbientSeaField.Instance.PrepareRuntimeSet(HollowScenery.SetIndex);
            }
            if (v.ZoneIndex == Zone) { calmed = false; islandDone = false; }
        }

        void HandleCalmed(Boss b)
        {
            if (b is Kraken) calmed = true;
        }

        void Update()
        {
            VoyageDirector v = VoyageDirector.Instance;
            GameManager game = GameManager.Instance;
            SkyController sky = SkyController.Instance;
            bool inMenu = game == null || game.State == GameState.Menu || game.State == GameState.Intro;
            bool here = v != null && !inMenu && v.ZoneIndex == Zone;
            float p = here ? v.ZoneProgress : 0f;
            float dt = Time.deltaTime;

            // The moon sinks low through the zone's first stretch, and rises again once the Kraken is calmed.
            float want = here && !calmed ? MoonDim * Mathf.SmoothStep(0f, 1f, p / 0.15f) : 0f;
            moon = inMenu ? 0f : Mathf.MoveTowards(moon, want, dt * (calmed ? 0.08f : 0.04f));
            if (sky != null) sky.moonDim = moon;

            GiantArmDecor.Allowed = here && !calmed && p > 0.15f && p < 0.88f;

            // The heartbeat in the water.
            float beat = 0f;
            if (here && !calmed && p > 0.72f)
                beat = Heart(Time.time) * Mathf.SmoothStep(0f, 1f, (p - 0.72f) / 0.06f);
            if (v != null) v.bioPulse = 1f + 0.9f * beat;

            if (here && !calmed && !islandDone && p > 0.9f && game != null && game.IsPlaying) RaiseIsland();
            if (inMenu && islandLive) HideIsland();
            TickIsland(dt);
        }

        // Two soft beats, then a rest: lub-dub every 1.7 s.
        static float Heart(float t)
        {
            float f = Mathf.Repeat(t, 1.7f);
            float a = (f - 0.12f) / 0.08f, b = (f - 0.42f) / 0.09f;
            return Mathf.Exp(-a * a) + 0.6f * Mathf.Exp(-b * b);
        }

        // ------------------------------------------------------------------ the island

        void BuildIsland()
        {
            if (island != null) return;
            island = OctopusKit.BuildHead(OctopusKit.KrakenSpec(), null, out islandEyes);
            island.name = "Kraken Island";
            island.localScale = Vector3.one * Kraken.HeadScale;
            // Side-on, as it will be when it surfaces for the fight, so its shut eye faces the boat.
            Renderer eye = islandEyes != null && islandEyes.Length > 0 ? islandEyes[0] : null;
            if (eye != null)
            {
                Vector3 n = eye.transform.parent != null ? eye.transform.parent.forward : eye.transform.forward;
                n.y = 0f;
                if (n.sqrMagnitude > 0.001f) islandYaw = Vector3.SignedAngle(n, Vector3.back, Vector3.up);
            }
            island.rotation = Quaternion.Euler(0f, islandYaw, 0f);
            Bounds bounds = new Bounds(island.position, Vector3.zero);
            bool any = false;
            foreach (Renderer r in island.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
            }
            islandTop = any ? bounds.max.y - island.position.y : 8f;
            var block = new MaterialPropertyBlock();
            if (islandEyes != null)
                foreach (Renderer r in islandEyes)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(block);
                    block.SetFloat(LidId, 1f);   // asleep
                    r.SetPropertyBlock(block);
                }
            island.gameObject.SetActive(false);
        }

        void RaiseIsland()
        {
            islandDone = true;
            BuildIsland();
            if (island == null) return;
            islandZ = SeaEventDirector.BoatZ + 300f;
            islandLive = true;
            islandSplashed = false;
            island.gameObject.SetActive(true);
        }

        void HideIsland()
        {
            islandLive = false;
            if (island != null) island.gameObject.SetActive(false);
        }

        void TickIsland(float dt)
        {
            if (!islandLive || island == null) return;
            islandZ -= SeaEventDirector.Tide * dt;
            float ahead = islandZ - SeaEventDirector.BoatZ;
            // A low dome a few metres out of the water; it starts to sink 140 m out and is gone by 70 m.
            float sink = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(140f, 70f, ahead));
            Vector3 at = new Vector3(0f, 0f, islandZ);
            float water = BossDirector.Water(at);
            at.y = water + 4.5f - islandTop - sink * (islandTop + 10f) + Mathf.Sin(Time.time * 0.35f) * 0.25f;
            island.position = at;
            if (sink > 0.02f && !islandSplashed)
            {
                islandSplashed = true;
                SeaEventDirector.Ripple(new Vector3(0f, water, islandZ), 14f, 3f, 1.2f);
                if (AudioManager.Instance != null) AudioManager.Instance.PlayCue(AudioManager.SeaCue.MediumSplash, at, 1.2f);
            }
            if (sink >= 1f) HideIsland();
        }
    }
}
