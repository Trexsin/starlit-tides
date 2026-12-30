// UiKit: the shapes, fonts and card pictures the runtime-built UI shares.
//
// Sprites are drawn into small textures the first time they're asked for
// (anti-aliased, white, so an Image's colour tints them) and kept for the
// session. Rounded panels and outlines come with 9-slice borders, so one
// sprite fits any size. The fonts and the glowing title material are taken
// from the HUD the scene was built with, so everything matches.
//
// Card pictures (CardArt) are painted by tools/card_art/generate_card_art.py
// into Resources/CardArt/<card id>.jpg.

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlitTides
{
    public static class UiKit
    {
        public static readonly Color Gold = new Color(1f, 0.82f, 0.5f);
        public static readonly Color Ink = new Color(0.86f, 0.92f, 1f);
        public static readonly Color Muted = new Color(0.58f, 0.66f, 0.8f);
        public static readonly Color Glass = new Color(0.025f, 0.035f, 0.09f, 0.72f);
        public static readonly Color Night = new Color(0.035f, 0.045f, 0.11f, 1f);

        static Sprite rounded, roundedSmall, outline, outlineThin, circle, ring, ringThin, ringMid, ticks, glow, diamond, sparkle, fadeDown, fadeUp, fadeSide, pill, leaf, star5, crescent;
        static TMP_FontAsset titleFont, bodyFont;
        static Material titleGlow;
        static readonly Dictionary<string, Texture2D> art = new Dictionary<string, Texture2D>();

        // ------------------------------------------------------------------ fonts

        public static TMP_FontAsset TitleFont { get { FindFonts(); return titleFont; } }
        public static TMP_FontAsset BodyFont { get { FindFonts(); return bodyFont; } }
        public static Material TitleGlow { get { FindFonts(); return titleGlow; } }

        static void FindFonts()
        {
            if (titleFont != null) return;
            HudView hud = HudView.Instance != null ? HudView.Instance : Object.FindAnyObjectByType<HudView>();
            if (hud != null)
            {
                if (hud.bestText != null) titleFont = hud.bestText.font;
                if (hud.scoreText != null) bodyFont = hud.scoreText.font;
                if (hud.comboText != null) titleGlow = hud.comboText.fontSharedMaterial;
            }
            if (titleFont == null) titleFont = TMP_Settings.defaultFontAsset;
            if (bodyFont == null) bodyFont = titleFont;
        }

        // ------------------------------------------------------------------ card pictures

        /// <summary>The painting for a card, or null if it has none.</summary>
        public static Texture2D CardArt(Card card)
        {
            if (card == null) return null;
            string key = card.id.ToLowerInvariant().Replace(' ', '_');
            Texture2D tex;
            if (!art.TryGetValue(key, out tex))
            {
                tex = Resources.Load<Texture2D>("CardArt/" + key);
                art[key] = tex;
            }
            return tex;
        }

        /// <summary>A square crop from the middle of a card's painting, for icons.</summary>
        public static Rect IconCrop { get { return new Rect(0.22f, 0.08f, 0.56f, 0.8f); } }

        // ------------------------------------------------------------------ sprites

        /// <summary>A filled rounded rectangle, 9-sliced (corner radius 24 px at multiplier 1).</summary>
        public static Sprite Rounded { get { return rounded != null ? rounded : rounded = RoundRect(24, 0f); } }
        /// <summary>A filled rounded rectangle with a tighter corner (10 px).</summary>
        public static Sprite RoundedSmall { get { return roundedSmall != null ? roundedSmall : roundedSmall = RoundRect(10, 0f); } }
        /// <summary>A fully round-ended bar (pill), 9-sliced.</summary>
        public static Sprite Pill { get { return pill != null ? pill : pill = RoundRect(16, 0f); } }
        /// <summary>A rounded outline 2 px wide (corner 24 px).</summary>
        public static Sprite Outline { get { return outline != null ? outline : outline = RoundRect(24, 2.2f); } }
        /// <summary>A rounded hairline (corner 10 px).</summary>
        public static Sprite OutlineThin { get { return outlineThin != null ? outlineThin : outlineThin = RoundRect(10, 1.4f); } }
        public static Sprite Circle { get { return circle != null ? circle : circle = Radial(128, d => Edge(d, 0.5f)); } }
        /// <summary>A thick ring (for radial meters).</summary>
        public static Sprite Ring { get { return ring != null ? ring : ring = Radial(256, d => Edge(d, 0.5f) * (1f - Edge(d, 0.4f))); } }
        /// <summary>A medium ring (the light meter's reserve arc).</summary>
        public static Sprite RingMid { get { return ringMid != null ? ringMid : ringMid = Radial(256, d => Edge(d, 0.5f) * (1f - Edge(d, 0.462f))); } }
        public static Sprite RingThin { get { return ringThin != null ? ringThin : ringThin = Radial(256, d => Edge(d, 0.5f) * (1f - Edge(d, 0.485f))); } }
        /// <summary>Soft round glow, brightest in the middle.</summary>
        public static Sprite Glow { get { return glow != null ? glow : glow = Radial(128, d => { float t = Mathf.Clamp01(1f - d * 2f); return t * t * (3f - 2f * t); }); } }
        public static Sprite Diamond { get { return diamond != null ? diamond : diamond = Shape(64, (x, y) => Edge(Mathf.Abs(x) + Mathf.Abs(y), 0.5f)); } }
        /// <summary>A four-pointed sparkle.</summary>
        public static Sprite Sparkle
        {
            get
            {
                if (sparkle != null) return sparkle;
                return sparkle = Shape(128, (x, y) =>
                {
                    float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
                    float star = Mathf.Pow(Mathf.Sqrt(ax) + Mathf.Sqrt(ay), 2f);
                    float core = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y) * 6f);
                    return Mathf.Max(Edge(star, 0.5f), core);
                });
            }
        }
        /// <summary>A pointed leaf (two overlapping circles): the Uncommon gem.</summary>
        public static Sprite Leaf
        {
            get
            {
                if (leaf != null) return leaf;
                return leaf = Shape(64, (x, y) =>
                {
                    float d1 = Mathf.Sqrt((x - 0.24f) * (x - 0.24f) + y * y);
                    float d2 = Mathf.Sqrt((x + 0.24f) * (x + 0.24f) + y * y);
                    return Edge(Mathf.Max(d1, d2), 0.46f);
                });
            }
        }

        /// <summary>A five-pointed star: the Legendary gem.</summary>
        public static Sprite Star5
        {
            get
            {
                if (star5 != null) return star5;
                return star5 = Shape(128, (x, y) => Edge(StarDistance(x, y, 0.48f, 0.42f), 0f));
            }
        }

        /// <summary>A crescent moon: the Mythic gem.</summary>
        public static Sprite Crescent
        {
            get
            {
                if (crescent != null) return crescent;
                return crescent = Shape(96, (x, y) =>
                {
                    float outer = Edge(Mathf.Sqrt(x * x + y * y), 0.46f);
                    float bite = Edge(Mathf.Sqrt((x - 0.2f) * (x - 0.2f) + (y - 0.1f) * (y - 0.1f)), 0.37f);
                    return outer * (1f - bite);
                });
            }
        }

        /// <summary>The gem shape of a rarity, so tiers read without colour too.</summary>
        public static Sprite RarityGem(Rarity r)
        {
            switch (r)
            {
                case Rarity.Uncommon: return Leaf;
                case Rarity.Rare: return Diamond;
                case Rarity.Legendary: return Star5;
                case Rarity.Mythic: return Crescent;
                default: return Circle;
            }
        }

        // Signed distance to a five-pointed star (negative inside), pointing up.
        static float StarDistance(float px, float py, float r, float rf)
        {
            Vector2 k1 = new Vector2(0.809016994f, -0.587785252f);
            Vector2 k2 = new Vector2(-k1.x, k1.y);
            Vector2 p = new Vector2(Mathf.Abs(px), py);
            p -= 2f * Mathf.Max(Vector2.Dot(k1, p), 0f) * k1;
            p -= 2f * Mathf.Max(Vector2.Dot(k2, p), 0f) * k2;
            p.x = Mathf.Abs(p.x);
            p.y -= r;
            Vector2 ba = rf * new Vector2(-k1.y, k1.x) - new Vector2(0f, 1f);
            float h = Mathf.Clamp(Vector2.Dot(p, ba) / Vector2.Dot(ba, ba), 0f, r);
            return (p - ba * h).magnitude * Mathf.Sign(p.y * ba.x - p.x * ba.y);
        }

        /// <summary>Twelve tick marks around a circle (the light meter's dial).</summary>
        public static Sprite Ticks
        {
            get
            {
                if (ticks != null) return ticks;
                return ticks = Shape(256, (x, y) =>
                {
                    float d = Mathf.Sqrt(x * x + y * y);
                    float a = Mathf.Atan2(y, x) / (Mathf.PI * 2f) * 12f;
                    float f = Mathf.Abs(a - Mathf.Round(a));
                    float band = Edge(d, 0.5f) * (1f - Edge(d, 0.455f));
                    return band * Mathf.Clamp01(1f - f * 14f);
                });
            }
        }
        /// <summary>Opaque at the bottom, clear at the top.</summary>
        public static Sprite FadeUp { get { return fadeUp != null ? fadeUp : fadeUp = Gradient(false); } }
        /// <summary>Opaque at the top, clear at the bottom.</summary>
        public static Sprite FadeDown { get { return fadeDown != null ? fadeDown : fadeDown = Gradient(true); } }
        /// <summary>Opaque in the middle, clear at both ends (left to right): an ornament line.</summary>
        public static Sprite FadeSide
        {
            get
            {
                if (fadeSide != null) return fadeSide;
                Texture2D t = NewTexture(128, 4);
                var px = new Color32[128 * 4];
                for (int x = 0; x < 128; x++)
                {
                    float u = x / 127f;
                    byte a = (byte)(Mathf.Sin(u * Mathf.PI) * Mathf.Sin(u * Mathf.PI) * 255f);
                    for (int y = 0; y < 4; y++) px[y * 128 + x] = new Color32(255, 255, 255, a);
                }
                t.SetPixels32(px); t.Apply(false, true);
                return fadeSide = Sprite.Create(t, new Rect(0, 0, 128, 4), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        // Pixels per unit of the texture being drawn, so Edge() smooths over about one pixel.
        static float aa = 128f;
        static float Edge(float d, float r) { return Mathf.Clamp01((r - d) * aa + 0.5f); }

        static Texture2D NewTexture(int w, int h)
        {
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.hideFlags = HideFlags.DontSave;
            return t;
        }

        static Sprite Shape(int size, System.Func<float, float, float> alpha)
        {
            Texture2D t = NewTexture(size, size);
            var px = new Color32[size * size];
            aa = size;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size - 0.5f, v = (y + 0.5f) / size - 0.5f;
                    float a = alpha(u, v);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            t.SetPixels32(px); t.Apply(false, true);
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite Radial(int size, System.Func<float, float> alpha)
        {
            Texture2D t = NewTexture(size, size);
            var px = new Color32[size * size];
            aa = size;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size - 0.5f, v = (y + 0.5f) / size - 0.5f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(d)) * 255f));
                }
            t.SetPixels32(px); t.Apply(false, true);
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite wheelSpokes;
        /// <summary>A ship's wheel without its rim: eight spokes that end in handles (CaptainWheel).</summary>
        public static Sprite WheelSpokes
        {
            get
            {
                return wheelSpokes != null ? wheelSpokes : wheelSpokes = Shape(192, (x, y) =>
                {
                    float r = Mathf.Sqrt(x * x + y * y), step = Mathf.PI / 4f;
                    float a = Mathf.Repeat(Mathf.Atan2(y, x) + step * 0.5f, step) - step * 0.5f;   // the angle to the nearest spoke
                    float along = r * Mathf.Cos(a), across = Mathf.Abs(r * Mathf.Sin(a));
                    float handle = new Vector2(Mathf.Max(0f, Mathf.Abs(along - 0.435f) - 0.025f), across).magnitude;
                    return Mathf.Max(Edge(across, 0.03f) * Edge(along, 0.44f), Edge(handle, 0.038f));
                });
            }
        }

        /// <summary>A rounded rectangle texture; thickness 0 fills it, otherwise only an outline.</summary>
        static Sprite RoundRect(int radius, float thickness)
        {
            int size = radius * 2 + 8;
            Texture2D t = NewTexture(size, size);
            var px = new Color32[size * size];
            float c = size * 0.5f;
            float half = c - 1f;   // the shape's half-size (a pixel of margin)
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - c) - (half - radius);
                    float qy = Mathf.Abs(y + 0.5f - c) - (half - radius);
                    float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    float a = Mathf.Clamp01(0.5f - outside);
                    if (thickness > 0f) a *= Mathf.Clamp01(outside + thickness + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            t.SetPixels32(px); t.Apply(false, true);
            float b = radius + 3f;
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        static Sprite Gradient(bool topOpaque)
        {
            Texture2D t = NewTexture(4, 64);
            var px = new Color32[4 * 64];
            for (int y = 0; y < 64; y++)
            {
                float v = y / 63f;            // 0 bottom, 1 top
                float a = topOpaque ? v : 1f - v;
                a = a * a * (3f - 2f * a);
                for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            t.SetPixels32(px); t.Apply(false, true);
            return Sprite.Create(t, new Rect(0, 0, 4, 64), new Vector2(0.5f, 0.5f), 100f);
        }

        // ------------------------------------------------------------------ building blocks

        public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            return CardPickView.Rect(name, parent, anchor, position, size);
        }

        public static RectTransform Stretch(string name, Transform parent)
        {
            return CardPickView.Stretch(name, parent);
        }

        public static Image Image(string name, Transform parent, Sprite sprite, Color color, Vector2 anchor, Vector2 position, Vector2 size, bool sliced = false, float pixelsPerUnit = 1f)
        {
            Image img = CardPickView.Picture(name, parent, sprite, color, anchor, position, size);
            if (sliced)
            {
                img.type = UnityEngine.UI.Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = pixelsPerUnit;
            }
            return img;
        }

        public static RawImage Raw(string name, Transform parent, Texture tex, Vector2 anchor, Vector2 position, Vector2 size)
        {
            RectTransform rt = Rect(name, parent, anchor, position, size);
            RawImage img = rt.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            return img;
        }

        public static TextMeshProUGUI Text(string name, Transform parent, string text, bool title, float size, Color color,
                                           TextAlignmentOptions align, Vector2 anchor, Vector2 position, Vector2 box, float spacing = 0f)
        {
            TextMeshProUGUI t = CardPickView.Label(name, parent, text, title ? TitleFont : BodyFont, size, color, align, anchor, position, box);
            t.characterSpacing = spacing;
            return t;
        }

        /// <summary>A soft drop shadow under text, so it reads on a bright sky.</summary>
        public static void Shadow(TextMeshProUGUI t, float softness = 0.35f, float alpha = 0.6f)
        {
            if (t == null) return;
            // Underlay is a material property: give this text its own copy of the material.
            Material m = new Material(t.fontSharedMaterial);
            m.EnableKeyword("UNDERLAY_ON");
            m.SetColor("_UnderlayColor", new Color(0f, 0.01f, 0.04f, alpha));
            m.SetFloat("_UnderlayOffsetX", 0.4f);
            m.SetFloat("_UnderlayOffsetY", -0.6f);
            m.SetFloat("_UnderlaySoftness", softness);
            t.fontSharedMaterial = m;
        }

        /// <summary>Makes a rounded mask that clips its children.</summary>
        public static RectTransform Mask(string name, Transform parent, Sprite shape, Vector2 anchor, Vector2 position, Vector2 size, float pixelsPerUnit = 1f)
        {
            Image img = Image(name, parent, shape, Color.white, anchor, position, size, true, pixelsPerUnit);
            Mask mask = img.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            return img.rectTransform;
        }

        public static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float x = Mathf.Clamp01(t) - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }

        public static float EaseOut(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t) * (1f - t); }

        public static Color Alpha(Color c, float a) { c.a = a; return c; }
    }
}
