// ThreatIndicators: arrows at the screen edge for strikes you can't see.
//
// Every creature winding up a strike reports where it will land
// (AttackDirector.Warn). If that spot is on screen, the glowing ring on the
// water and the creature's own glow are the warning. If it's off screen (a
// creature beside or behind the camera), an arrow at the nearest screen edge
// points at it, turning from amber to red and pulsing faster as the strike
// gets closer.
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
        public Color calmColor = new Color(1f, 0.78f, 0.35f, 0.9f);
        public Color urgentColor = new Color(1f, 0.25f, 0.18f, 1f);

        Canvas canvas;
        Sprite arrowSprite;
        readonly List<Image> arrows = new List<Image>();

        void Start()
        {
            GameObject go = new GameObject("Threat Indicators", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            arrowSprite = MakeArrowSprite();
        }

        void OnDestroy()
        {
            if (arrowSprite != null)
            {
                Destroy(arrowSprite.texture);
                Destroy(arrowSprite);
            }
        }

        void LateUpdate()
        {
            AttackDirector director = AttackDirector.Instance;
            Camera cam = Camera.main;
            GameManager game = GameManager.Instance;
            bool show = director != null && cam != null && canvas != null && game != null && game.IsPlaying && !PhotoMode.IsActive;

            int used = 0;
            if (show)
            {
                float size = Screen.height * arrowSize;
                foreach (AttackDirector.Warning w in director.Warnings)
                {
                    Vector3 v = cam.WorldToViewportPoint(w.position + Vector3.up * 0.5f);
                    bool behind = v.z < 0f;
                    bool onScreen = !behind && v.x > 0.03f && v.x < 0.97f && v.y > 0.03f && v.y < 0.97f;
                    if (onScreen) continue;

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
            if (director != null) director.ClearWarnings();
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
