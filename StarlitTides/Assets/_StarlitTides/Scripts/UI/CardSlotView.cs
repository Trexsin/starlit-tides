// CardSlotView: one card on the level-up screen.
//
// Remembers whether the mouse is over it or the keyboard / gamepad has it
// selected (CardPickView draws the highlight). Hovering also selects it, so
// mouse and keyboard never disagree about which card is lit.

using UnityEngine;
using UnityEngine.EventSystems;

namespace StarlitTides
{
    public class CardSlotView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        public bool Hovered { get; private set; }
        public bool Selected { get; private set; }
        public bool Highlighted { get { return Hovered || Selected; } }

        void OnEnable()
        {
            Hovered = false;
            Selected = false;
        }

        public void OnPointerEnter(PointerEventData e)
        {
            Hovered = true;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public void OnPointerExit(PointerEventData e) { Hovered = false; }
        public void OnSelect(BaseEventData e) { Selected = true; }
        public void OnDeselect(BaseEventData e) { Selected = false; }
    }
}
