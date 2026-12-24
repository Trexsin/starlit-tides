// TideTube: the level bar's glass tube, filling with glowing water ("Bottled Tide").
//
// Drawn as one mesh with vertex colours (no texture or shader of its own), so it stays sharp at
// any size and is a single draw: the dark glass, the water with its rippling front, a lighter
// swell along the bottom, rising bubbles, a highlight, and the rim. XpHud sets Fill, Heat and
// Clock every frame, and puts its star at Front(0), exactly on the water's front.
//
// Units are the rect's own; x runs from the left end, y up from the middle.

using UnityEngine;
using UnityEngine.UI;

namespace StarlitTides
{
    [RequireComponent(typeof(CanvasRenderer))]
    public class TideTube : MaskableGraphic
    {
        static readonly Color Deep = new Color(0.07f, 0.4f, 0.66f), Mid = new Color(0.145f, 0.78f, 0.85f), Bright = new Color(0.55f, 1f, 0.78f);
        static readonly Color Glass = new Color(0.02f, 0.04f, 0.11f, 0.78f), Rim = new Color(0.86f, 0.96f, 1f, 0.6f);
        const int Rows = 12, Columns = 16, Swell = 40, Bubbles = 14, Cap = 12;
        const float Soft = 0.8f;   // width of the smoothed edges
        const float Sip = 8f;      // the water an empty tube still holds, so the star always floats inside it

        float width, radius, fill, heat, clock;
        Vector2 origin;   // the tube's left end, middle height

        /// <summary>Where the water ends at height y: it ripples, less when the tube is nearly empty.</summary>
        public float Front(float y)
        {
            return fill + Mathf.Sin(y * 0.35f - clock * 3f) * Mathf.Min(2.2f, fill * 0.4f);
        }

        /// <summary>fill01 = how full; heat01 brightens the water (nearly full, or a level-up).</summary>
        public void Set(float fill01, float heat01, float time)
        {
            Rect r = rectTransform.rect;
            origin = new Vector2(r.xMin, r.center.y);
            width = r.width;
            radius = r.height * 0.5f;
            fill = Mathf.Lerp(Sip, width, Mathf.Clamp01(fill01));
            heat = Mathf.Clamp01(heat01);
            clock = time;
            SetVerticesDirty();
        }

        // How far the round end reaches in at height y, and the tube's half height at x.
        float Inset(float y) { return radius - Mathf.Sqrt(Mathf.Max(0f, radius * radius - y * y)); }
        float HalfHeight(float x)
        {
            float d = Mathf.Max(radius - x, x - (width - radius));
            return d <= 0f ? radius : Mathf.Sqrt(Mathf.Max(0f, radius * radius - d * d));
        }

        static Color White(float a) { return new Color(1f, 1f, 1f, a); }
        static Color Fade(Color c, float a) { c.a *= a; return c; }

        Color Water(float x)
        {
            float t = fill > 0f ? Mathf.Clamp01(x / fill) : 1f;
            Color c = t < 0.5f ? Color.Lerp(Deep, Mid, t * 2f) : Color.Lerp(Mid, Bright, t * 2f - 1f);
            return Color.Lerp(c, Color.white, heat * 0.6f);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (width <= 0f) return;
            Ends(vh, -Soft, Glass, 0f, Glass, true);
            if (fill > 0.5f)
            {
                DrawWater(vh);
                DrawSwell(vh);
                DrawBubbles(vh);
            }
            // The highlight along the top of the glass, fading at both ends.
            float y = radius * 0.6f, end = radius * 0.8f;
            Strip(vh, end, end + 14f, y, 1.2f, White(0f), White(0.32f));
            Strip(vh, end + 14f, width - end - 14f, y, 1.2f, White(0.32f), White(0.32f));
            Strip(vh, width - end - 14f, width - end, y, 1.2f, White(0.32f), White(0f));
            // The rim: a line with soft sides.
            Color rim = Color.Lerp(Rim, Color.white, heat * 0.5f);
            Ends(vh, -1.1f - Soft, Fade(rim, 0f), -1.1f, rim, false);
            Ends(vh, -1.1f, rim, 0f, rim, false);
            Ends(vh, 0f, rim, Soft, Fade(rim, 0f), false);
        }

        void DrawWater(VertexHelper vh)
        {
            int first = vh.currentVertCount;
            for (int j = 0; j <= Rows; j++)
            {
                // Rows by angle, so the round ends stay round.
                float y = -Mathf.Cos(Mathf.PI * j / Rows) * radius, from = Inset(y);
                float to = Mathf.Max(from, Mathf.Min(Front(y), width - from));
                for (int i = 0; i <= Columns; i++)
                {
                    float x = Mathf.Lerp(from, to, i / (float)Columns);
                    Add(vh, x, y, Water(x));
                }
                float soft = Mathf.Min(to + Soft, width - from);
                Add(vh, Mathf.Max(to, soft), y, Fade(Water(to), 0f));
            }
            Grid(vh, first, Columns + 1, Rows);
        }

