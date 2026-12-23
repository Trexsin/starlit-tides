// ComboHud: the combo display, upper middle under the voyage plate (HudSkin places it).
//
//                 .  *   rays   *  .
//              *     x2.5  COMBO 12     *      <- glow behind, sparkles circling
//                    [=====------]             <- time left to the next orb
//
// It gets more intense as the multiplier climbs (x1 -> x6):
//   - colour: cool cyan, then gold, then coral, then violet-white at the top,
//     cycling through hues at the maximum
//   - the whole display grows, the glow grows and pulses faster, rays appear
//     and turn faster, more sparkles circle the text, rings of light beat
//     outwards from about x2.5 (faster and brighter as it climbs), and near
//     the top the whole thing trembles
//   - every orb gives a small punch; a step up in multiplier gives a big punch,
//     a white flash and a ring bursting outwards
// It steps aside while the zone banner is up, and during a card pick.
// Built on the HUD's existing combo group (HudSkin adds this and calls Build).
// Unscaled time throughout, so hit slow-downs don't slow the HUD.

using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlitTides
{
    public class ComboHud : MonoBehaviour
    {
        const int SparkleCount = 14;
        const int RayCount = 10;
        const int AuraCount = 3;

        static readonly Color Cool = new Color(0.62f, 0.93f, 1f);
        static readonly Color Gold = new Color(1f, 0.82f, 0.45f);
        static readonly Color Coral = new Color(1f, 0.52f, 0.66f);
        static readonly Color Violet = new Color(0.86f, 0.66f, 1f);

        HudView hud;
        CanvasGroup group;
        RectTransform body, rays, barRoot;
        TextMeshProUGUI text;
        Image glow, shade, ring, bar, barTrack;
        Image[] rayImages = new Image[RayCount];
        Image[] auras = new Image[AuraCount];
        Image[] sparkles = new Image[SparkleCount];
        float[] sparkleSeed = new float[SparkleCount];

        int comboShown = -1;
        float multiplierShown = -1f;
        float lastMultiplier = 1f;
        float punchTime = -10f, punchSize;
        float stepTime = -10f;
        float intensity;          // eased 0..1 from the multiplier
        float raySpin, sparkleSpin;

        public void Build(HudView owner)
        {
            hud = owner;
            group = hud.comboGroup;
            RectTransform root = (RectTransform)group.transform;
            Vector2 c = new Vector2(0.5f, 0.5f);

            // Everything that punches and trembles sits under one body.
            body = UiKit.Rect("Body", root, c, Vector2.zero, root.sizeDelta);

            glow = UiKit.Image("Glow", body, UiKit.Glow, Color.clear, c, Vector2.zero, new Vector2(520f, 220f));
            rays = UiKit.Rect("Rays", body, c, Vector2.zero, Vector2.zero);
            for (int i = 0; i < RayCount; i++)
            {
                Image r = UiKit.Image("Ray", rays, UiKit.Glow, Color.clear, c, Vector2.zero, new Vector2(16f, 300f));
                r.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i * 180f / RayCount);
                rayImages[i] = r;
            }
            for (int i = 0; i < AuraCount; i++)
                auras[i] = UiKit.Image("Aura", body, UiKit.RingThin, Color.clear, c, Vector2.zero, new Vector2(200f, 90f));
            ring = UiKit.Image("Burst", body, UiKit.RingThin, Color.clear, c, Vector2.zero, new Vector2(200f, 200f));
            // A soft dark streak right behind the text keeps it readable on the bright sunset sky.
            shade = UiKit.Image("Shade", body, UiKit.Glow, new Color(0.02f, 0.01f, 0.06f, 0.5f), c, new Vector2(0f, -6f), new Vector2(620f, 150f));
            for (int i = 0; i < SparkleCount; i++)
            {
                sparkles[i] = UiKit.Image("Sparkle", body, UiKit.Sparkle, Color.clear, c, Vector2.zero, new Vector2(22f, 22f));
                sparkleSeed[i] = Random.value;
            }

            // The existing text and bar move into the middle of the body.
            text = hud.comboText;
            if (text != null)
            {
                text.rectTransform.SetParent(body, false);
                text.rectTransform.anchorMin = text.rectTransform.anchorMax = text.rectTransform.pivot = c;
                text.rectTransform.anchoredPosition = Vector2.zero;
                text.rectTransform.sizeDelta = new Vector2(700f, 70f);
                text.alignment = TextAlignmentOptions.Center;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                UiKit.Shadow(text);
            }
            barRoot = UiKit.Rect("Timer", body, c, new Vector2(0f, -46f), new Vector2(240f, 5f));
            foreach (Transform child in root)
            {
                Image img = child.GetComponent<Image>();
                if (img == null || child == body) continue;
                if (img == hud.comboBar) bar = img; else if (child.name.Contains("Track")) barTrack = img;
            }
            PlaceBar(barTrack, new Color(1f, 1f, 1f, 0.12f));
            PlaceBar(bar, Gold);
        }

        void PlaceBar(Image img, Color color)
        {
            if (img == null) return;
            RectTransform rt = img.rectTransform;
            rt.SetParent(barRoot, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(240f, 5f);
            img.sprite = UiKit.Pill;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 6f;
            img.color = color;
        }

        void OnEnable() { ComboSystem.OnComboChanged += HandleCombo; }
        void OnDisable() { ComboSystem.OnComboChanged -= HandleCombo; }

        void HandleCombo(int combo, float multiplier)
        {
            if (combo <= 0) { lastMultiplier = 1f; return; }
            bool stepUp = multiplier > lastMultiplier + 0.01f;
            lastMultiplier = multiplier;
            punchTime = Time.unscaledTime;
            punchSize = stepUp ? 0.4f : 0.1f + 0.08f * intensity;
            if (stepUp) stepTime = Time.unscaledTime;
        }

        void Update()
        {
            if (group == null) return;
            ComboSystem combo = ComboSystem.Instance;
            GameManager game = GameManager.Instance;
            bool centreFree = game == null || game.State != GameState.LevelUp;
            bool show = combo != null && combo.Combo >= 2 && centreFree;
            float banner = Mathf.Max(hud.zoneTitle != null ? hud.zoneTitle.alpha : 0f, ZoneTitleCard.Alpha);     // the zone title sits where the combo does
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;
            group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f - banner : 0f, dt * (show ? 6f : 3f));
            if (group.alpha <= 0f || combo == null) return;

            float max = Mathf.Max(1.01f, combo.maxMultiplier);
            float target = Mathf.Clamp01((combo.Multiplier - 1f) / (max - 1f));
            intensity = Mathf.MoveTowards(intensity, target, dt * 1.5f);
            float k = intensity;
            bool maxed = combo.Multiplier >= max - 0.01f;

            // Colour climbs with the multiplier; at the top it cycles.
            Color tint = Ramp(k);
            if (maxed) tint = Color.Lerp(tint, Color.HSVToRGB(Mathf.Repeat(now * 0.35f, 1f), 0.45f, 1f), 0.6f);
            float step = 1f - Mathf.Clamp01((now - stepTime) / 0.6f);         // 1 right after a step up
            float punch = 1f - Mathf.Clamp01((now - punchTime) / 0.35f);

            // Text (only rebuilt when the numbers change).
            if (text != null)
            {
                if (combo.Combo != comboShown || !Mathf.Approximately(combo.Multiplier, multiplierShown))
                {
                    comboShown = combo.Combo;
                    multiplierShown = combo.Multiplier;
                    int light = Mathf.RoundToInt(combo.LightBonus * 100f);
                    text.text = "x" + combo.Multiplier.ToString("0.0") + "  <size=55%>COMBO " + combo.Combo
                              + (light > 0 ? "   <color=#FFE7A8>+" + light + "% LIGHT</color>" : "") + "</size>";
                }
                text.fontSize = Mathf.Lerp(46f, 64f, k);
                text.color = Color.Lerp(tint, Color.white, step * 0.8f);
            }

            // Punch, breathing, and a tremble near the top.
            float beat = 2f + k * 6f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * beat * Mathf.PI);
            float scale = (1f + 0.3f * k) * (1f + punchSize * punch * punch + 0.04f * k * pulse);
            body.localScale = Vector3.one * scale;
            float shake = Mathf.Clamp01((k - 0.55f) / 0.45f) * 3.5f + step * 6f;
            body.anchoredPosition = shake > 0f
                ? new Vector2((Mathf.PerlinNoise(now * 23f, 1.3f) - 0.5f) * 2f * shake, (Mathf.PerlinNoise(4.1f, now * 23f) - 0.5f) * 2f * shake)
                : Vector2.zero;

            // Glow behind the text.
            glow.color = UiKit.Alpha(tint, (0.14f + 0.34f * k) * (0.75f + 0.25f * pulse) + step * 0.3f);
            shade.color = new Color(0.02f, 0.01f, 0.06f, 0.4f + 0.25f * k);
            glow.rectTransform.sizeDelta = new Vector2(520f, 200f) * (1f + 0.7f * k + step * 0.5f);

            // Rays: appear from about x2, turn faster as it climbs.
            float rayA = Mathf.Clamp01((k - 0.15f) / 0.6f) * 0.38f + step * 0.35f;
            raySpin += dt * (12f + 70f * k);
            rays.localRotation = Quaternion.Euler(0f, 0f, raySpin);
            float rayLen = 220f + 200f * k + step * 160f;
            for (int i = 0; i < RayCount; i++)
            {
                float flicker = 0.7f + 0.3f * Mathf.Sin(now * (3f + i * 0.7f) + i * 1.9f);
                rayImages[i].color = UiKit.Alpha(Color.Lerp(tint, Color.white, 0.3f), rayA * flicker);
                rayImages[i].rectTransform.sizeDelta = new Vector2(14f + 8f * k, rayLen * (0.75f + 0.25f * flicker));
            }

            // Rings of light beating outwards from about x2.5, faster and brighter as it climbs.
            float auraA = Mathf.Clamp01((k - 0.3f) / 0.5f) * 0.45f;
            float auraBeat = now * (0.6f + 1.4f * k);
            for (int i = 0; i < AuraCount; i++)
            {
                float t = Mathf.Repeat(auraBeat + (float)i / AuraCount, 1f);
                auras[i].color = UiKit.Alpha(Color.Lerp(tint, Color.white, 0.25f), auraA * (1f - t) * (1f - t) * Mathf.Clamp01(t * 6f));
                float w = Mathf.Lerp(300f, 540f + 140f * k, UiKit.EaseOut(t));
                auras[i].rectTransform.sizeDelta = new Vector2(w, w * 0.34f);
            }

            // Burst ring on a step up.
            float ringT = Mathf.Clamp01((now - stepTime) / 0.7f);
            ring.color = UiKit.Alpha(Color.Lerp(tint, Color.white, 0.5f), (1f - ringT) * (1f - ringT) * 0.9f);
            ring.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(120f, 520f + 200f * k, UiKit.EaseOut(ringT));

            // Sparkles circling the text: more of them, and faster, as it climbs.
            float lit = 2f + k * (SparkleCount - 2);
            sparkleSpin += dt * (0.5f + 2.2f * k + step * 3f);
            for (int i = 0; i < SparkleCount; i++)
            {
                float on = Mathf.Clamp01(lit - i);
                float a = (float)i / SparkleCount * Mathf.PI * 2f + sparkleSpin * (i % 2 == 0 ? 1f : -0.7f);
                float rx = 210f + 40f * k + 30f * sparkleSeed[i] + step * 60f, ry = 52f + 18f * k + 10f * sparkleSeed[i];
                sparkles[i].rectTransform.anchoredPosition = new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
                float twinkle = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(now * (4f + 6f * sparkleSeed[i]) + i * 2.3f), 3f);
                Color sc = i % 3 == 0 ? Color.white : Color.Lerp(tint, Color.white, 0.4f);
                sparkles[i].color = UiKit.Alpha(sc, on * (0.35f + 0.65f * twinkle));
                float size = (14f + 14f * k) * (0.6f + 0.6f * twinkle);
                sparkles[i].rectTransform.sizeDelta = new Vector2(size, size);
                sparkles[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, now * 90f * (sparkleSeed[i] - 0.5f));
            }

            // Time left to the next orb: shrinks toward the middle, warns when nearly out.
            if (bar != null)
            {
                float left = combo.TimeLeft01;
                bar.rectTransform.localScale = new Vector3(left, 1f, 1f);
                Color bc = tint;
                if (left < 0.3f) bc = Color.Lerp(bc, new Color(1f, 0.4f, 0.4f), 0.5f + 0.5f * Mathf.Sin(now * 20f));
                bar.color = bc;
            }
            float barW = 240f + 80f * k;
            if (bar != null) bar.rectTransform.sizeDelta = new Vector2(barW, 5f);
            if (barTrack != null) barTrack.rectTransform.sizeDelta = new Vector2(barW, 5f);
        }

        static Color Ramp(float k)
        {
            if (k < 0.3f) return Color.Lerp(Cool, Gold, k / 0.3f);
            if (k < 0.65f) return Color.Lerp(Gold, Coral, (k - 0.3f) / 0.35f);
            return Color.Lerp(Coral, Violet, (k - 0.65f) / 0.35f);
        }
    }
}
