// SafeArea: keeps a canvas's corner-pinned HUD out of a phone's notch, Dynamic Island and
// home-indicator strip (Screen.safeArea).
//
// Put it on a screen-space canvas. It makes one "Safe Area" child sized to the safe area and
// moves the canvas's other children into it, also ones added later (XpHud and VoyageHud build
// into the HUD after it starts). Children stretched over the whole screen (dim layers,
// flashes) stay full-screen. TouchControls adds it to the HUD and its own canvas on phones.

using UnityEngine;

namespace StarlitTides
{
    [RequireComponent(typeof(RectTransform))]
    public class SafeArea : MonoBehaviour
    {
        RectTransform area;
        Rect lastSafe;
        Vector2Int lastSize;
        int lastChildCount = -1;

        public static void On(Canvas canvas)
        {
            if (canvas != null && canvas.GetComponent<SafeArea>() == null) canvas.gameObject.AddComponent<SafeArea>();
        }

        void LateUpdate()
        {
            if (area == null)
            {
                GameObject go = new GameObject("Safe Area", typeof(RectTransform));
                area = (RectTransform)go.transform;
                area.SetParent(transform, false);
                area.pivot = new Vector2(0.5f, 0.5f);
                area.offsetMin = area.offsetMax = Vector2.zero;
            }

            Rect safe = Screen.safeArea;
            Vector2Int size = new Vector2Int(Screen.width, Screen.height);
            if (safe != lastSafe || size != lastSize)
            {
                lastSafe = safe;
                lastSize = size;
                if (size.x > 0 && size.y > 0)
                {
                    area.anchorMin = new Vector2(safe.xMin / size.x, safe.yMin / size.y);
                    area.anchorMax = new Vector2(safe.xMax / size.x, safe.yMax / size.y);
                }
            }

            if (transform.childCount == lastChildCount) return;
            var move = new System.Collections.Generic.List<RectTransform>();
            for (int i = 0; i < transform.childCount; i++)
            {
                RectTransform child = transform.GetChild(i) as RectTransform;
                if (child == null || child == area) continue;
                if (child.anchorMin == Vector2.zero && child.anchorMax == Vector2.one) continue;   // full-screen layer
                move.Add(child);
            }
            // The first time, the area takes the place of the first child it gathers, so layers
            // drawn under or over the HUD keep their order; later children go on top, as added.
            if (lastChildCount < 0 && move.Count > 0) area.SetSiblingIndex(move[0].GetSiblingIndex());
            foreach (RectTransform child in move)
            {
                child.SetParent(area, false);
                child.SetAsLastSibling();
            }
            lastChildCount = transform.childCount;
        }
    }
}
