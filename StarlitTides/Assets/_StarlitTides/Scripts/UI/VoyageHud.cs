// VoyageHud: the zone you're in, how far you've sailed this run, and whether the dark is rising.
//
//              GLOW REEF  •  1.2 km
//                    7 / 12            a small count, only while something is being counted
//
// Only the distance covered is shown, never how much of the zone is left.
// (The progress bar with its par ghost is still built, hidden: showProgressBar.)
// What to do is LittleStar's to say; here there is no more than a number: sea events use SetCount(),
// activities SetActivity() on a line of their own, since one can outlast several events.
// When light fades faster (past par the dark rises; in a zone the harbour isn't ready for the deep pulls,
// Harbour.RunShortfall) the plate's edge glows violet and LittleStar says why, once a zone.
// During a boss fight a thin bar fills as the boss grows calm (SetBoss, SetCalm, ClearBoss).
//
// Added at runtime under the HUD canvas, top centre (clear of the boat), on a
// glass plate with the rest of the HUD's look (UiKit).

using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlitTides
{
    public class VoyageHud : MonoBehaviour
    {
        public static VoyageHud Instance { get; private set; }

        const float Width = 520f;
        /// <summary>The old zone progress bar (boat, par ghost, end mark). Off: it gave away how much zone is left.</summary>
        static readonly bool ShowProgressBar = false;
        static readonly Color Gold = new Color(1f, 0.82f, 0.5f);
        static readonly Color Fill = new Color(0.62f, 0.86f, 1f);
        static readonly Color Dark = new Color(0.62f, 0.38f, 1f);

        RectTransform root, boat, ghost, end;
        Image track, fill, boatGlow, ghostGlow, endGlow;
        TextMeshProUGUI zoneText, distanceText, countText, activityText;
        RectTransform bossRoot;
        Image calmFill, calmTrack, plateEdge;
        CanvasGroup bossGroup;
        bool bossOn;
        Color bossTint = Color.white;
        float calm, calmShown;
        const float CalmWidth = 300f;
        CanvasGroup group;
        TMP_FontAsset titleFont, bodyFont;
        Sprite rounded, glow;

        // Last values written to the texts, so a string is only built when something changes.
        string zoneShown;
        int distanceShown = -1;
        int darkTold = -1, deepTold = -1;   // the stage LittleStar last spoke of it in
        float edgeGlow;

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>The small count of a sea event: "7 / 12". Empty hides it.</summary>
        public void SetCount(string text, Color color)
        {
            if (countText == null) return;
            countText.text = text ?? "";
            countText.color = Bright(color);
        }

        static Color Bright(Color c) { c = Color.Lerp(c, Color.white, 0.35f); c.a = 1f; return c; }

        /// <summary>The small count of an activity: "3 / 7". Empty hides it.</summary>
        public void SetActivity(string text, Color color)
        {
            if (activityText == null) return;
            activityText.text = text ?? "";
            activityText.color = Bright(color);
        }

        /// <summary>Shows the calm bar for a boss fight.</summary>
        public void SetBoss(Color tint)
        {
            bossOn = true; bossTint = tint;
            calm = calmShown = 0f;
        }

        public void SetCalm(float value) { calm = Mathf.Clamp01(value); }

        public void ClearBoss() { bossOn = false; }

        void LateUpdate()
        {
            if (root == null && !TryBuild()) return;
            VoyageDirector voyage = VoyageDirector.Instance;
            GameManager game = GameManager.Instance;
            bool show = voyage != null && game != null && (game.IsPlaying || game.State == GameState.Paused || game.State == GameState.LevelUp);
            // The zone's big title stands right behind this row, which says the same name: the row
            // steps aside until the title has gone (not in a boss fight).
            bool title = !bossOn && ZoneTitleCard.Alpha > 0.05f;
            group.alpha = Mathf.MoveTowards(group.alpha, show && !title ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            if (voyage == null) return;

            float progress = voyage.ZoneProgress;
            float par = Mathf.Clamp01(voyage.ZoneTime / Mathf.Max(1f, voyage.ParTime));
            float dark = voyage.OverPar > 0f ? Mathf.Clamp01(0.35f + voyage.Dark01) : 0f;

            fill.fillAmount = progress;
            fill.color = Color.Lerp(Fill, Dark, dark);
            Color t = Color.Lerp(new Color(1f, 1f, 1f, 0.15f), new Color(0.3f, 0.12f, 0.5f, 0.6f), dark);
            track.color = t;

            boat.anchoredPosition = new Vector2(progress * Width, 0f);
            ghost.anchoredPosition = new Vector2(par * Width, 0f);
            Color g = Color.Lerp(new Color(1f, 1f, 1f, 0.45f), new Color(Dark.r, Dark.g, Dark.b, 0.8f), dark);
            ghostGlow.color = g;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f);
            Color bc = Gold; bc.a = 0.9f + 0.1f * pulse;
            boatGlow.color = bc;

            // The end mark glows as the zone's end comes near.
            PacingDirector pacing = PacingDirector.Instance;
            bool approach = pacing != null && pacing.ScriptedBeat == Beat.Approach;
            Color ec = Color.Lerp(new Color(0.8f, 0.75f, 1f, 0.5f), new Color(1f, 0.9f, 0.7f, 1f), approach ? pulse : 0f);
            if (bossOn) ec = Color.Lerp(bossTint, Color.white, pulse * 0.4f);
            endGlow.color = ec;
            end.localScale = Vector3.one * (approach ? 1f + 0.15f * pulse : 1f);

            UpdateBoss(pulse);

            string zoneName = voyage.Current.name;
            if (!ReferenceEquals(zoneName, zoneShown))
            {
                zoneShown = zoneName;
                zoneText.text = zoneName.ToUpper();
            }
            // Tenths of a kilometre, the precision shown.
            // The whole run's distance, not the zone's.
            float sailed = ScoreManager.Instance != null ? ScoreManager.Instance.Distance : voyage.ZoneDistance;
            int distance = Mathf.RoundToInt(sailed / 100f);
            if (distance != distanceShown)
            {
                distanceShown = distance;
                distanceText.text = (distance / 10f).ToString("0.0") + " km";
            }

            // Light is fading faster: the plate's edge glows violet, and LittleStar says why once a zone.
            bool late = voyage.OverPar > 0f, deep = !bossOn && Harbour.DeepPull > 0f;
            edgeGlow = Mathf.MoveTowards(edgeGlow, late || deep ? 1f : 0f, Time.unscaledDeltaTime);
            plateEdge.color = Color.Lerp(new Color(1f, 1f, 1f, 0.1f), new Color(Dark.r, Dark.g, Dark.b, 0.6f + 0.35f * pulse), edgeGlow);
            if (voyage.ZoneTime < 1f) darkTold = deepTold = -1;
            if (game == null || !game.IsPlaying || BossCinematic.Playing) return;
            if (deep && deepTold != voyage.Stage && voyage.ZoneTime > 7f && !LittleStar.Talking)
            {
                deepTold = voyage.Stage;
                int missing = Harbour.RunShortfall;   // (a Daily Voyage: no pearls would help)
                LittleStar.Say(LittleStar.Mood.Danger, "Your light fades faster here!" + (missing > 0 ? "\nSpend " + missing + (missing == 1 ? " pearl" : " pearls") + " at the harbour" : ""), 0, "deep");
            }
            if (late && darkTold != voyage.Stage && !LittleStar.Talking)
            {
                darkTold = voyage.Stage;
                LittleStar.Say(LittleStar.Mood.Danger, "Hurry, it's getting dark!");
            }
        }

        void UpdateBoss(float pulse)
        {
            bossGroup.alpha = Mathf.MoveTowards(bossGroup.alpha, bossOn ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            activityText.rectTransform.anchoredPosition = new Vector2(0f, bossOn || countText.text.Length > 0 ? -42f : -12f);
            if (bossGroup.alpha <= 0f) return;
            calmShown = Mathf.MoveTowards(calmShown, calm, Time.unscaledDeltaTime * 0.8f);
            calmFill.fillAmount = calmShown;
            Color c = bossTint; c.a = 1f;
            calmFill.color = Color.Lerp(c, Color.white, calmShown >= 1f ? pulse * 0.5f : 0f);
        }

        bool TryBuild()
        {
            HudView hud = HudView.Instance;
            if (hud == null) return false;
            titleFont = hud.bestText != null ? hud.bestText.font : TMP_Settings.defaultFontAsset;
            bodyFont = hud.scoreText != null ? hud.scoreText.font : titleFont;
            rounded = hud.comboBar != null ? hud.comboBar.sprite : null;
            glow = hud.meterGlow != null ? hud.meterGlow.sprite : null;

            // Top centre, in one row: the name and the distance sailed.
            root = Rect("Voyage", hud.transform, new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(Width, 24f));
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            // A soft shade behind the row and the lines under it, so they read on the bright sunset sky too.
            Picture("Shade", root, UiKit.Glow, new Color(0.02f, 0.01f, 0.06f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -26f), new Vector2(ShowProgressBar ? Width + 900f : 900f, 210f));
            float plateW = ShowProgressBar ? Width + 420f : 440f;
            Image plate = UiKit.Image("Plate", root, UiKit.Pill, new Color(0.02f, 0.03f, 0.08f, 0.62f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(plateW, 40f), true, 0.8f);
            plateEdge = UiKit.Image("Plate Edge", root, UiKit.OutlineThin, new Color(1f, 1f, 1f, 0.1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(plateW, 40f), true, 0.5f);
            plate.raycastTarget = false;

            Vector2 left = new Vector2(0f, 0.5f);
            // With the bar: name left of it, distance right of it. Without: either side of a small diamond.
            Vector2 mid = new Vector2(0.5f, 0.5f);
            zoneText = Label("Zone", root, "", titleFont, 16, new Color(1f, 0.86f, 0.62f, 0.95f), TextAlignmentOptions.Right,
                             ShowProgressBar ? left : mid, new Vector2(ShowProgressBar ? -24f : -16f, 0f), new Vector2(300, 24));
            zoneText.rectTransform.pivot = new Vector2(1f, 0.5f);
            zoneText.characterSpacing = 5f;
            distanceText = Label("Distance", root, "", bodyFont, 16, UiKit.Ink, TextAlignmentOptions.Left,
                                 ShowProgressBar ? new Vector2(1f, 0.5f) : mid, new Vector2(ShowProgressBar ? 24f : 16f, 0f), new Vector2(220, 24));
            distanceText.rectTransform.pivot = new Vector2(0f, 0.5f);
            if (!ShowProgressBar) Picture("Dot", root, UiKit.Diamond, new Color(1f, 0.82f, 0.5f, 0.8f), mid, Vector2.zero, new Vector2(7, 7));

            RectTransform bar = Rect("Bar", root, left, new Vector2(0f, 0f), new Vector2(Width, 6f));
            track = Picture("Track", bar, UiKit.Pill, new Color(1f, 1f, 1f, 0.15f), left, Vector2.zero, new Vector2(Width, 6f));
            track.type = Image.Type.Sliced;
            track.pixelsPerUnitMultiplier = 5f;
            fill = Picture("Fill", bar, UiKit.Pill, Fill, left, Vector2.zero, new Vector2(Width, 6f));
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 0f;

            end = Rect("End", bar, left, new Vector2(Width, 0f), new Vector2(26, 26));
            endGlow = Picture("Glow", end, UiKit.Glow, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30, 30));
            Picture("Core", end, UiKit.Diamond, new Color(1f, 1f, 1f, 0.95f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(11, 11));

            ghost = Rect("Par", bar, left, Vector2.zero, new Vector2(18, 18));
            ghostGlow = Picture("Glow", ghost, UiKit.Diamond, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(9, 9));

            boat = Rect("Boat", bar, left, Vector2.zero, new Vector2(30, 30));
            boatGlow = Picture("Glow", boat, UiKit.Glow, Gold, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34, 34));
            Picture("Core", boat, UiKit.Sparkle, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18, 18));
            bar.gameObject.SetActive(ShowProgressBar);

            countText = Label("Count", root, "", bodyFont, 24, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, -12f), new Vector2(900, 30));
            UiKit.Shadow(countText);
            countText.rectTransform.pivot = new Vector2(0.5f, 1f);
            countText.fontStyle = FontStyles.Bold;
            activityText = Label("Activity", root, "", bodyFont, 24, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, -42f), new Vector2(900, 28));
            UiKit.Shadow(activityText);
            activityText.rectTransform.pivot = new Vector2(0.5f, 1f);
            activityText.fontStyle = FontStyles.Bold;

            // The boss's calm bar
            bossRoot = Rect("Boss", root, new Vector2(0.5f, 0f), new Vector2(0f, -22f), new Vector2(CalmWidth, 20f));
            bossGroup = bossRoot.gameObject.AddComponent<CanvasGroup>();
            bossGroup.alpha = 0f;
            Vector2 bl = new Vector2(0f, 0.5f);
            calmTrack = Picture("Track", bossRoot, UiKit.Pill, new Color(1f, 1f, 1f, 0.15f), bl, Vector2.zero, new Vector2(CalmWidth, 8f));
            calmTrack.type = Image.Type.Sliced;
            calmTrack.pixelsPerUnitMultiplier = 4f;
            calmFill = Picture("Fill", bossRoot, UiKit.Pill, Gold, bl, Vector2.zero, new Vector2(CalmWidth, 8f));
            calmFill.type = Image.Type.Filled;
            calmFill.fillMethod = Image.FillMethod.Horizontal;
            calmFill.fillAmount = 0f;
            return true;
        }

        static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        static TextMeshProUGUI Label(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color,
                                     TextAlignmentOptions align, Vector2 anchor, Vector2 position, Vector2 box)
        {
            RectTransform rt = Rect(name, parent, anchor, position, box);
            TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            return t;
        }

        static Image Picture(string name, Transform parent, Sprite sprite, Color color, Vector2 anchor, Vector2 position, Vector2 size)
        {
            RectTransform rt = Rect(name, parent, anchor, position, size);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }
    }
}
