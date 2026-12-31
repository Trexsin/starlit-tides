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
//
// A tall ship's sails would stand in front of the sea it is about to sail through. For those the
// view climbs over the ship (up to TallOffset) and looks down more steeply, as far as that ship
// needs (BoatModel.SightHeight). It comes closer as it climbs, so the ship stays about as large on
// the screen as from the usual view: a great ship must look great. That is why it stops at
// TallOffset; higher or further back would show a little more water and a small ship.
// Under a zone title it comes part of the way down again, or there would be no sky for the title.

using Unity.Cinemachine;
using UnityEngine;

namespace StarlitTides
{
    [RequireComponent(typeof(CinemachineCamera))]
    public class CameraAspectFit : MonoBehaviour
    {
        [Header("Framing")]
        [Tooltip("Where the camera sits from the camera anchor (CinemachineFollow, world space).")]
        public Vector3 followOffset = LowOffset;
        [Tooltip("Where the camera looks, from the camera anchor (its LookAt target's local position).")]
        public Vector3 lookAhead = new Vector3(0f, 0.5f, 11.4f);
        [Tooltip("Vertical FOV on a 16:9 screen before the speed boost. The horizontal FOV this gives is kept on every screen.")]
        public float sailVerticalFov = 53f;
        public float minVerticalFov = 49f;
        public float maxVerticalFov = 62f;

        [Header("Dash kick")]
        public float dashFovKick = 4f;
        public float kickSharpness = 10f;

        /// <summary>Where the camera sits for the tallest ships.</summary>
        public static readonly Vector3 TallOffset = new Vector3(0f, 12f, -11f);
        /// <summary>Where it sits for every other boat.</summary>
        public static readonly Vector3 LowOffset = new Vector3(0f, 10.5f, -13f);
        const float TallLookAhead = 7f, TallFov = 4f;   // looking this far ahead there, through a lens this much wider
        const float TitleShare = 0.4f;                       // how much of the climb is left under a zone title

        /// <summary>The camera's offset from its anchor as it is now, for this boat.</summary>
        public static Vector3 SailOffset { get { return Instance != null ? Instance.OffsetAt(Instance.climb) : LowOffset; } }
        /// <summary>The way the sailing view looks now.</summary>
        public static Vector3 SailForward { get { return Instance != null ? Instance.LookAt(Instance.climb) - Instance.OffsetAt(Instance.climb) : new Vector3(0f, -10f, 24.4f); } }
        static CameraAspectFit Instance;

        // The zone title's view: this much wider, looking this much higher (at lookAhead).
        const float TitleFov = 19f, TitleLift = 4.1f, TitleView = 66f;

        // How much wider the title's view is: up to about 66 degrees, less on a squarer screen (it has the sky already).
        float TitleWiden(float aspect, float at) { return Mathf.Clamp(TitleView - SailFov(aspect, at), 8f, TitleFov); }
        // The look target goes up until the view is tilted as it is for a low boat.
        float TitleRaise(float aspect, float at)
        {
            Vector3 low = LookAt(0f) - OffsetAt(0f), now = LookAt(at) - OffsetAt(at);
            float lift = TitleLift * TitleWiden(aspect, 0f) / TitleFov;
            return (low.y + lift) / low.z * now.z - now.y;
        }

        CinemachineCamera cam;
        CinemachineFollow follow;
        float kick;
        float titleView, titleSpeed;   // 0 = sailing view, 1 = opened up for the zone title
        float climb, climbSpeed;       // 0 = the usual view, 1 = the tallest ships'

        Vector3 OffsetAt(float at) { return Vector3.Lerp(followOffset, TallOffset, at); }
        Vector3 LookAt(float at) { return new Vector3(lookAhead.x, lookAhead.y, Mathf.Lerp(lookAhead.z, TallLookAhead, at)); }

        /// <summary>How far this boat needs the view to climb.</summary>
        float Needed { get { return Mathf.InverseLerp(followOffset.y, TallOffset.y, BoatModel.SightHeight); } }

        // The slowest sailing view's vertical FOV on this screen (no dash or speed boost).
        float SailFov(float aspect, float at)
        {
            float wider = TallFov * at;
            float halfH = Mathf.Atan(Mathf.Tan((sailVerticalFov + wider) * 0.5f * Mathf.Deg2Rad) * (16f / 9f));
            return Mathf.Clamp(2f * Mathf.Atan(Mathf.Tan(halfH) / aspect) * Mathf.Rad2Deg, minVerticalFov + wider, maxVerticalFov + wider);
        }

