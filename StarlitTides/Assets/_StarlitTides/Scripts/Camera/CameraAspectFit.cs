// CameraAspectFit: keeps the gameplay camera's view the same width on any screen.
//
// Unity's field of view is vertical. On a wider screen (21:9) a fixed vertical
// FOV shows more empty sea at the sides. So we fix the *horizontal* FOV instead (the one a 16:9 screen
// gets from sailVerticalFov) and work out the vertical FOV from it:
//
//     vertical = 2 * atan( tan(horizontal / 2) / aspect )
//
// Taller screens (4:3, 16:10) get a slightly taller view, up to maxVerticalFov. Very wide ones
// (phones, 21:9) never go below minVerticalFov, or the boat would end up on the bottom edge.
// Dashing adds a small FOV kick, which reads as a burst of speed.
// The view also widens as the tide gets faster (SpeedFx.FovBoost).
//
// It also sets the sailing framing on Awake (code wins over the values saved in the
// scene): a raised chase view, 10.5 m up and 13 m behind the camera anchor, looking at
// a point 11.4 m ahead (about 22 deg down): over the top of the sails and wings, not through
// them. The boat sits about a fifth up from the bottom
// edge, big enough to read the skin and its dash, with its wake in view below; the
// sea ahead fills most of the picture so rocks and creatures spread out and are easy
// to judge; the horizon, moon and zone titles stay in view at the top.
//
// The raised view leaves little sky above the horizon, least of all on wide screens (phones,
// ~19.5:9, 21:9), which keep the horizontal FOV and so lose height. While a zone title stands
// there the view opens up (wider, tilted up a little) to make room for it, then eases back;
// the boat stays at about the same height on the screen meanwhile. Every screen does this, the
// squarer ones less.
// ZoneTitleCard.SailEye must match FollowOffset (anchor rest z 2 + offset).

using Unity.Cinemachine;
using UnityEngine;

namespace StarlitTides
{
    [RequireComponent(typeof(CinemachineCamera))]
    public class CameraAspectFit : MonoBehaviour
    {
        [Header("Framing")]
        [Tooltip("Where the camera sits from the camera anchor (CinemachineFollow, world space).")]
        public Vector3 followOffset = new Vector3(0f, 10.5f, -13f);
        [Tooltip("Where the camera looks, from the camera anchor (its LookAt target's local position).")]
        public Vector3 lookAhead = new Vector3(0f, 0.5f, 11.4f);
        [Tooltip("Vertical FOV on a 16:9 screen before the speed boost. The horizontal FOV this gives is kept on every screen.")]
        public float sailVerticalFov = 53f;
        public float minVerticalFov = 49f;
        public float maxVerticalFov = 62f;

        [Header("Dash kick")]
        public float dashFovKick = 4f;
        public float kickSharpness = 10f;

        // The zone title's view: this much wider, looking this much higher (at lookAhead).
        const float TitleFov = 19f, TitleLift = 4.1f, TitleView = 66f;

        // How much wider the title's view is: up to about 66 degrees, less on a squarer screen (it has the sky already).
        float TitleWiden(float aspect) { return Mathf.Clamp(TitleView - SailFov(aspect), 8f, TitleFov); }
        float TitleRaise(float aspect) { return TitleLift * TitleWiden(aspect) / TitleFov; }

        CinemachineCamera cam;
        float kick;
        float titleView, titleSpeed;   // 0 = sailing view, 1 = opened up for the zone title

        // The slowest sailing view's vertical FOV on this screen (no dash or speed boost).
        float SailFov(float aspect)
        {
            float halfH = Mathf.Atan(Mathf.Tan(sailVerticalFov * 0.5f * Mathf.Deg2Rad) * (16f / 9f));
            return Mathf.Clamp(2f * Mathf.Atan(Mathf.Tan(halfH) / aspect) * Mathf.Rad2Deg, minVerticalFov, maxVerticalFov);
        }

        /// <summary>
        /// The top of the screen in the title's view, as a slope (rise over distance) from the
        /// eye: what a zone title has to stay under. "inset" is the share of the half height kept clear.
        /// </summary>
        public float TitleTopSlope(float aspect, float inset)
        {
            float half = (SailFov(aspect) + TitleWiden(aspect)) * 0.5f * Mathf.Deg2Rad;
            float down = Mathf.Atan2(followOffset.y - lookAhead.y - TitleRaise(aspect), lookAhead.z - followOffset.z);
            return Mathf.Tan(Mathf.Atan(Mathf.Tan(half) * (1f - inset)) - down);
        }

        void Awake()
        {
            cam = GetComponent<CinemachineCamera>();
            ApplyFraming();
            if (GetComponent<OrbitCamera>() == null) gameObject.AddComponent<OrbitCamera>();   // look around the ship
        }

        public void ApplyFraming()
        {
            var follow = GetComponent<CinemachineFollow>();
            if (follow != null) follow.FollowOffset = followOffset;
            if (cam != null && cam.LookAt != null && cam.Follow != null && cam.LookAt.parent == cam.Follow)
                cam.LookAt.localPosition = lookAhead;
        }

        void LateUpdate()
        {
            Camera main = Camera.main;
            float aspect = main != null ? main.aspect : 16f / 9f;
            if (aspect <= 0.01f) aspect = 16f / 9f;

            float vertical = SailFov(aspect);

            float open = ZoneTitleCard.WantsRoom ? 1f : 0f;
            if (Time.deltaTime > 0f && titleView != open)
            {
                titleView = Mathf.SmoothDamp(titleView, open, ref titleSpeed, 0.8f);
                if (Mathf.Abs(titleView - open) < 0.001f) { titleView = open; titleSpeed = 0f; }
                if (cam.LookAt != null && cam.Follow != null && cam.LookAt.parent == cam.Follow)
                    cam.LookAt.localPosition = lookAhead + Vector3.up * (TitleRaise(aspect) * titleView);
            }
            vertical += TitleWiden(aspect) * titleView;

            BoatController boat = BoatController.Instance;
            float targetKick = boat != null && boat.IsDashing ? dashFovKick : 0f;
            kick = Mathf.Lerp(kick, targetKick, 1f - Mathf.Exp(-kickSharpness * Time.deltaTime));

            // (With SpeedFx in the scene, the dash punch comes from its Kick instead.)
            float speed = 0f;
            if (SpeedFx.Instance != null) { speed = SpeedFx.Instance.FovBoost; kick = 0f; }

            LensSettings lens = cam.Lens;
            lens.FieldOfView = Mathf.Min(vertical + kick + speed, maxVerticalFov + 10f);
            cam.Lens = lens;
        }
    }
}
