// CaptainWheel: the Captain Level as a ship's wheel. Its rim fills with gold around the level,
// and it turns once for every level. Beside it: the XP, and the upgrade the next levels open.
//
// Used in the harbour's footer (HarbourView) and on the Game Over screen (GameOverView), where
// it turns from what the captain had to what the voyage added. Built in code with UiKit.
//
// Position is the strip's left end, middle height; it is 66 high and about 450 wide.

using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlitTides
{
    public class CaptainWheel : MonoBehaviour
    {
        static readonly Color Wood = new Color(0.66f, 0.48f, 0.27f), DarkWood = new Color(0.29f, 0.23f, 0.165f), Hub = new Color(0.05f, 0.07f, 0.15f);
        static readonly Vector2 C = new Vector2(0.5f, 0.5f);
        const float WheelX = 32f, TextX = 78f, NextX = 294f, RimRadius = 20.7f;
        const float TurnTime = 1.5f;

        RectTransform wheel, spokes, bead;
        Image rim, glow, nextIcon;
        GameObject next;
        TextMeshProUGUI number, title, amount, nextName;

        float from, to, startsAt;
        int shownXp = -1, shownLevel = -1, runXp;
        float flash;

        public static CaptainWheel Build(Transform parent, Vector2 anchor, Vector2 position, float scale)
        {
            RectTransform root = UiKit.Rect("Captain Wheel", parent, anchor, position, Vector2.zero);
            root.localScale = new Vector3(scale, scale, 1f);
            CaptainWheel w = root.gameObject.AddComponent<CaptainWheel>();
            w.Create(root);
            return w;
        }

        void Create(RectTransform root)
        {
            wheel = UiKit.Rect("Wheel", root, C, new Vector2(WheelX, 0f), new Vector2(60f, 60f));
            glow = UiKit.Image("Glow", wheel, UiKit.Glow, UiKit.Alpha(UiKit.Gold, 0.08f), C, Vector2.zero, new Vector2(92f, 92f));
            spokes = UiKit.Image("Spokes", wheel, UiKit.WheelSpokes, Wood, C, Vector2.zero, new Vector2(66f, 66f)).rectTransform;
            UiKit.Image("Rim Back", wheel, UiKit.Ring, DarkWood, C, Vector2.zero, new Vector2(48f, 48f));
            rim = UiKit.Image("Rim", wheel, UiKit.Ring, UiKit.Gold, C, Vector2.zero, new Vector2(46f, 46f));
            rim.type = Image.Type.Filled;
            rim.fillMethod = Image.FillMethod.Radial360;
            rim.fillOrigin = (int)Image.Origin360.Top;
            rim.fillClockwise = true;
            bead = UiKit.Image("Bead", wheel, UiKit.Circle, Color.white, C, Vector2.zero, new Vector2(8f, 8f)).rectTransform;
            UiKit.Image("Hub", wheel, UiKit.Circle, Hub, C, Vector2.zero, new Vector2(28f, 28f));
            UiKit.Image("Hub Edge", wheel, UiKit.RingThin, UiKit.Alpha(UiKit.Gold, 0.7f), C, Vector2.zero, new Vector2(28f, 28f));
            number = UiKit.Text("Level", wheel, "", true, 18f, UiKit.Gold, TextAlignmentOptions.Center, C, new Vector2(0f, 1f), new Vector2(34f, 26f));

            title = Line("Title", root, true, 17f, UiKit.Gold, TextX, 11f, 220f, 3f);
            amount = Line("XP", root, false, 15f, UiKit.Ink, TextX, -12f, 210f, 0f);

            RectTransform n = UiKit.Rect("Next", root, C, Vector2.zero, Vector2.zero);
            next = n.gameObject;
            UiKit.Image("Disc", n, UiKit.Circle, Hub, C, new Vector2(NextX, 0f), new Vector2(40f, 40f));
            nextIcon = UiKit.Image("Icon", n, null, new Color(1f, 1f, 1f, 0.6f), C, new Vector2(NextX, 0f), new Vector2(38f, 38f));
            UiKit.Image("Edge", n, UiKit.RingThin, UiKit.Alpha(UiKit.Gold, 0.45f), C, new Vector2(NextX, 0f), new Vector2(40f, 40f));
            Line("Next Label", n, true, 11f, UiKit.Muted, NextX + 28f, 11f, 130f, 2f).text = "NEXT";
            nextName = Line("Next Name", n, false, 15f, UiKit.Ink, NextX + 28f, -9f, 130f, 0f);
            nextName.enableAutoSizing = true;
            nextName.fontSizeMin = 11f;
            nextName.fontSizeMax = 15f;
        }

        static TextMeshProUGUI Line(string name, Transform parent, bool titleFont, float size, Color color, float left, float y, float width, float spacing)
        {
            TextMeshProUGUI t = UiKit.Text(name, parent, "", titleFont, size, color, TextAlignmentOptions.Left, C, new Vector2(left + width * 0.5f, y), new Vector2(width, size + 9f), spacing);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        /// <summary>Shows this much Captain XP at once.</summary>
        public void Set(int xp)
        {
            from = to = xp;
            startsAt = 0f;
            Draw(xp);
        }

        /// <summary>Turns to this much Captain XP from where the wheel stands (nothing happens if it is there, or on its way).</summary>
        public void TurnTo(int xp, float delay = 0f)
        {
            if (Mathf.RoundToInt(to) == xp) return;
            from = Mathf.Max(0, shownXp);
            to = xp;
            startsAt = Time.unscaledTime + delay;
            if (to < from) Set(xp);
        }

        /// <summary>The end of a voyage: turns through what it earned, and says how much that was.</summary>
        public void TurnThroughRun(int earned, int total)
        {
            runXp = earned;
            shownXp = -1;   // (written again, now with the run's XP)
            Set(total - earned);
            TurnTo(total, 0.7f);
        }

        void Update()
        {
            float t = Time.unscaledTime;
            float xp = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, (t - startsAt) / TurnTime));
            Draw(xp);
            // The wheel is never quite still.
            spokes.localRotation = Quaternion.Euler(0f, 0f, -360f * Turns(xp) + 5f * Mathf.Sin(t * 0.5f));
            flash = Mathf.MoveTowards(flash, 0f, Time.unscaledDeltaTime / 0.9f);
            float s = 1f + 0.18f * flash * flash;
            wheel.localScale = new Vector3(s, s, 1f);
            glow.color = UiKit.Alpha(UiKit.Gold, 0.08f + 0.02f * Mathf.Sin(t * 1.7f) + 0.5f * flash);
        }

        static float Turns(float xp)
        {
            int level = CaptainLevel.LevelAt(Mathf.FloorToInt(xp));
            return level - 1 + (xp - CaptainLevel.XpAt(level)) / CaptainLevel.CostAfter(level);
        }

        void Draw(float xp)
        {
            float full = Mathf.Repeat(Turns(xp), 1f), angle = full * Mathf.PI * 2f;
            rim.fillAmount = full;
            bead.anchoredPosition = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * RimRadius;

            int whole = Mathf.FloorToInt(xp + 0.001f);
            if (whole == shownXp) return;
            shownXp = whole;
            int level = CaptainLevel.LevelAt(whole);
            amount.text = (whole - CaptainLevel.XpAt(level)).ToString("N0") + " / " + CaptainLevel.CostAfter(level).ToString("N0") + " XP"
                        + (runXp > 0 ? "   <color=#8CFFC7>+" + runXp.ToString("N0") + "</color>" : "");
            if (level == shownLevel) return;

            if (shownLevel > 0 && level > shownLevel && to > from)
            {
                flash = 1f;
                if (AudioManager.Instance != null) AudioManager.Instance.PlayLevelUp(level);
            }
            shownLevel = level;
            number.text = level.ToString();
            title.text = "CAPTAIN LEVEL " + level;
            Harbour.Upgrade u = Harbour.NextToOpen(level);
            next.SetActive(u != null);
            if (u == null) return;
            nextName.text = u.name;
            nextIcon.sprite = HarbourView.Icon(u.id);
            nextIcon.enabled = nextIcon.sprite != null;
        }
    }
}
