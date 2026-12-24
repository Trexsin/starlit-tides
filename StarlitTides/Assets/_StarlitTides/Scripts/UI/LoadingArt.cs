// LoadingArt: the five loading screens. One is picked at each launch; all five are seen before one comes back.
//
//   Moonrise       the boat sails toward a rising moon; its glowing wake is the progress bar
//   Lantern Tide   a lantern fills with light, a shadow boat floating on it
//   Star Chart     the paper boat is drawn as a constellation, the bow lantern last
//   The Deep Below a whale's lights wake from tail to head, then its eye opens
//   Paper Theatre  seven hanging stars, one for each zone, light up in turn
//
// They were designed in concepts/loading-screens (open index.html to see them move).
// tools/loading_screens/bake.py paints the layers into Resources/LoadingArt; here they are put
// together and moved. LoadingInk explains the units. Only the picked screen's pictures are loaded,
// and they are let go when the cover has faded.

using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Sprite = StarlitTides.LoadingInk.Sprite;

namespace StarlitTides
{
    public abstract class LoadingArt
    {
        const string SeenKey = "ST_LoadingSeen";   // the screens seen in this round, the latest last
        const int Count = 5;
        const float Tau = Mathf.PI * 2f;

        // ------------------------------------------------------------------ choosing

        /// <summary>A random screen, never the last one again, and none twice before all five were seen.</summary>
        public static LoadingArt Random(Transform parent)
        {
            string seen = PlayerPrefs.GetString(SeenKey, "");
            List<int> left = Left(seen);
            if (left.Count == 0)
            {
                seen = seen.Substring(seen.Length - 1);
                left = Left(seen);
                seen = "";
            }
            int pick = left[UnityEngine.Random.Range(0, left.Count)];
            PlayerPrefs.SetString(SeenKey, seen + pick);
            return Make(pick, parent);
        }

        static List<int> Left(string seen)
        {
            List<int> left = new List<int>();
            for (int i = 0; i < Count; i++) if (seen.IndexOf((char)('0' + i)) < 0) left.Add(i);
            return left;
        }

