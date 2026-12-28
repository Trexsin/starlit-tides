// VoyageHud: the zone you're in, how far you've sailed this run, and whether the dark is rising.
//
//              GLOW REEF  •  1.2 km
//                objective line (activities, the rising dark, the pull of the deep)
//
// Only the distance covered is shown, never how much of the zone is left.
// (The progress bar with its par ghost is still built, hidden: showProgressBar.)
// Past par the dark starts rising and the objective line says so. In a zone the harbour
// isn't ready for (Harbour.RunShortfall) it says how many pearls are missing.
// Events can put a line under the bar with SetObjective(); activities have
// their own line below it (SetActivity), since one can outlast several events.
// During a boss fight a Calm meter appears under the objective line (SetBoss,
// SetCalm, ClearBoss) and the activity line moves down below it.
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
        static readonly Color Muted = new Color(0.56f, 0.64f, 0.78f);
        static readonly Color Gold = new Color(1f, 0.82f, 0.5f);
        static readonly Color Fill = new Color(0.62f, 0.86f, 1f);
        static readonly Color Dark = new Color(0.62f, 0.38f, 1f);

        RectTransform root, boat, ghost, end;
        Image track, fill, boatGlow, ghostGlow, endGlow;
        TextMeshProUGUI zoneText, distanceText, objectiveText, activityText, bossText, calmText;
        RectTransform bossRoot;
        Image calmFill, calmTrack;
        CanvasGroup bossGroup;
        bool bossOn;
        string bossTitle = "";
        Color bossTint = Color.white;
        float calm, calmShown;
        const float CalmWidth = 300f;
        CanvasGroup group;
        TMP_FontAsset titleFont, bodyFont;
        Sprite rounded, glow;

        // Last values written to the texts, so a string is only built when something changes.
        string zoneShown;
        int distanceShown = -1, darkSecondsShown = -1, calmPercentShown = -1, missingShown = -1;
        bool deepOn;   // the objective line is showing the pull of the deep

        string objective = "";
        Color objectiveColor = Color.white;
        float objectiveUntil = -1f;

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Shows a line under the progress bar (a timer, a count). Empty clears it.
        /// With seconds > 0 it clears itself after that long.</summary>
        public void SetObjective(string text, Color color, float seconds = 0f)
        {
            objective = text ?? "";
            objectiveColor = color;
            objectiveUntil = seconds > 0f ? Time.unscaledTime + seconds : -1f;
        }

        public void SetObjective(string text) { SetObjective(text, Color.white); }

        /// <summary>The activity line (under the objective): "GATES 3/7". Empty hides it.</summary>
        public void SetActivity(string text, Color color)
        {
            if (activityText == null) return;
            activityText.text = text ?? "";
            activityText.color = color;
        }

        /// <summary>Shows the Calm meter for a boss fight.</summary>
        public void SetBoss(string title, Color tint)
        {
            bossOn = true; bossTitle = title ?? ""; bossTint = tint;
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

            if (objectiveUntil > 0f && Time.unscaledTime > objectiveUntil) { objective = ""; objectiveUntil = -1f; }
            if (voyage.OverPar > 0f && string.IsNullOrEmpty(objective))
            {
                int darkSeconds = Mathf.Max(0, Mathf.FloorToInt(voyage.OverPar));
                if (darkSeconds != darkSecondsShown)
                {
                    darkSecondsShown = darkSeconds;
                    objectiveText.text = "THE DARK IS RISING  +" + VoyageDirector.FormatTime(voyage.OverPar);
                }
                Color oc = Dark; oc.a = 0.75f + 0.25f * pulse;
                objectiveText.color = oc;
            }
            else if (string.IsNullOrEmpty(objective) && !bossOn && Harbour.DeepPull > 0f)
            {
                darkSecondsShown = -1;
                int missing = Harbour.RunShortfall;
                if (missing != missingShown || !deepOn)
                {
                    missingShown = missing;
                    objectiveText.text = "THE DEEP PULLS AT YOUR LANTERN" + (missing > 0 ? "   HARBOUR NEEDS " + missing + (missing == 1 ? " PEARL" : " PEARLS") : "");   // (a Daily Voyage: no pearls would help)
                }
                deepOn = true;
                Color dc = Dark; dc.a = 0.65f + 0.2f * pulse;
                objectiveText.color = dc;
                return;
            }
            else
            {
                darkSecondsShown = -1;
                objectiveText.text = objective;
                objectiveText.color = objectiveColor;
            }
            deepOn = false;
        }

        void UpdateBoss(float pulse)
        {
            bossGroup.alpha = Mathf.MoveTowards(bossGroup.alpha, bossOn ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            activityText.rectTransform.anchoredPosition = new Vector2(0f, bossOn ? -76f : -42f);
            if (bossGroup.alpha <= 0f) return;
            calmShown = Mathf.MoveTowards(calmShown, calm, Time.unscaledDeltaTime * 0.8f);
            calmFill.fillAmount = calmShown;
            Color c = bossTint; c.a = 1f;
            calmFill.color = Color.Lerp(c, Color.white, calmShown >= 1f ? pulse * 0.5f : 0f);
            bossText.text = bossTitle;
            bossText.color = Color.Lerp(c, Color.white, 0.35f);
            int calmPercent = Mathf.RoundToInt(calmShown * 100f);
            if (calmPercent != calmPercentShown)
            {
                calmPercentShown = calmPercent;
                calmText.text = "CALM " + calmPercent + "%";
            }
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
            UiKit.Image("Plate Edge", root, UiKit.OutlineThin, new Color(1f, 1f, 1f, 0.1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(plateW, 40f), true, 0.5f);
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

            objectiveText = Label("Objective", root, "", titleFont, 18, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, -14f), new Vector2(900, 28));
            UiKit.Shadow(objectiveText);
            objectiveText.rectTransform.pivot = new Vector2(0.5f, 1f);
            objectiveText.characterSpacing = 3f;
            activityText = Label("Activity", root, "", titleFont, 18, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, -42f), new Vector2(900, 28));
            UiKit.Shadow(activityText);
            activityText.rectTransform.pivot = new Vector2(0.5f, 1f);
            activityText.characterSpacing = 3f;

            // The boss's Calm meter: NAME [=====-----] CALM 40%
            bossRoot = Rect("Boss", root, new Vector2(0.5f, 0f), new Vector2(0f, -56f), new Vector2(CalmWidth, 20f));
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
            bossText = Label("Name", bossRoot, "", titleFont, 17, Gold, TextAlignmentOptions.Right, bl, new Vector2(-14f, 0f), new Vector2(320, 24));
            bossText.rectTransform.pivot = new Vector2(1f, 0.5f);
            bossText.characterSpacing = 4f;
            calmText = Label("Calm", bossRoot, "", bodyFont, 16, Muted, TextAlignmentOptions.Left, new Vector2(1f, 0.5f), new Vector2(14f, 0f), new Vector2(160, 24));
            calmText.rectTransform.pivot = new Vector2(0f, 0.5f);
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
