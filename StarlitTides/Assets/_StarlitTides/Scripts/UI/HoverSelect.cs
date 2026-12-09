// HoverSelect: selects its UI element when the mouse moves over it, so mouse and
// keyboard / gamepad share one highlight (the runtime-built harbour uses it).

using UnityEngine;
using UnityEngine.EventSystems;

namespace StarlitTides
{
    public class HoverSelect : MonoBehaviour, IPointerEnterHandler
    {
        public void OnPointerEnter(PointerEventData e)
        {
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != gameObject)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }
    }
}