        public static LoadingArt Make(int which, Transform parent)
        {
            LoadingArt art;
            switch (which)
            {
                case 0: art = new Moonrise(); break;
                case 1: art = new LanternTide(); break;
                case 2: art = new StarChart(); break;
                case 3: art = new DeepBelow(); break;
                default: art = new PaperTheatre(); break;
            }
            art.root = UiKit.Rect(art.GetType().Name, parent, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 1000f));
            art.Build();
            art.note = UiKit.Text("Note", art.root, "", false, 27f, new Color(0.72f, 0.80f, 0.94f), TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 44f), 3f);
            return art;
        }

        // ------------------------------------------------------------------ shared by all

        protected RectTransform root;
        protected TextMeshProUGUI note;
        protected float T, P, half;   // seconds, progress 0-1, half the screen's width
        readonly List<Texture> pictures = new List<Texture>();
        Dictionary<string, Sprite> atlas;
        Texture atlasPicture;
        protected Sprite glow, spark, dot, line, haze, title;

        protected abstract void Build();
        protected abstract void Paint();

        /// <summary>Draws the screen at a moment (seconds) and a progress (0-1), for the canvas's present shape.</summary>
        public void Draw(float time, float progress)
        {
            Rect screen = ((RectTransform)root.parent).rect;
            if (screen.height < 1f) return;
            float aspect = screen.width / screen.height, fit = Mathf.Min(1f, aspect / 1.25f);   // held upright: smaller, whole
            root.localScale = Vector3.one * (screen.height / 1000f * fit);
            half = aspect * 500f / fit;
            T = time;
            P = Mathf.Clamp01(progress);
            Paint();
        }

        public void Say(string text) { note.text = text; }

        /// <summary>Only the picture, without the game's name and the note (for the iOS launch screen).</summary>
        public void HideWords() { title = default; note.text = ""; }

        public void Release()
        {
            foreach (Texture t in pictures) if (t != null) Resources.UnloadAsset(t);
            pictures.Clear();
        }

        Texture Load(string name)
        {
            Texture t = Resources.Load<Texture2D>("LoadingArt/" + name);
            if (t != null && !pictures.Contains(t)) pictures.Add(t);
            return t;
        }

        LoadingInk Ink(string name, Texture picture)
        {
            LoadingInk ink = UiKit.Rect(name, root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 1000f)).gameObject.AddComponent<LoadingInk>();
            ink.Use(picture);
            return ink;
        }

        /// <summary>A layer that shows one full-screen picture.</summary>
        protected LoadingInk Whole(string name) { return Ink(name, Load(name)); }
        /// <summary>A layer that draws from the screen's atlas.</summary>
        protected LoadingInk Layer(string name) { return Ink(name, atlasPicture); }

        protected static Sprite Box(float x0, float y0, float x1, float y1) { return new Sprite { uv = new Rect(0f, 0f, 1f, 1f), box = Rect.MinMaxRect(x0, y0, x1, y1) }; }
        protected static readonly Sprite Back = Box(-1200f, -500f, 1200f, 500f);

        protected void Atlas(string name)
        {
            atlas = new Dictionary<string, Sprite>();
            atlasPicture = Load(name);
            string[] rows = Resources.Load<TextAsset>("LoadingArt/" + name).text.Split('\n');
            string[] size = rows[0].Split(' ');
            float w = Number(size[0]), h = Number(size[1]);
            for (int i = 1; i < rows.Length; i++)
            {
                string[] s = rows[i].Split(' ');
                if (s.Length < 9) continue;
                float x = Number(s[1]), y = Number(s[2]), sw = Number(s[3]), sh = Number(s[4]);
                atlas[s[0]] = new Sprite
                {
                    uv = Rect.MinMaxRect((x + 0.5f) / w, 1f - (y + sh - 0.5f) / h, (x + sw - 0.5f) / w, 1f - (y + 0.5f) / h),
                    box = Rect.MinMaxRect(Number(s[5]), Number(s[6]), Number(s[7]), Number(s[8]))
                };
            }
            glow = Get("glow"); spark = Get("spark"); dot = Get("dot"); line = Get("line"); haze = Get("haze"); title = Get("title");
        }

        static float Number(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }
        protected Sprite Get(string name) { return atlas[name]; }

        // small helpers
        protected static float Sin(float x) { return Mathf.Sin(x); }
        protected static float Step(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }
        /// <summary>The same "random" 0-1 number for the same n.</summary>
        protected static float Rnd(float n) { float x = Mathf.Sin(n * 127.1f + 311.7f) * 43758.547f; return x - Mathf.Floor(x); }
        protected static Color C(int r, int g, int b, float a = 1f) { return new Color(r / 255f, g / 255f, b / 255f, a); }
        protected static readonly Color White = Color.white;

        protected void Glow(LoadingInk ink, float x, float y, float r, Color c, float a) { c.a = Mathf.Clamp01(a); ink.Draw(glow, x, y, r, c); }

        protected void Spark(LoadingInk ink, float x, float y, float r, Color c, float a)
        {
            Glow(ink, x, y, r * 1.5f, c, a);
            ink.Draw(spark, x, y, r, C(255, 250, 240, Mathf.Clamp01(a)));
        }

        /// <summary>The game's name, "size" high letters, its middle (or left edge) at x and its baseline at y.</summary>
        protected void Title(LoadingInk ink, float x, float y, float size, float noteDown, bool left = false)
        {
            const float HalfWidth = 495f;   // of the letters, in the painted title (size 128)
            float s = size / 128f;
            ink.Draw(title, left ? x + HalfWidth * s : x, y, s, White);
            note.rectTransform.anchoredPosition = new Vector2(left ? x + 554f : x, -(y + noteDown) + 9f);
            note.alignment = left ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
        }

        /// <summary>Small lights drifting in the water between two heights.</summary>
        protected void Plankton(LoadingInk ink, int count, float top, float bottom, float size)
        {
            for (int i = 0; i < count; i++)
            {
                float x = Mathf.Repeat(Rnd(i) + T * 0.004f * (Rnd(i + 31) - 0.5f), 1f) * 2f - 1f, y = Mathf.Lerp(top, bottom, Rnd(i + 200));
                float blink = 0.5f + 0.5f * Sin(T * (0.6f + Rnd(i + 60) * 1.6f) + i * 2.1f);
                Color c = i % 7 == 0 ? C(255, 210, 130) : i % 4 == 0 ? C(210, 140, 255) : C(110, 235, 255);
                Glow(ink, x * half, y + Sin(T * 0.4f + i) * 6f, size * Mathf.Lerp(0.6f, 1.5f, Rnd(i + 90)), c, blink);
            }
        }

        /// <summary>Stars that twinkle over the painted ones, but not in front of a moon (x, y, radius).</summary>
        protected void Stars(LoadingInk ink, int count, float top, float bottom, Vector3 moon = default)
        {
            for (int i = 0; i < count; i++)
            {
                float blink = Sin(T * (0.7f + Rnd(i + 3) * 1.4f) + i * 1.7f);
                if (blink <= 0f) continue;
                Vector2 at = new Vector2((Rnd(i + 11) * 2f - 1f) * half, Mathf.Lerp(top, bottom, Rnd(i + 77)));
                if (Vector2.Distance(at, moon) < moon.z) continue;
                Spark(ink, at.x, at.y, Mathf.Lerp(5f, 12f, Rnd(i + 5)), C(200, 220, 255), blink * blink * 0.8f);
            }
        }

        // ================================================================== Moonrise

        class Moonrise : LoadingArt
        {
            const float Horizon = 130f, BoatSize = 250f;
            LoadingInk sea, ink;
            Sprite boat;

            protected override void Build()
            {
                Atlas("moonrise");
                sea = Whole("moonrise_sea");
                ink = Layer("Boat");
                boat = Get("boat");
            }

            protected override void Paint()
            {
                float moon = Mathf.Min(500f, half - 400f), left = -half + 150f;
                float x = Mathf.Lerp(left + 110f, moon - 30f, P), y = Horizon + 118f + Sin(T * 1.1f) * 4f, turn = Sin(T * 0.8f) * 0.022f;

                // The water moves more the nearer it is.
                sea.Begin();
                float wide = Mathf.Max(1f, half / 1180f);
                sea.Bend(Back, (moon - 500f) * wide, 0f, wide, wide, 48, 40, (u, v) =>
                {
                    float d = Mathf.Max(0f, (v - 0.64f) / 0.36f);
                    return new Vector2(Sin(v * 70f - T * 1.5f + u * 9f) * 7f, Sin(u * 38f + v * 24f + T * 1.2f) * 4f * Step(1f, 0.92f, v)) * d;
                }, null, White);
                sea.End();

                ink.Begin();
                Stars(ink, 26, -480f, -40f, new Vector3(moon, -45f, 300f));
                for (int i = 0; i < 46; i++)   // moonlight on the ripples
                {
                    float d = Rnd(i + 300), yy = Horizon + 8f + d * d * 330f, spread = 90f + (yy - Horizon) * 0.42f;
                    float a = Sin(T * (1.2f + Rnd(i) * 1.8f) + i * 2.4f);
                    if (a > 0f) ink.Draw(glow, moon + (Rnd(i + 40) * 2f - 1f) * spread + Sin(T * 0.7f + i) * 8f, yy, 22f + 60f * d, 2f + 4f * d, 0f, C(255, 226, 200, a * 0.75f));
                }
                Plankton(ink, 34, Horizon + 50f, 490f, 11f);

                // The way still to go is a faint line, the way done glows.
                float end = x - 60f;
                Vector2 Wake(float px) { return new Vector2(px, y + 34f + Sin(px * 0.018f + T * 1.2f) * 3f); }
                ink.Curve(line, 40, t => Wake(Mathf.Lerp(x, moon + 210f, t)), 2.4f, t => C(255, 215, 160, 0.10f * (1f - t * 0.6f)));
                ink.Curve(haze, 60, t => Wake(Mathf.Lerp(left, end, t)), 74f, t => C(60, 205, 255, (0.05f + 0.22f * t) * Step(0f, 0.12f, t)));
                ink.Curve(haze, 60, t => Wake(Mathf.Lerp(left, end, t)), 20f, t => C(100, 230, 255, (0.12f + 0.55f * t) * Step(0f, 0.12f, t)));
                ink.Curve(line, 60, t => Wake(Mathf.Lerp(left, end, t)), 3.6f, t => C(205, 250, 255, (0.25f + 0.75f * t) * Step(0f, 0.12f, t)));
                for (int i = 0; i < 130; i++)
                {
                    float u = Rnd(i), px = left + u * (end - left), a = Sin(T * 2f + i);
                    Glow(ink, px, Wake(px).y + (Rnd(i + 90) - 0.35f) * Mathf.Lerp(8f, 62f, Rnd(i + 400)), Mathf.Lerp(5f, 15f, Rnd(i + 7)),
                         i % 5 == 0 ? C(255, 210, 130) : C(110, 235, 255), (0.3f + 0.7f * a * a) * Mathf.Lerp(0.35f, 1f, u));
                }

                // The boat's reflection, broken by the ripples.
                float water = y + 38f;
                ink.Bend(boat, x, 2f * water - y, 1f, -1f, 1, 44,
                    (u, v) => new Vector2(Sin(v * 40f + T * 2.2f) * (1f - v) * 11f, 0f),
                    (u, v) => new Color(0.72f, 0.72f, 0.95f, 0.42f * Mathf.Clamp01(v * 1.12f) * Step(0.94f, 0.86f, v)), White);
                for (int i = 0; i < 9; i++) Glow(ink, x + 152f + Sin(i * 2f + T * 2f) * 7f, y + 62f + i * 20f, 34f - i * 1.5f, C(255, 170, 80), 0.42f * (1f - i / 10f));

                ink.Draw(boat, x, y, 1f, 1f, turn, White);
                ink.Curve(line, 24, t => { float px = Mathf.Lerp(-118f, 112f, t); return new Vector2(x + px, y + 40f + Sin(px * 0.07f + T * 2f) * 2f); }, 3.6f, t => C(180, 242, 255, 0.8f * Sin(t * Mathf.PI)));
                Glow(ink, x + 110f, y + 38f, 26f, C(170, 240, 255), 0.6f);
                Lantern(ink, x, y, BoatSize);

                if (half < 800f) Title(ink, left, -385f, 118f, 55f, true);   // a tablet: above the moon
                else { float size = Mathf.Min(128f, (moon - 345f - left) * 0.128f); Title(ink, left, -150f, size, size * 0.52f, true); }
                ink.End();
            }
        }

        /// <summary>The light of the lantern at the bow of a boat "s" long.</summary>
        protected void Lantern(LoadingInk ink, float x, float y, float s)
        {
            Glow(ink, x + 0.61f * s, y - 0.29f * s, 0.46f * s, C(255, 180, 90), 0.9f + 0.1f * Sin(T * 3f));
            Glow(ink, x + 0.61f * s, y - 0.29f * s, 0.16f * s, C(255, 240, 200), 0.8f);
        }

        // ================================================================== Lantern Tide

        class LanternTide : LoadingArt
        {
            const float W = 168f, H = 182f, Y = -118f;
            LoadingInk dark, lit, ink;
            Sprite pole, unlit, full, ribs, caps, tassel, shadow, lamp;

            protected override void Build()
            {
                Atlas("lantern");
                dark = Whole("lantern_dark");
                lit = Whole("lantern_lit");
                ink = Layer("Lantern");
                pole = Get("pole"); unlit = Get("unlit"); full = Get("lit"); ribs = Get("ribs"); caps = Get("caps"); tassel = Get("tassel"); shadow = Get("shadow"); lamp = Get("lamp");
            }

            void Harbour(LoadingInk layer, float alpha)
            {
                float wide = Mathf.Max(1f, half / 1180f);
                layer.Begin();
                layer.Bend(Back, 0f, 0f, wide, wide, 32, 40, (u, v) =>
                {
                    float d = Mathf.Max(0f, (v - 0.66f) / 0.34f);
                    return new Vector2(Sin(v * 60f - T * 1.6f) * 6f, Sin(u * 30f + v * 20f + T) * 2f * Step(1f, 0.92f, v)) * d;
                }, null, new Color(1f, 1f, 1f, alpha));
                layer.End();
            }

            // Half the lantern's width at a height: its painted outline is one curve.
            static float HalfWidth(float y)
            {
                float a = 0f, b = 1f;
                for (int i = 0; i < 14; i++)
                {
                    float t = (a + b) * 0.5f, q = 1f - t;
                    float at = H * (-q * q * q - 2.16f * q * q * t + 2.16f * q * t * t + t * t * t);
                    if (at < y) a = t; else b = t;
                }
                float m = 1f - a;
                return W * (0.52f * (m * m * m + a * a * a) + 3.48f * (m * m * a + m * a * a));
            }

            protected override void Paint()
            {
                Harbour(dark, 1f);
                Harbour(lit, Mathf.Pow(P, 1.5f));

                ink.Begin();
                Stars(ink, 14, -480f, -60f);
                float x = Sin(T * 0.7f) * 5f;
                for (int i = 0; i < 16; i++)   // lanterns on the water light in turn
                {
                    float on = Step(i / 16f, i / 16f + 0.08f, P), z = Rnd(i + 20), r = Mathf.Lerp(9f, 26f, z * z);
                    float lx = (i % 2 == 1 ? 1f : -1f) * Mathf.Lerp(330f, half - 50f, (i + 0.5f) / 16f) + Rnd(i) * 40f, ly = Mathf.Lerp(118f, 215f, z * z) + Sin(T * 0.9f + i) * 2f;
                    Glow(ink, lx, ly, r * 4.2f, C(255, 150, 60), 0.12f + 0.75f * on);
                    ink.Draw(lamp, lx, ly, r, new Color(1f, 1f, 1f, 0.12f + 0.88f * on));
                    for (int k = 1; k < 5; k++) Glow(ink, lx + Sin(k * 2f + T * 2f + i) * r * 0.2f, ly + r * (0.9f + k * 0.6f), r * 0.9f, C(255, 150, 60), (0.04f + 0.3f * on) * (1f - k / 6f));
                }
                Glow(ink, x, Y, 560f, C(255, 140, 60), 0.08f + 0.34f * P);
                ink.Draw(pole, 0f, 0f, 1f, White);

                float top = Mathf.Lerp(H + 16f, -H - 26f, P);
                float Wave(float px) { return top + Sin(px * 0.035f + T * 1.7f) * 6f + Sin(px * 0.081f - T * 2.3f) * 3f; }
                ink.Draw(unlit, x, Y, 1f, White);
                ink.Fill(full, x, Y, 40, px => Wave(px + 70f) - 11f, new Color(1f, 0.80f, 0.55f, 0.5f));
                ink.Fill(full, x, Y, 40, Wave, White);
                float edge = Mathf.Abs(top) < H - 6f ? HalfWidth(top) - 5f : 0f;
                if (edge > 0f) ink.Curve(line, 24, t => { float px = Mathf.Lerp(-edge, edge, t); return new Vector2(x + px, Y + Wave(px)); }, 4f, t => C(255, 252, 230, 0.8f));

                float drift = -14f + Sin(T * 0.5f) * 8f;
                ink.Draw(shadow, x + drift, Y + Mathf.Clamp(Wave(drift), -H * 0.18f, H - 14f) - 10f, 1f, 1f, Sin(T * 1.3f) * 0.05f, new Color(1f, 1f, 1f, 0.95f));
                ink.Draw(ribs, x, Y, 1f, White);
                ink.Draw(tassel, x, Y + H + 22f, 1f, 1f, -Sin(T * 0.7f - 0.5f) * 0.08f, White);
                ink.Draw(caps, x, Y, 1f, White);
                Glow(ink, x, Y + 20f, 340f, C(255, 160, 90), 0.34f * P);

                for (int i = 0; i < 34; i++)   // fireflies
                {
                    float a = Rnd(i) * Tau + T * 0.12f * (i % 2 == 1 ? 1f : -1f), r = Mathf.Lerp(230f, 640f, Rnd(i + 50)), blink = Sin(T * 1.3f + i * 3f);
                    Glow(ink, Mathf.Cos(a) * r * 1.25f, Y + Sin(a) * r * 0.55f + Sin(T + i) * 12f, Mathf.Lerp(8f, 19f, Rnd(i + 9)), C(255, 214, 130), (0.25f + 0.75f * blink * blink) * (0.2f + 0.8f * P));
                }
                Title(ink, 0f, 316f, 118f, 58f);
                ink.End();
            }
        }

        // ================================================================== Star Chart

        class StarChart : LoadingArt
        {
            const float Y = -104f;
            // The stars, from the ring's middle; and the lines in the order they are drawn.
            static readonly Vector2[] At =
            {
                new Vector2(-215, -61), new Vector2(-116, 111), new Vector2(178, 107), new Vector2(215, -46), new Vector2(104, 30),   // stern, keel, bow, sail foot
                new Vector2(-92, 34), new Vector2(-9, -261), new Vector2(232, -154), new Vector2(262, -85)                            // sail foot, masthead, pole, lantern
            };
            static readonly int[] Lines = { 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 0, 5, 6, 6, 4, 3, 7, 7, 8 };
            const int LanternStar = 8;

            LoadingInk sky, ink;
            Sprite boat;
            readonly Sprite[] moons = new Sprite[4];
            readonly bool[] lit = new bool[At.Length];
            float total;

            protected override void Build()
            {
                Atlas("chart");
                sky = Whole("chart_sky");
                ink = Layer("Chart");
                boat = Get("boat");
                for (int i = 0; i < 4; i++) moons[i] = Get("moon" + i);
                for (int i = 0; i < Lines.Length; i += 2) total += Vector2.Distance(At[Lines[i]], At[Lines[i + 1]]);
            }

            protected override void Paint()
            {
                float wide = Mathf.Max(1f, half / 1180f);
                sky.Begin();
                sky.Draw(Back, 0f, 0f, wide, wide, 0f, White);
                sky.End();

                ink.Begin();
                Stars(ink, 30, -490f, 290f);
                const float Start = -Mathf.PI / 2f;
                ink.Curve(haze, 120, t => { float q = Start + Tau * P * t; return new Vector2(Mathf.Cos(q) * 359f, Y + Sin(q) * 359f); }, 40f, t => C(255, 190, 100, 0.10f + 0.22f * t));
                for (int i = 0; i < 120 * P; i++)
                {
                    float q = Start + (i + 0.5f) * Tau / 120f, cos = Mathf.Cos(q), sin = Sin(q), a = i % 10 == 0 ? 349f : 352f, b = i % 10 == 0 ? 369f : 366f;
                    ink.Line(line, cos * a, Y + sin * a, cos * b, Y + sin * b, 4.4f, C(255, 226, 165), C(255, 226, 165));
                }

                ink.Draw(boat, 0f, Y + 40f, 1f, new Color(0.8f, 0.85f, 1f, 0.03f + 0.09f * Step(0.3f, 1f, P)));
                float go = P >= 0.97f ? total + 1f : P / 0.97f * total;
                System.Array.Clear(lit, 0, lit.Length);
                lit[0] = true;
                for (int i = 0; i < Lines.Length; i += 2)
                {
                    Vector2 a = At[Lines[i]], b = At[Lines[i + 1]];
                    float length = Vector2.Distance(a, b), t = Mathf.Clamp01(go / length);
                    go -= length;
                    for (float d = 8f; d < length - 4f; d += 11f) { Vector2 p = Vector2.Lerp(a, b, d / length); ink.Draw(dot, p.x, Y + p.y, 1.1f, C(170, 200, 255, 0.35f)); }
                    if (t <= 0f) continue;
                    lit[Lines[i]] = true;
                    if (t >= 1f) lit[Lines[i + 1]] = true;
                    Vector2 e = Vector2.Lerp(a, b, t);
                    ink.Line(haze, a.x, Y + a.y, e.x, Y + e.y, 22f, C(150, 200, 255, 0.4f), C(150, 200, 255, 0.4f));
                    ink.Line(line, a.x, Y + a.y, e.x, Y + e.y, 3.4f, C(215, 234, 255), C(215, 234, 255));
                    if (t < 1f) Spark(ink, e.x, Y + e.y, 26f, C(255, 220, 150), 1f);
                }
                for (int i = 0; i < At.Length; i++)
                {
                    float beat = 0.85f + 0.15f * Sin(T * 2f + At[i].x);
                    if (i == LanternStar)
                    {
                        Glow(ink, At[i].x, Y + At[i].y, lit[i] ? 190f : 40f, C(255, 180, 90), lit[i] ? 0.9f : 0.2f);
                        Spark(ink, At[i].x, Y + At[i].y, lit[i] ? 62f * beat : 14f, C(255, 200, 110), lit[i] ? 1f : 0.5f);
                    }
                    else Spark(ink, At[i].x, Y + At[i].y, lit[i] ? 34f * beat : 12f, C(150, 200, 255), lit[i] ? 1f : 0.55f);
                }
                for (int r = 0; r < 3; r++)   // the sea, dotted
                    for (int i = -17; i <= 17; i++)
                    {
                        float px = i * 17f + r % 2 * 8f, py = 168f + r * 24f + Sin(i * 0.55f + T * 0.8f + r) * 7f;
                        if (px * px + py * py < 330f * 330f) ink.Draw(dot, px, Y + py, 1.9f, C(110, 220, 255, 0.65f - r * 0.17f));
                    }
                for (int side = -1; side <= 1; side += 2)
                    for (int i = 0; i < 4; i++)
                    {
                        float px = 470f + i * 108f;
                        if (px > half - 50f) break;
                        ink.Draw(moons[i], side * px, Y, side, 1f, 0f, White);
                        ink.Draw(dot, side * (px + 54f), Y, 2.4f, C(255, 209, 128, 0.7f));
                    }
                float head = Start + Tau * P;
                Spark(ink, Mathf.Cos(head) * 359f, Y + Sin(head) * 359f, 46f, C(255, 200, 110), 1f);
                Title(ink, 0f, 392f, 112f, 54f);
                ink.End();
            }
        }

        // ================================================================== The Deep Below

        class DeepBelow : LoadingArt
        {
            const float Length = 1060f;   // of the painted whale
            LoadingInk sea, ink;
            Sprite boat, body, lights, shut, open, jellyA, jellyB, bubble;

            protected override void Build()
            {
                Atlas("whale");
                sea = Whole("whale_sea");
                ink = Layer("Whale");
                boat = Get("boat"); body = Get("body"); lights = Get("lights"); shut = Get("shut"); open = Get("open"); jellyA = Get("jellyA"); jellyB = Get("jellyB"); bubble = Get("bubble");
            }

            void Whale(float x, float y, float scale, float phase, float shade)
            {
                // From the snout (0) to the tail (1): the swimming wave grows toward the tail.
                float Along(float u) { return 0.5f - Mathf.Lerp(body.box.xMin, body.box.xMax, u) / Length; }
                Vector2 Swim(float s) { s = Mathf.Max(0f, s); return new Vector2(0f, Length * scale * 0.026f * s * s * Sin(T * 0.9f + phase - s * 2.4f)); }
                Color skin = new Color(shade, shade, shade, 1f);
                ink.Bend(body, x, y, scale, scale, 36, 1, (u, v) => Swim(Along(u)), null, skin);
                ink.Bend(lights, x, y, scale, scale, 60, 1, (u, v) => Swim(Along(u)), (u, v) =>
                {
                    float s = Along(u), on = Step(0.95f - s, 1.05f - s, P * 1.12f);
                    return new Color(1f, 1f, 1f, 0.10f + on * (0.80f + 0.20f * Sin(T * 2.2f + s * 26f)));
                }, White);
                float wake = Step(0.9f, 1f, P);
                Vector2 eye = Swim(0.2f);
                ink.Draw(shut, x, y + eye.y, scale, new Color(1f, 1f, 1f, 1f - Step(0f, 0.4f, wake)));
                ink.Draw(open, x, y + eye.y, scale, new Color(1f, 1f, 1f, Step(0.2f, 0.8f, wake)));
            }

            void Jelly(Sprite s, float x, float y, float r, float phase)
            {
                float beat = Sin(T * 1.6f + phase), scale = r / 34f;
                y += Sin(T * 0.5f + phase) * 14f;
                Glow(ink, x, y - r * 0.3f, r * 3.6f, s.uv == jellyA.uv ? C(120, 235, 255) : C(222, 140, 255), 0.30f + 0.06f * beat);
                ink.Bend(s, x, y, scale * (1f + 0.07f * beat), scale * (1f - 0.05f * beat), 1, 14,
                    (u, v) => new Vector2(Sin(v * 9f - T * 1.8f + phase) * Mathf.Max(0f, v - 0.42f) * r * 0.55f, 0f), null, White);
            }

            protected override void Paint()
            {
                float wide = Mathf.Max(1f, half / 1180f);
                sea.Begin();
                sea.Bend(Back, 0f, 0f, wide, wide, 48, 30, (u, v) =>
                {
                    float d = Step(0.2f, 0.3f, v) * Step(1f, 0.75f, v);   // the light sways, the sky and the sea bed don't
                    return new Vector2(Sin(u * 14f + T * 0.55f) * 11f * d * v, Sin(u * 22f + T * 0.9f) * 4f * d * (1f - v));
                }, null, White);
                sea.End();

                ink.Begin();
                Stars(ink, 14, -490f, -340f, new Vector3(-360f, -388f, 55f));
                Glow(ink, 230f, -190f, 130f, C(255, 190, 100), 0.10f + 0.30f * P);
                Plankton(ink, 44, -200f, 400f, 11f);
                Jelly(jellyA, -half * 0.80f, -30f, 34f, 1f);
                Jelly(jellyB, -half * 0.62f, 105f, 20f, 3f);
                Jelly(jellyB, half * 0.84f, 20f, 40f, 5f);
                Jelly(jellyA, half * 0.70f, -120f, 18f, 2f);
                Jelly(jellyA, half * 0.93f, -150f, 14f, 7f);
                Whale(-455f, 196f + Sin(T * 0.5f + 2f) * 6f, 290f / Length, 1.7f, 0.88f);
                Whale(30f, 12f + Sin(T * 0.5f) * 8f, 1f, 0f, 1f);
                float y = -262f + Sin(T * 0.9f + 1.4f) * 4f;
                ink.Draw(boat, 170f, y, 1f, 1f, Sin(T * 0.8f) * 0.04f, White);
                Lantern(ink, 170f, y, 128f);
                for (int i = 0; i < 26; i++)
                {
                    float u = Mathf.Repeat(Rnd(i) + T * 0.03f * (1f + Rnd(i + 5)), 1f);
                    ink.Draw(bubble, 470f + (Rnd(i + 60) - 0.5f) * 70f + Sin(u * 9f + i) * 12f, Mathf.Lerp(10f, -235f, u), Mathf.Lerp(2f, 7f, Rnd(i + 8)), C(190, 245, 255, 0.4f * (1f - u)));
                }
                Title(ink, 0f, 392f, 118f, 56f);
                ink.End();
            }
        }

        // ================================================================== Paper Theatre

        class PaperTheatre : LoadingArt
        {
            const float Painted = 1087f;   // half the width it was painted for; the stage stretches to the screen's
            static readonly float[] Period = { 190f, 236f, 282f, 330f }, Speed = { 9f, -13f, 17f, -21f }, Thread = { 124f, 186f, 142f, 104f, 142f, 186f, 124f };
            LoadingInk sky, back, hills, stage, frame, front;
            Sprite moon, cloud, beam, lighthouse, headland, boat, star, starlit;
            readonly Sprite[] waves = new Sprite[4];

            protected override void Build()
            {
                Atlas("paper");
                sky = Whole("paper_sky");
                back = Layer("Moon");
                hills = Whole("paper_hills");
                stage = Layer("Sea");
                frame = Whole("paper_frame");
                front = Layer("Stars");
                moon = Get("moon"); cloud = Get("cloud"); beam = Get("beam"); lighthouse = Get("lighthouse"); headland = Get("headland"); boat = Get("boat"); star = Get("star"); starlit = Get("starlit");
                for (int i = 0; i < 4; i++) waves[i] = Get("wave" + i);
            }

            void Wave(int i)
            {
                Sprite s = waves[i];
                float length = Period[i], inset = 3f / s.box.width * s.uv.width;   // the tile was painted 3 units wider on both sides
                s.uv = Rect.MinMaxRect(s.uv.xMin + inset, s.uv.yMin, s.uv.xMax - inset, s.uv.yMax);
                s.box = Rect.MinMaxRect(0f, s.box.yMin, length, s.box.yMax);
                float reach = 900f * half / Painted;   // the frame hides the rest
                for (float x = -reach - length + Mathf.Repeat(T * Speed[i], length); x < reach; x += length) stage.Draw(s, x, Sin(T * 0.8f + i * 1.4f) * 3f, 1f, White);
            }

            static void One(LoadingInk ink, Sprite s, float k)
            {
                ink.Begin();
                ink.Draw(s, 0f, 0f, k, 1f, 0f, White);
                ink.End();
            }

            protected override void Paint()
            {
                float k = half / Painted;
                One(sky, Box(-Painted, -500f, Painted, 500f), k);
                One(hills, Box(-Painted, -160f, Painted, 260f), k);
                One(frame, Box(-Painted, -500f, Painted, 500f), k);

                back.Begin();
                back.Draw(moon, 70f * k, -85f, 1f, White);
                float drift = Sin(T * 0.12f) * 22f;
                back.Draw(cloud, -330f * k + drift, -70f, 1.15f, C(208, 82, 141));
                back.Draw(cloud, 410f * k - drift, -150f, 0.95f, C(224, 102, 143));
                back.Draw(cloud, 270f * k + drift * 0.6f, 20f, 0.8f, C(245, 138, 146));
                back.Draw(cloud, -150f * k - drift * 0.7f, -215f, 0.6f, C(192, 74, 144));
                back.End();

                stage.Begin();
                float lx = 560f * k, ly = 90f, swing = Sin(T * 0.35f) * 0.10f;
                stage.Draw(beam, lx, ly - 166f, 1f, 1f, Mathf.PI + 0.12f + swing, White);
                stage.Draw(beam, lx, ly - 166f, 0.875f, 1f, -0.16f + swing, White);
                stage.Draw(lighthouse, lx, ly, 1f, White);
                Glow(stage, lx, ly - 164f, 120f, C(255, 220, 140), 0.8f);
                stage.Draw(headland, 0f, 0f, k, 1f, 0f, White);
                Wave(0);
                Wave(1);
                float bx = -150f * k, by = 192f + Sin(T * 1.1f) * 7f;
                stage.Draw(boat, bx, by, 1f, 1f, Sin(T * 0.9f) * 0.045f, White);
                Lantern(stage, bx, by, 300f);
                Wave(2);
                Wave(3);
                stage.End();

                front.Begin();
                for (int i = 0; i < 7; i++)
                {
                    float x = (i - 3) * 212f * k, turn = Sin(T * 0.8f + i * 1.3f) * 0.035f, on = Step((i + 0.35f) / 7.35f, (i + 1f) / 7.35f, P);
                    float sx = x - Sin(turn) * Thread[i], sy = -500f + Mathf.Cos(turn) * Thread[i], pop = 1f + 0.25f * Sin(on * Mathf.PI);
                    front.Line(line, x, -500f, sx, sy - 30f, 2.8f, C(255, 225, 190, 0.4f), C(255, 225, 190, 0.4f));
                    Glow(front, sx, sy, 150f, C(255, 200, 100), on * (0.8f + 0.12f * Sin(T * 2f + i)));
                    front.Draw(star, sx, sy, pop, pop, turn, White);
                    front.Draw(starlit, sx, sy, pop, pop, turn, new Color(1f, 1f, 1f, on));
                }
                Title(front, 0f, 408f, 104f, 48f);
                front.End();
            }
        }
    }
}
