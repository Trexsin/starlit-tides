// FaceCamera: keeps a flat quad turned toward the camera (a "billboard").
// Used for the soft glow halos around the orbs and the boat's candle.

using UnityEngine;

namespace StarlitTides
{
    public class FaceCamera : MonoBehaviour
    {
        // Looked up once a frame for all of them (a few hundred glows can be out at once).
        static Transform view;
        static int viewFrame = -1;

        void LateUpdate()
        {
            if (viewFrame != Time.frameCount)
            {
                viewFrame = Time.frameCount;
                Camera cam = Camera.main;
                view = cam != null ? cam.transform : null;
            }
            if (view != null) transform.rotation = view.rotation;
        }
    }
}
