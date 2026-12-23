// DenEyes: an octopus head at home (in a den, in an argonaut's shell) that turns to watch the boat
// go by and blinks now and then. The head is built by OctopusKit.BuildHead and stays still otherwise.

using UnityEngine;

namespace StarlitTides
{
    public class DenEyes : MonoBehaviour
    {
        public Transform head;
        public Renderer[] renderers = new Renderer[0];
        [Range(0.05f, 1f)] public float pupil = 0.2f;
        [Tooltip("How far (degrees) the head turns from its rest to follow the boat.")]
        public float maxTurn = 28f;

        Quaternion rest;
        bool hasRest;
        MaterialPropertyBlock block;
        float nextBlink, blinkStart = -1f;
        static readonly int LidId = Shader.PropertyToID("_EyeLid"), PupilId = Shader.PropertyToID("_Pupil");

        void OnEnable()
        {
            if (head != null && !hasRest) { rest = head.localRotation; hasRest = true; }
            nextBlink = Time.time + Random.Range(1f, 4f);
            blinkStart = -1f;
        }

        void LateUpdate()
        {
            BoatController boat = BoatController.Instance;
            if (head != null && hasRest && boat != null && head.parent != null)
            {
                Vector3 to = boat.transform.position + Vector3.up * 0.6f - head.position;
                if (to.sqrMagnitude > 0.01f)
                {
                    Quaternion restWorld = head.parent.rotation * rest;
                    Vector3 fwd = restWorld * Vector3.forward;
                    Vector3 look = Vector3.RotateTowards(fwd, to.normalized, maxTurn * Mathf.Deg2Rad, 0f);
                    Quaternion want = Quaternion.FromToRotation(fwd, look) * restWorld;
                    head.rotation = Quaternion.Slerp(head.rotation, want, Time.deltaTime * 3f);
                }
            }

            float lid = 0f;
            if (blinkStart < 0f && Time.time > nextBlink) blinkStart = Time.time;
            if (blinkStart >= 0f)
            {
                float k = (Time.time - blinkStart) / 0.22f;
                if (k >= 1f) { blinkStart = -1f; nextBlink = Time.time + Random.Range(2f, 6f); }
                else lid = Mathf.Sin(k * Mathf.PI);
            }
            if (block == null) block = new MaterialPropertyBlock();
            foreach (Renderer r in renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetFloat(LidId, lid);
                block.SetFloat(PupilId, pupil);
                r.SetPropertyBlock(block);
            }
        }
    }
}