        /// <summary>
        /// The top of the screen in the title's view, as a slope (rise over distance) from the
        /// eye: what a zone title has to stay under. "inset" is the share of the half height kept clear.
        /// </summary>
        public float TitleTopSlope(float aspect, float inset)
        {
            float at = Needed * TitleShare;
            float half = (SailFov(aspect, at) + TitleWiden(aspect, at)) * 0.5f * Mathf.Deg2Rad;
            Vector3 look = LookAt(at) - OffsetAt(at) + Vector3.up * TitleRaise(aspect, at);
            float down = Mathf.Atan2(-look.y, look.z);
            return Mathf.Tan(Mathf.Atan(Mathf.Tan(half) * (1f - inset)) - down);
        }

        void Awake()
        {
            Instance = this;
            cam = GetComponent<CinemachineCamera>();
            follow = GetComponent<CinemachineFollow>();
            climb = Needed;
            ApplyFraming();
            if (GetComponent<OrbitCamera>() == null) gameObject.AddComponent<OrbitCamera>();   // look around the ship
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        // How many degrees more the view must look down to keep the boat's stern (or tail) this share
        // of the screen above the bottom edge. Mostly none; wide, low screens (phones) and long tails need some.
        const float SternRoom = 0.045f, MostLower = 7f;
        float Lower(float lens, float raise)
        {
            Vector3 eye = OffsetAt(climb), look = LookAt(climb) + Vector3.up * raise - eye, stern = BoatModel.SternPoint - eye;
            float room = Mathf.Atan(Mathf.Tan(lens * 0.5f * Mathf.Deg2Rad) * (1f - 2f * SternRoom)) * Mathf.Rad2Deg;
            float now = Mathf.Atan2(-look.y, look.z) * Mathf.Rad2Deg;
            return Mathf.Clamp(Mathf.Atan2(-stern.y, stern.z) * Mathf.Rad2Deg - room - now, 0f, MostLower);
        }

        // "raise": the look target's lift for a zone title. "lower": degrees further down than that.
        void ApplyFraming(float raise = 0f, float lower = 0f)
        {
            if (follow != null) follow.FollowOffset = OffsetAt(climb);
            if (cam != null && cam.LookAt != null && cam.Follow != null && cam.LookAt.parent == cam.Follow)
            {
                Vector3 eye = OffsetAt(climb), look = LookAt(climb) + Vector3.up * raise - eye;
                look.y = -Mathf.Tan(Mathf.Atan2(-look.y, look.z) + lower * Mathf.Deg2Rad) * look.z;
                cam.LookAt.localPosition = eye + look;
            }
        }

        void LateUpdate()
        {
            Camera main = Camera.main;
            float aspect = main != null ? main.aspect : 16f / 9f;
            if (aspect <= 0.01f) aspect = 16f / 9f;

            float open = ZoneTitleCard.WantsRoom ? 1f : 0f;
            if (Time.deltaTime > 0f && titleView != open)
            {
                titleView = Mathf.SmoothDamp(titleView, open, ref titleSpeed, 0.8f);
                if (Mathf.Abs(titleView - open) < 0.001f) { titleView = open; titleSpeed = 0f; }
            }

            float want = Needed;
            GameState state = GameManager.Instance != null ? GameManager.Instance.State : GameState.Playing;
            if (state == GameState.Menu || state == GameState.Intro) { climb = want * TitleShare; climbSpeed = 0f; }   // nobody sees this view yet; a voyage opens with a zone title
            else if (Time.deltaTime > 0f) climb = Mathf.SmoothDamp(climb, want * Mathf.Lerp(1f, TitleShare, open), ref climbSpeed, 0.8f);

            float raise = TitleRaise(aspect, climb) * titleView;
            float vertical = SailFov(aspect, climb) + TitleWiden(aspect, climb) * titleView;
            // Sailing, the view tips down for the stern, so the boat stays as large. Under a zone title the
            // sky has to stay as well: there the lens opens at the bottom only.
            float lower = Lower(vertical, raise);
            ApplyFraming(raise, lower * (1f - 0.5f * titleView));
            vertical += lower * titleView;

            BoatController boat = BoatController.Instance;
            float targetKick = boat != null && boat.IsDashing ? dashFovKick : 0f;
            kick = Mathf.Lerp(kick, targetKick, 1f - Mathf.Exp(-kickSharpness * Time.deltaTime));

            // (With SpeedFx in the scene, the dash punch comes from its Kick instead.)
            float speed = 0f;
            if (SpeedFx.Instance != null) { speed = SpeedFx.Instance.FovBoost; kick = 0f; }

            LensSettings lens = cam.Lens;
            lens.FieldOfView = Mathf.Min(vertical + kick + speed, maxVerticalFov + 10f + TallFov * climb + lower * titleView);
            cam.Lens = lens;
        }
    }
}
