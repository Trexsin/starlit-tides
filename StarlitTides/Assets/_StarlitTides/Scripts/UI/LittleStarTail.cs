// LittleStarTail: the comet tail behind LittleStar: three soft waving ribbons, each inside the last,
// fading out along their length and at their edges. One small mesh, rebuilt while the star is on screen.

using UnityEngine;
using UnityEngine.UI;

namespace StarlitTides
{
    [RequireComponent(typeof(CanvasRenderer))]
    public class LittleStarTail : MaskableGraphic
    {
        const int Steps = 16;
        static readonly Color[] Cool = { new Color(0.29f, 0.66f, 1f), new Color(0.56f, 0.9f, 1f), new Color(1f, 0.95f, 0.75f) };
        static readonly Color[] Hot = { new Color(1f, 0.35f, 0.24f), new Color(1f, 0.6f, 0.42f), new Color(1f, 0.88f, 0.78f) };

        float radius = 40f, angle, length = 100f, time;
        bool hot;

        /// <summary>angle: the way the tail streams, in radians.</summary>
        public void Set(float r, float a, float l, bool isHot, float now)
        {
            radius = r; angle = a; hot = isHot; time = now;
            length = Mathf.Lerp(length, l, 0.2f);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Vector2 along = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), across = new Vector2(-along.y, along.x);
            Color[] colors = hot ? Hot : Cool;
            for (int layer = 0; layer < 3; layer++)
            {
                int first = vh.currentVertCount;
                float reach = length * (1f - layer * 0.2f);
                for (int i = 0; i <= Steps; i++)
                {
                    float u = i / (float)Steps;
                    float w = radius * (0.98f - layer * 0.26f) * Mathf.Pow(1f - u, 0.85f);
                    float sway = Mathf.Sin(u * 5f - time * 6f) * radius * 0.22f * u;
                    Vector2 mid = along * (u * reach) + across * sway;
                    Color c = colors[layer];
                    c.a = u < 0.55f ? Mathf.Lerp(0.95f, 0.55f, u / 0.55f) : Mathf.Lerp(0.55f, 0f, (u - 0.55f) / 0.45f);
                    Color clear = c; clear.a = 0f;
                    c *= color; clear *= color;
                    float soft = w + radius * 0.09f;
                    vh.AddVert(mid + across * soft, clear, Vector2.zero);
                    vh.AddVert(mid + across * w * 0.9f, c, Vector2.zero);
                    vh.AddVert(mid - across * w * 0.9f, c, Vector2.zero);
                    vh.AddVert(mid - across * soft, clear, Vector2.zero);
                    if (i == 0) continue;
                    int b = first + i * 4, a = b - 4;
                    for (int k = 0; k < 3; k++)
                    {
                        vh.AddTriangle(a + k, b + k, b + k + 1);
                        vh.AddTriangle(a + k, b + k + 1, a + k + 1);
                    }
                }
            }
        }
    }
}
