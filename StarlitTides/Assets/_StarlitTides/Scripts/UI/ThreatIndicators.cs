// ThreatIndicators: a caution sign over every attack, and arrows at the screen
// edge for strikes you can't see.
//
// Every creature (and boss) winding up a strike reports where it will land
// (AttackDirector.Warn). If that spot is on screen, a sea-glow warning mark (a
// luminous diamond with a soft halo) blooms above it the moment the attack
// begins and floats there. A thin ring of light closes in on it, so the ring
// meeting the diamond is the moment of the strike; the mark warms from moon
// gold to coral and breathes faster as it nears. It fades once the strike is over. Warnings
// close together on screen (a row of falling stars) share one sign, and only
// the most urgent few are shown. If the spot is off screen (a creature beside
// or behind the camera), an arrow at the nearest screen edge points at it in
// the same colours.
//
// Built entirely in code (its own overlay canvas and a generated arrow
// sprite), added next to the AttackDirector at runtime.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StarlitTides
{
    public class ThreatIndicators : MonoBehaviour
    {
        [Tooltip("Arrow size as a fraction of the screen height.")]
        public float arrowSize = 0.05f;
        [Tooltip("Distance of the arrows from the screen edge (fraction of the screen).")]
        public float edgeInset = 0.06f;
        public Color calmColor = new Color(1f, 0.86f, 0.58f, 0.85f);
        public Color urgentColor = new Color(1f, 0.4f, 0.42f, 1f);
        [Tooltip("Caution sign size as a fraction of the screen height.")]
        public float cautionSize = 0.065f;
        [Tooltip("Height of the caution sign above the spot that will be struck (m).")]
        public float cautionHeight = 2.6f;
        [Tooltip("Most caution signs shown at once (the most urgent win).")]
        public int maxCautions = 5;

        Canvas canvas;
        Sprite arrowSprite, cautionSprite, ringSprite;
        readonly List<Image> arrows = new List<Image>();

        // A caution sign on screen. It keeps following the warning nearest to where it was last frame,
        // so it pops only when an attack really begins.
        class Caution
        {
            public Image image, ring;
            public Vector2 pos;
            public float born, urgency, alpha, scale = 1f;
            public bool live, claimed;
        }
        struct Spot { public Vector2 pos; public float urgency, scale; }
        readonly List<Caution> cautions = new List<Caution>();
        readonly List<Spot> spots = new List<Spot>();

        void Start()
        {
            GameObject go = new GameObject("Threat Indicators", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            arrowSprite = MakeArrowSprite();
            cautionSprite = MakeCautionSprite();
            ringSprite = MakeRingSprite();
        }

        void OnDestroy()
        {
            if (arrowSprite != null)
            {
                Destroy(arrowSprite.texture);
                Destroy(arrowSprite);
            }
            if (cautionSprite != null)
            {
                Destroy(cautionSprite.texture);
                Destroy(cautionSprite);
            }
            if (ringSprite != null)
            {
                Destroy(ringSprite.texture);
                Destroy(ringSprite);
            }
        }

        void LateUpdate()
        {
            AttackDirector director = AttackDirector.Instance;
            Camera cam = Camera.main;
            GameManager game = GameManager.Instance;
            bool show = director != null && cam != null && canvas != null && game != null && game.IsPlaying && !PhotoMode.IsActive && !BossCinematic.Playing;

            int used = 0;
            spots.Clear();
            if (show)
            {
                float size = Screen.height * arrowSize;
                foreach (AttackDirector.Warning w in director.Warnings)
                {
                    Vector3 v = cam.WorldToViewportPoint(w.position + Vector3.up * 0.5f);
                    bool behind = v.z < 0f;
                    bool onScreen = !behind && v.x > 0.03f && v.x < 0.97f && v.y > 0.03f && v.y < 0.97f;
                    if (onScreen)
                    {
                        AddSpot(cam, w);
                        continue;
                    }

                    // Direction from the screen centre toward the threat (mirrored if it's behind the camera).
                    Vector2 dir = new Vector2(v.x - 0.5f, v.y - 0.5f);
                    if (behind) dir = -dir;
                    if (dir.sqrMagnitude < 1e-6f) dir = Vector2.down;
                    dir.Normalize();

                    // Push the point out to the inset rectangle around the screen.
                    float half = 0.5f - edgeInset;
                    float scale = half / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.y));
                    Vector2 viewport = new Vector2(0.5f, 0.5f) + dir * scale;

                    Image arrow = Arrow(used++);
                    RectTransform rt = arrow.rectTransform;
                    rt.position = new Vector3(viewport.x * Screen.width, viewport.y * Screen.height, 0f);
                    rt.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
                    float pulse = 1f + 0.18f * Mathf.Sin(Time.unscaledTime * Mathf.Lerp(8f, 22f, w.urgency));
                    rt.sizeDelta = new Vector2(size, size) * pulse;
                    arrow.color = Color.Lerp(calmColor, urgentColor, w.urgency);
                    arrow.enabled = true;
                }
            }

            for (int i = used; i < arrows.Count; i++) arrows[i].enabled = false;
            DrawCautions(show);
            if (director != null) director.ClearWarnings();
        }

        // An on-screen warning: merged into a nearby spot if there is one (keeping the higher urgency).
        void AddSpot(Camera cam, AttackDirector.Warning w)
        {
            Vector3 s = cam.WorldToScreenPoint(w.position + Vector3.up * cautionHeight);
            if (s.z <= 0f) return;
            Vector2 p = new Vector2(Mathf.Clamp(s.x, Screen.width * 0.04f, Screen.width * 0.96f), Mathf.Clamp(s.y, Screen.height * 0.06f, Screen.height * 0.92f));
            // Farther away: a little smaller.
            float scale = Mathf.Lerp(1.15f, 0.65f, Mathf.Clamp01(s.z / 90f));
            float merge = Screen.height * 0.07f;
            for (int i = 0; i < spots.Count; i++)
            {
                if ((spots[i].pos - p).sqrMagnitude > merge * merge) continue;
                if (w.urgency > spots[i].urgency) spots[i] = new Spot { pos = p, urgency = w.urgency, scale = scale };
                return;
            }
            spots.Add(new Spot { pos = p, urgency = w.urgency, scale = scale });
        }

        void DrawCautions(bool show)
        {
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            if (show && spots.Count > maxCautions) spots.Sort((a, b) => b.urgency.CompareTo(a.urgency));
            int count = show ? Mathf.Min(spots.Count, maxCautions) : 0;
            foreach (Caution c in cautions) c.claimed = false;

            float follow = Screen.height * 0.14f;
            for (int i = 0; i < count; i++)
            {
                Spot s = spots[i];
                // The sign that was nearest last frame follows this warning; otherwise a new one pops up.
                Caution best = null;
                float bestD = follow * follow;
                foreach (Caution c in cautions)
                {
                    if (c.claimed || !c.live) continue;
                    float d = (c.pos - s.pos).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = c; }
                }
                if (best == null)
                {
                    best = FreeCaution();
                    best.live = true; best.born = now; best.alpha = 0f; best.pos = s.pos;
                    best.scale = s.scale;
                }
                best.claimed = true;
                best.pos = Vector2.Lerp(best.pos, s.pos, 1f - Mathf.Exp(-25f * dt));
                best.urgency = s.urgency;
                best.scale = Mathf.Lerp(best.scale, s.scale, 1f - Mathf.Exp(-8f * dt));
            }

            float baseSize = Screen.height * cautionSize;
            foreach (Caution c in cautions)
            {
                if (!c.live) continue;
                // Fade in fast when it appears, out fast once its strike is over.
                c.alpha = Mathf.MoveTowards(c.alpha, c.claimed ? 1f : 0f, dt * (c.claimed ? 10f : 6f));
                if (!c.claimed && c.alpha <= 0f) { c.live = false; c.image.enabled = false; c.ring.enabled = false; continue; }

                float age = now - c.born, u = c.urgency;
                // Blooms in softly, breathes faster as the strike nears, floats on a slow swell.
                float bloom = Mathf.SmoothStep(0.55f, 1f, Mathf.Clamp01(age / 0.28f));
                float breathe = 1f + 0.07f * Mathf.Sin(now * Mathf.Lerp(3.5f, 11f, u)) * Mathf.Lerp(0.5f, 1f, u);
                float bob = Mathf.Sin(now * 2.2f + c.born * 7f) * baseSize * 0.06f;

                RectTransform rt = c.image.rectTransform;
                rt.position = new Vector3(c.pos.x, c.pos.y + bob, 0f);
                float size = baseSize * c.scale * bloom * breathe * Mathf.Lerp(0.95f, 1.1f, u);
                rt.sizeDelta = new Vector2(size, size);
                Color col = Color.Lerp(calmColor, urgentColor, u * u);
                col.a *= c.alpha;
                c.image.color = col;
                c.image.enabled = true;

                // The closing ring: wide and faint at first, it reaches the diamond as the strike lands.
                float ringSize = baseSize * c.scale * bloom * Mathf.Lerp(2.3f, 0.62f, u);
                c.ring.rectTransform.sizeDelta = new Vector2(ringSize, ringSize);
                Color ringCol = col;
                ringCol.a *= Mathf.Lerp(0.3f, 1f, u);
                c.ring.color = ringCol;
                c.ring.enabled = true;
            }
        }

        Caution FreeCaution()
        {
            foreach (Caution c in cautions) if (!c.live) return c;
            GameObject go = new GameObject("Caution", typeof(RectTransform));
            go.transform.SetParent(canvas.transform, false);
            Image image = go.AddComponent<Image>();
            image.sprite = cautionSprite;
            image.raycastTarget = false;
            image.enabled = false;

            GameObject ringGo = new GameObject("Ring", typeof(RectTransform));
            ringGo.transform.SetParent(go.transform, false);
            Image ring = ringGo.AddComponent<Image>();
            ring.sprite = ringSprite;
            ring.raycastTarget = false;
            ring.enabled = false;

            var caution = new Caution { image = image, ring = ring };
            cautions.Add(caution);
            return caution;
        }

        // The warning mark: a tall luminous diamond with a brighter rim and a dark "!", inside a soft
        // halo of sea glow. White, so the Image colour tints it.
        static Sprite MakeCautionSprite()
        {
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32[] pixels = new Color32[size * size];
            float px = size * 0.2f;   // pixels per unit of the diamond's edge measure (for anti-aliasing)
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - p.magnitude), 2.2f) * 0.5f;
                    // Diamond: |x| / 0.36 + |y| / 0.5 <= 1 (negative inside).
                    float k = Mathf.Abs(p.x) / 0.36f + Mathf.Abs(p.y) / 0.5f - 1f;
                    float diamond = Mathf.Clamp01(-k * px + 0.5f);
                    float rim = Mathf.Clamp01((k + 0.16f) * px + 0.5f);
                    // The "!": a bar that widens toward the top, and a dot.
                    bool bar = p.y > -0.06f && p.y < 0.27f && Mathf.Abs(p.x) < Mathf.Lerp(0.032f, 0.05f, (p.y + 0.06f) / 0.33f);
                    bool dot = (p - new Vector2(0f, -0.18f)).magnitude < 0.05f;
                    float body = bar || dot ? 0.14f : Mathf.Lerp(0.82f, 1f, rim);
                    float light = Mathf.Lerp(1f, body, diamond);
                    float alpha = Mathf.Max(halo, diamond * 0.95f);
                    byte v = (byte)(255f * light);
                    pixels[y * size + x] = new Color32(v, v, v, (byte)(255f * alpha));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        // A thin glowing ring (radius 0.88 of the sprite) with a faint bloom around it.
        static Sprite MakeRingSprite()
        {
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                    float d = p.magnitude - 0.88f;
                    float line = Mathf.Exp(-(d / 0.028f) * (d / 0.028f));
                    float bloom = Mathf.Exp(-(d / 0.09f) * (d / 0.09f)) * 0.3f;
                    float a = Mathf.Clamp01(line + bloom);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255f * a));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        Image Arrow(int index)
        {
            while (arrows.Count <= index)
            {
                GameObject go = new GameObject("Arrow", typeof(RectTransform));
                go.transform.SetParent(canvas.transform, false);
                Image image = go.AddComponent<Image>();
                image.sprite = arrowSprite;
                image.raycastTarget = false;
                image.enabled = false;
                arrows.Add(image);
            }
            return arrows[index];
        }

        // A soft-edged triangle pointing up, with a bright core.
        static Sprite MakeArrowSprite()
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;   // -1..1
                    float v = (y + 0.5f) / size;             // 0 bottom .. 1 tip
                    // Inside the triangle: |u| < (1 - v) * 0.9, above v = 0.08.
                    float edge = (1f - v) * 0.9f - Mathf.Abs(u);
                    float bottom = v - 0.08f;
                    float d = Mathf.Min(edge, bottom);
                    float a = Mathf.Clamp01(d * 14f);
                    float core = Mathf.Clamp01(d * 4f);
                    byte c = (byte)(200 + 55 * core);
                    pixels[y * size + x] = new Color32(c, c, c, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
