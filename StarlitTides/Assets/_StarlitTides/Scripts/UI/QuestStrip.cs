// QuestStrip: a row of small plates with everything a boat skin's next form asks for (SkinForms.Quests):
// the zones to clear in it, then its quests, each with how far along it is. The Shipyard shows it
// under the boat, the pause screen under its buttons.

using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlitTides
{
    public class QuestStrip
    {
        class Plate
        {
            public RectTransform rt, bar;
            public Image back, edge, track, fill;
            public TextMeshProUGUI title, line, count;
        }

        const int Most = 5;                 // the zones and four quests
        const float Gap = 10f, Height = 108f, Widest = 330f, Pad = 14f;
        static readonly Vector2 C = new Vector2(0.5f, 0.5f), TopLeft = new Vector2(0f, 1f), BottomLeft = new Vector2(0f, 0f), BottomRight = new Vector2(1f, 0f);

        public bool Visible { get { return root.activeSelf; } }

        readonly GameObject root;
        readonly TextMeshProUGUI heading;
        readonly Plate[] plates = new Plate[Most];
        readonly float width;

        public QuestStrip(Transform parent, Vector2 anchor, Vector2 position, float width)
        {
            this.width = width;
            RectTransform rt = UiKit.Rect("Quests", parent, anchor, position, new Vector2(width, Height));
            rt.pivot = C;
            rt.anchoredPosition = position;
            root = rt.gameObject;
            heading = UiKit.Text("Heading", rt, "", true, 16, UiKit.Gold, TextAlignmentOptions.Left, C, new Vector2(4, Height * 0.5f + 18), new Vector2(width, 26), 4f);
            UiKit.Shadow(heading);
            for (int i = 0; i < Most; i++) plates[i] = Build(rt, i);
            root.SetActive(false);
        }

        static Plate Build(Transform parent, int i)
        {
            var p = new Plate();
            Vector2 size = new Vector2(Widest, Height);
            p.rt = UiKit.Rect("Quest " + i, parent, C, Vector2.zero, size);
            p.back = Fill(UiKit.Image("Back", p.rt, UiKit.Rounded, new Color(0.02f, 0.03f, 0.07f, 0.86f), C, Vector2.zero, size, true, 1.8f));
            p.edge = Fill(UiKit.Image("Edge", p.rt, UiKit.OutlineThin, Color.clear, C, Vector2.zero, size, true, 1.1f));
            p.title = UiKit.Text("Title", p.rt, "", true, 17, UiKit.Ink, TextAlignmentOptions.Left, TopLeft, Vector2.zero, size);
            p.title.textWrappingMode = TextWrappingModes.NoWrap;
            p.title.enableAutoSizing = true;
            p.title.fontSizeMin = 13f;
            p.title.fontSizeMax = 17f;
            p.line = UiKit.Text("Line", p.rt, "", false, 16, UiKit.Alpha(UiKit.Ink, 0.8f), TextAlignmentOptions.TopLeft, TopLeft, Vector2.zero, size);
            p.line.enableAutoSizing = true;
            p.line.fontSizeMin = 13f;
            p.line.fontSizeMax = 16f;
            p.track = UiKit.Image("Track", p.rt, UiKit.Pill, new Color(1f, 1f, 1f, 0.12f), BottomLeft, Vector2.zero, new Vector2(10, 6), true, 4f);
            p.fill = UiKit.Image("Fill", p.track.rectTransform, UiKit.Pill, UiKit.Gold, BottomLeft, Vector2.zero, new Vector2(10, 6), true, 4f);
            p.bar = p.fill.rectTransform;
            p.count = UiKit.Text("Count", p.rt, "", true, 14, UiKit.Ink, TextAlignmentOptions.Right, BottomRight, Vector2.zero, new Vector2(90, 20), 1f);
            return p;
        }

        // Stretched over its plate, whatever the plate's width.
        static Image Fill(Image img)
        {
            RectTransform rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return img;
        }

        /// <summary>Shows the way to a form (2 or 3) of the skin; nothing if it has no such form.</summary>
        public void Show(BoatSkin skin, int form, bool named)
        {
            bool any = SkinForms.Of(skin) != null && form >= 2 && form <= SkinForms.Highest;
            root.SetActive(any);
            if (!any) return;
            heading.text = (named ? skin.name.ToUpper() + "   ·   " : "") + "THE WAY TO FORM " + (form == 2 ? "II" : "III");
            SkinForms.Quest[] quests = SkinForms.Quests(skin, form);
            int n = Mathf.Min(Most, quests.Length + 1), zones = SkinForms.ZonesFor(skin, form);
            float w = Mathf.Min(Widest, (width - Gap * (n - 1)) / n), left = -0.5f * (n * w + (n - 1) * Gap);
            heading.rectTransform.anchoredPosition = new Vector2(left + 4f + width * 0.5f, Height * 0.5f + 18f);
            for (int i = 0; i < Most; i++)
            {
                Plate p = plates[i];
                p.rt.gameObject.SetActive(i < n);
                if (i >= n) continue;
                p.rt.sizeDelta = new Vector2(w, Height);
                p.rt.anchoredPosition = new Vector2(left + (w + Gap) * i + w * 0.5f, 0f);
                if (i == 0) Set(p, w, "Sail It", "Clear " + zones + " zones in it", Mathf.Min(zones, SkinForms.Zones(skin)), zones);
                else Set(p, w, quests[i - 1].title, quests[i - 1].line, SkinForms.Progress(skin, quests[i - 1]), quests[i - 1].target);
            }
        }

        static void Set(Plate p, float w, string title, string line, int have, int need)
        {
            bool done = have >= need;
            float inner = w - Pad * 2f, bar = inner - 84f;
            p.title.text = title;
            p.title.color = done ? UiKit.Gold : UiKit.Ink;
            Place(p.title.rectTransform, new Vector2(Pad, -10f), new Vector2(inner, 24f), TopLeft);
            p.line.text = line;
            p.line.color = UiKit.Alpha(UiKit.Ink, done ? 0.5f : 0.8f);
            Place(p.line.rectTransform, new Vector2(Pad, -36f), new Vector2(inner, 42f), TopLeft);
            Place(p.track.rectTransform, new Vector2(Pad, 14f), new Vector2(bar, 6f), BottomLeft);
            Place(p.bar, Vector2.zero, new Vector2(Mathf.Max(6f, bar * have / Mathf.Max(1, need)), 6f), BottomLeft);
            p.fill.enabled = have > 0;
            p.count.text = done ? "DONE" : have + " / " + need;
            p.count.color = done ? UiKit.Gold : UiKit.Ink;
            Place(p.count.rectTransform, new Vector2(-Pad, 7f), new Vector2(80f, 20f), BottomRight);
            p.edge.color = done ? UiKit.Alpha(UiKit.Gold, 0.55f) : UiKit.Alpha(UiKit.Ink, 0.14f);
        }

        static void Place(RectTransform rt, Vector2 position, Vector2 size, Vector2 corner)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = corner;
            rt.sizeDelta = size;
            rt.anchoredPosition = position;
        }
    }
}