        // A lighter body of water along the bottom, its top rolling slowly.
        void DrawSwell(VertexHelper vh)
        {
            float to = Mathf.Min(fill, width) - 2.5f;
            if (to <= 1f) return;
            int first = vh.currentVertCount;
            for (int j = 0; j < 3; j++)
                for (int i = 0; i <= Swell; i++)
                {
                    float x = to * i / Swell, h = HalfHeight(x);
                    float top = Mathf.Clamp(-1.5f + Mathf.Sin(x * 0.06f + clock * 2f) * 2.6f, -h, h);
                    Add(vh, x, j == 0 ? -h : j == 1 ? top : Mathf.Min(top + Soft, h), White(j == 2 ? 0f : 0.18f));
                }
            Grid(vh, first, Swell, 2);
        }

        void DrawBubbles(VertexHelper vh)
        {
            for (int i = 0; i < Bubbles; i++)
            {
                float x = Mathf.Repeat(i * 0.618f + 0.07f, 1f) * fill, r = 1f + i % 3 * 0.6f;
                float room = HalfHeight(x) - r - 1.5f;
                if (room <= 1f || x > width - radius) continue;
                float rise = Mathf.Repeat(i * 0.37f + clock * (0.22f + i % 4 * 0.05f), 1f);
                Color c = White(0.75f * Mathf.Sin(rise * Mathf.PI));
                float cy = Mathf.Lerp(-room, room, rise), cx = x + Mathf.Sin(clock * 1.7f + i) * 0.8f;
                int first = vh.currentVertCount;
                Add(vh, cx, cy, c);
                for (int k = 0; k < 16; k++)
                {
                    float a = (k % 8) * Mathf.PI / 4f, q = k < 8 ? r * 0.6f : r + 0.4f;
                    Add(vh, cx + Mathf.Cos(a) * q, cy + Mathf.Sin(a) * q, k < 8 ? c : Fade(c, 0f));
                }
                for (int k = 0; k < 8; k++)
                {
                    int a = first + 1 + k, b = first + 1 + (k + 1) % 8;
                    vh.AddTriangle(first, a, b);
                    vh.AddTriangle(a, a + 8, b + 8);
                    vh.AddTriangle(a, b + 8, b);
                }
            }
        }

        // ------------------------------------------------------------------ mesh pieces

        void Add(VertexHelper vh, float x, float y, Color c)
        {
            vh.AddVert(new Vector3(origin.x + x, origin.y + y, 0f), c, Vector4.zero);
        }

        static void Grid(VertexHelper vh, int first, int columns, int rows)
        {
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < columns; i++)
                {
                    int a = first + j * (columns + 1) + i, b = a + columns + 1;
                    vh.AddTriangle(a, b, b + 1);
                    vh.AddTriangle(a, b + 1, a + 1);
                }
        }

        void Strip(VertexHelper vh, float x0, float x1, float y, float half, Color c0, Color c1)
        {
            int first = vh.currentVertCount;
            for (int j = 0; j < 4; j++)
            {
                float dy = j == 0 ? -half - Soft : j == 1 ? -half : j == 2 ? half : half + Soft, a = j == 0 || j == 3 ? 0f : 1f;
                Add(vh, x0, y + dy, Fade(c0, a));
                Add(vh, x1, y + dy, Fade(c1, a));
            }
            Grid(vh, first, 1, 3);
        }

        // A band that follows the tube's outline between two distances from it; "solid" also fills the inside.
        void Ends(VertexHelper vh, float inner, Color innerColor, float outer, Color outerColor, bool solid)
        {
            int first = vh.currentVertCount;
            const int count = (Cap + 1) * 2;
            for (int i = 0; i < count; i++)
            {
                bool right = i <= Cap;
                float a = Mathf.PI * (0.5f - (right ? i : i - 1) / (float)Cap);
                float cx = right ? width - radius : radius, cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                Add(vh, cx + cos * (radius + inner), sin * (radius + inner), innerColor);
                Add(vh, cx + cos * (radius + outer), sin * (radius + outer), outerColor);
            }
            for (int i = 0; i < count; i++)
            {
                int a = first + i * 2, b = first + (i + 1) % count * 2;
                vh.AddTriangle(a, a + 1, b + 1);
                vh.AddTriangle(a, b + 1, b);
                if (solid && i > 0 && i < count - 1) vh.AddTriangle(first, a, b);
            }
        }
    }
}
