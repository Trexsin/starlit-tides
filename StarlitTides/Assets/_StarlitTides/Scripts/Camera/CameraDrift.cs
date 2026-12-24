// CameraDrift: slowly moves an intro camera so each shot feels alive
// (a gentle "dolly" move). It only moves while the intro is playing.
//
// Each shot drifts from its own start time on the Timeline (startTime), not from
// the start of the intro; otherwise late shots would already have drifted far
// (into the waves, for the last one) by the time they go live.
// When the intro ends it coasts to a stop: the picture is still gliding from the last shot to the boat.

using UnityEngine;

namespace StarlitTides
{
    public class CameraDrift : MonoBehaviour
    {
        [Tooltip("Metres per second, in world space.")]
        public Vector3 velocity = new Vector3(0f, 0f, 2f);
        [Tooltip("Degrees per second to turn left/right.")]
        public float turnSpeed = 0f;
        [Tooltip("Seconds into the intro Timeline when this shot starts. The drift begins here.")]
        public float startTime = 0f;

        Vector3 startPosition;
        Quaternion startRotation;
        bool wasPlaying;
        float coast;            // 1 when the intro ends, easing to 0
        const float CoastTime = 0.7f;

        void Awake()
        {
            startPosition = transform.position;
            startRotation = transform.rotation;
        }

        void Update()
        {
            IntroCinematic intro = IntroCinematic.Instance;
            bool playing = intro != null && intro.IsPlaying;

            // Each time the intro starts, go back to the starting spot.
            if (playing && !wasPlaying) transform.SetPositionAndRotation(startPosition, startRotation);
            if (!playing && wasPlaying) coast = 1f;
            wasPlaying = playing;
            if (!playing)
            {
                if (coast <= 0f) return;
                coast = Mathf.MoveTowards(coast, 0f, Time.deltaTime / CoastTime);
                transform.position += velocity * (coast * coast * Time.deltaTime);
                return;
            }

            // Time since this shot began (0 until it begins), from the Timeline clock.
            float timelineTime = intro.director != null ? (float)intro.director.time : 0f;
            float elapsed = Mathf.Max(0f, timelineTime - startTime);
            transform.SetPositionAndRotation(startPosition + velocity * elapsed,
                                             Quaternion.Euler(0f, turnSpeed * elapsed, 0f) * startRotation);
        }
    }
}
