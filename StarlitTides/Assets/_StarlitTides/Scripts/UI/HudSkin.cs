// HudSkin: the look of the in-game HUD.
//
// The HUD's pieces are built with the scene (Editor/UIBuilder); this restyles
// and rearranges them at runtime, so the layout can change without
// rebuilding the scene:
//
//   top-left     light meter: a glass dial with a thick ring and tick marks;
//                level, XP and blessings beside it (XpHud)
//   top-centre   voyage progress (VoyageHud), the combo under it (ComboHud)
//   top-right    score, best, then Starburst
//   centre       the zone banner; the small words beside the boat
//   bottom       abilities and dash (XpHud); a quiet photo-mode hint, right
//
// Text gets a soft shadow so it reads on the bright sunset sky as well as at
// night.

using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlitTides
{
    public static class HudSkin
    {
        public const float Margin = 40f;

        // A radial arc the same way round as the meter's fill (from the top, anticlockwise), just outside the dial.
        static Image ReserveArc(string name, Transform meter, Color color)
        {
            Image img = UiKit.Image(name, meter, UiKit.RingMid, color, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(194f, 194f));
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Top;
            img.fillClockwise = false;
            img.fillAmount = 0f;
            img.raycastTarget = false;
            img.enabled = false;
            return img;
        }

        public static void Apply(HudView hud)
        {
            if (hud == null || hud.meterFill == null) return;
            Transform canvas = hud.transform;
            Vector2 centre = new Vector2(0.5f, 0.5f);

            // ---------------------------------------------------------------- light meter
            RectTransform meter = (RectTransform)hud.meterFill.transform.parent;
            meter.anchoredPosition = new Vector2(Margin, -30f);
            meter.sizeDelta = new Vector2(150f, 150f);
            if (hud.meterGlow != null)
            {
                hud.meterGlow.sprite = UiKit.Glow;
                hud.meterGlow.rectTransform.sizeDelta = new Vector2(250f, 250f);
            }
            Image disc = UiKit.Image("Disc", meter, UiKit.Circle, new Color(0.02f, 0.03f, 0.08f, 0.62f), centre, Vector2.zero, new Vector2(128f, 128f));
            disc.transform.SetSiblingIndex(hud.meterGlow != null ? hud.meterGlow.transform.GetSiblingIndex() + 1 : 0);
            Image dial = UiKit.Image("Dial", meter, UiKit.Ticks, new Color(1f, 1f, 1f, 0.22f), centre, Vector2.zero, new Vector2(176f, 176f));
            dial.transform.SetSiblingIndex(disc.transform.GetSiblingIndex() + 1);
            Transform track = meter.Find("Track");
            if (track != null)
            {
                Image t = track.GetComponent<Image>();
                t.sprite = UiKit.Ring;
                t.color = new Color(1f, 1f, 1f, 0.1f);
                t.rectTransform.sizeDelta = new Vector2(150f, 150f);
            }
            hud.meterFill.sprite = UiKit.Ring;
            hud.meterFill.rectTransform.sizeDelta = new Vector2(150f, 150f);
            Image rim = UiKit.Image("Rim", meter, UiKit.RingThin, new Color(1f, 1f, 1f, 0.16f), centre, Vector2.zero, new Vector2(154f, 154f));
            rim.transform.SetSiblingIndex(hud.meterFill.transform.GetSiblingIndex() + 1);
            // Reserve arc outside the dial: the extra room Deep Lantern adds, filling with light past 100%.
            hud.reserveTrack = ReserveArc("Reserve Track", meter, new Color(1f, 0.82f, 0.45f, 0.18f));
            hud.reserveFill = ReserveArc("Reserve Fill", meter, new Color(1f, 0.82f, 0.45f, 1f));
            hud.reserveTrack.transform.SetSiblingIndex(rim.transform.GetSiblingIndex() + 1);
            hud.reserveFill.transform.SetSiblingIndex(hud.reserveTrack.transform.GetSiblingIndex() + 1);
            if (hud.meterText != null)
            {
                hud.meterText.fontSize = 40f;
                hud.meterText.rectTransform.anchoredPosition = new Vector2(0f, 7f);
                hud.meterText.color = new Color(0.94f, 0.97f, 1f);
                UiKit.Shadow(hud.meterText);
                hud.meterText.transform.SetAsLastSibling();
            }
            Transform caption = meter.Find("Caption");
            if (caption != null)
            {
                TextMeshProUGUI c = caption.GetComponent<TextMeshProUGUI>();
                c.fontSize = 13f;
                c.characterSpacing = 7f;
                c.rectTransform.anchoredPosition = new Vector2(2f, -25f);
                caption.SetAsLastSibling();
            }
            if (hud.damageText != null) { hud.damageText.font = UiKit.BodyFont; hud.damageText.fontSharedMaterial = UiKit.BodyFont.material; hud.damageText.fontSize = 32f; hud.damageText.fontStyle = FontStyles.Bold; UiKit.Shadow(hud.damageText); hud.damageText.transform.SetAsLastSibling(); }

            // ---------------------------------------------------------------- score, best
            Vector2 topRight = new Vector2(1f, 1f);
            if (hud.scoreText != null)
            {
                Image shade = UiKit.Image("Score Shade", canvas, UiKit.Glow, new Color(0.01f, 0.01f, 0.05f, 0.42f), topRight, new Vector2(70f, 90f), new Vector2(760f, 380f));
                shade.transform.SetSiblingIndex(0);
                Place(hud.scoreText.rectTransform, topRight, new Vector2(-Margin, -22f), new Vector2(600f, 76f));
                hud.scoreText.fontSize = 62f;
                hud.scoreText.characterSpacing = 1f;
                UiKit.Shadow(hud.scoreText, 0.45f, 0.7f);
            }
            if (hud.bestText != null)
            {
                Place(hud.bestText.rectTransform, topRight, new Vector2(-Margin - 2f, -96f), new Vector2(600f, 28f));
                hud.bestText.fontSize = 17f;
                hud.bestText.characterSpacing = 6f;
                hud.bestText.color = new Color(0.72f, 0.78f, 0.9f, 0.85f);
                UiKit.Shadow(hud.bestText);
                Image rule = UiKit.Image("Score Rule", canvas, UiKit.FadeSide, new Color(1f, 0.82f, 0.5f, 0.45f), topRight, new Vector2(-Margin, -128f), new Vector2(240f, 1.5f));
                rule.rectTransform.pivot = new Vector2(1f, 0.5f);
                rule.rectTransform.anchoredPosition = new Vector2(-Margin + 40f, -128f);
            }

            // ---------------------------------------------------------------- combo (upper middle, under the voyage plate, above the sea)
            if (hud.comboGroup != null)
            {
                RectTransform combo = (RectTransform)hud.comboGroup.transform;
                Place(combo, new Vector2(0.5f, 1f), new Vector2(0f, -192f), new Vector2(700f, 160f));
                combo.pivot = new Vector2(0.5f, 0.5f);
                combo.localScale = Vector3.one * 0.7f;
                hud.comboFx = combo.gameObject.AddComponent<ComboHud>();
                hud.comboFx.Build(hud);
            }
            // ---------------------------------------------------------------- Starburst (right, under the score)
            if (hud.starburstGroup != null)
            {
                RectTransform star = (RectTransform)hud.starburstGroup.transform;
                Place(star, topRight, new Vector2(-Margin, -146f), new Vector2(480f, 60f));
                foreach (RectTransform child in star)
                {
                    child.anchorMin = child.anchorMax = child.pivot = topRight;
                    TextMeshProUGUI text = child.GetComponent<TextMeshProUGUI>();
                    if (text != null)
                    {
                        text.alignment = TextAlignmentOptions.Right;
                        text.fontSize = 22f;
                        child.anchoredPosition = Vector2.zero;
                        child.sizeDelta = new Vector2(480f, 32f);
                        UiKit.Shadow(text);
                    }
                    else
                    {
                        child.anchoredPosition = new Vector2(0f, -38f);
                        child.sizeDelta = new Vector2(240f, 5f);
                        if (hud.starburstBar != null) hud.starburstBar.fillOrigin = (int)Image.OriginHorizontal.Right;
                    }
                }
            }

            // ---------------------------------------------------------------- the words beside the boat and the zone banner
            if (hud.popupText != null)
            {
                hud.popupText.font = UiKit.BodyFont;
                hud.popupText.fontSharedMaterial = UiKit.BodyFont.material;
                hud.popupText.fontSize = 30f;
                hud.popupText.fontStyle = FontStyles.Bold;
                hud.popupText.characterSpacing = 0f;
                hud.popupText.textWrappingMode = TextWrappingModes.NoWrap;
                UiKit.Shadow(hud.popupText);
            }
            if (hud.zoneTitle != null)
            {
                UiKit.Shadow(hud.zoneTitle, 0.5f, 0.55f);
                Image back = UiKit.Image("Zone Backing", canvas, UiKit.Glow, new Color(0.02f, 0.015f, 0.06f, 0f), centre, new Vector2(0f, 350f), new Vector2(1500f, 300f));
                back.transform.SetSiblingIndex(hud.zoneTitle.transform.GetSiblingIndex());
                hud.zoneBacking = back;
            }
            if (hud.zoneSubtitle != null) UiKit.Shadow(hud.zoneSubtitle);

            // ---------------------------------------------------------------- the info line becomes a quiet hint, bottom-right
            Transform infoBack = canvas.Find("Info Backing");
            if (infoBack != null) infoBack.gameObject.SetActive(false);
            if (hud.infoText != null)
            {
                Place(hud.infoText.rectTransform, new Vector2(1f, 0f), new Vector2(-Margin, 24f), new Vector2(400f, 28f));
                hud.infoText.alignment = TextAlignmentOptions.Right;
                hud.infoText.fontSize = 16f;
                hud.infoText.characterSpacing = 4f;
                hud.infoText.color = new Color(0.62f, 0.68f, 0.82f, 0.75f);
                hud.infoText.text = Application.isMobilePlatform ? "" : "<color=#FFD27A>P</color>   PHOTO";   // no keyboard on a phone
                UiKit.Shadow(hud.infoText);
            }
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }
    }
}
