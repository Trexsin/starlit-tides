// StageTurn: the Shipyard's stage under the mouse or a finger. Dragging sideways turns the boat all the
// way round (BoatPreview.Turn); let go in the middle of a swipe and it turns on for a moment.

using UnityEngine;
using UnityEngine.EventSystems;

namespace StarlitTides
{
    public class StageTurn : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IDragHandler
    {
        const float Sweep = 300f;   // degrees for a drag from one side of the stage to the other

        public BoatPreview preview;
        Canvas canvas;
        int finger;
        bool held;

        void OnDisable() { Release(); }

        public void OnPointerDown(PointerEventData e)
        {
            if (held || e.button != PointerEventData.InputButton.Left) return;   // (one finger at a time)
            held = true;
            finger = e.pointerId;
            if (preview != null) preview.Held = true;
        }

        public void OnPointerUp(PointerEventData e) { if (held && e.pointerId == finger) Release(); }

        void Release()
        {
            held = false;
            if (preview != null) preview.Held = false;
        }

        public void OnInitializePotentialDrag(PointerEventData e) { e.useDragThreshold = false; }

        public void OnDrag(PointerEventData e)
        {
            if (!held || e.pointerId != finger || preview == null) return;
            if (canvas == null) canvas = GetComponentInParent<Canvas>();
            float width = ((RectTransform)transform).rect.width * canvas.scaleFactor;   // in pixels
            preview.Turn(-e.delta.x * Sweep / Mathf.Max(1f, width));   // (the near side follows the hand)
        }
    }
}
