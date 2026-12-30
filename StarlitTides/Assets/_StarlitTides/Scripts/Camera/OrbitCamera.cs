// OrbitCamera: look around the ship while sailing.
//
//   Mouse       hold any button and drag
//   Touchpad    click and drag, or slide two fingers
//   Phone       swipe on the right half of the screen (TouchControls sends the swipe here)
//
// The view turns all the way round the ship and tilts from just over the water to high above.
// Let go and after a moment it glides back to the sailing view, so the sea ahead is never lost
// for long and left stays left. Settings > "Look around" switches it off.
//
// It is a Cinemachine extension on the gameplay camera: it takes the finished sailing view and
// turns it, rigidly, about the ship. With no turn it changes nothing at all, so the framing, the
// speed and dash zoom, the zone title's view and the way in and out of the films stay as they
// are. Films and photo mode use cameras of their own. CameraAspectFit adds it.

using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarlitTides
{
    [DefaultExecutionOrder(105)]   // after the boat and CameraAnchor (100), before the Cinemachine brain's LateUpdate
    public class OrbitCamera : CinemachineExtension
    {
        public static OrbitCamera Instance { get; private set; }

        const float DegreesPerScreen = 210f;     // dragging the height of the screen turns this far
        const float DegreesPerScroll = 5f, MaxScrollStep = 14f;
        const float LowestView = 9f, HighestView = 72f;   // degrees above the ship
        const float Close = 0.74f;               // turned away, the camera comes in to this share of its distance
        const float LookDown = 4f;               // degrees: turned away, the ship moves up from the bottom edge toward the middle
        const float ReturnAfter = 1.6f;          // seconds after letting go
        const float FollowTime = 0.07f, ReturnTime = 0.55f, FilmReturnTime = 0.25f;
        const float Clearance = 1.3f;            // metres kept over the waves

        /// <summary>0 = the sailing view, 1 = turned well away from it.</summary>
        public float Away { get; private set; }
        /// <summary>Degrees round the ship (-180..180) and up from the sailing view.</summary>
        public float Yaw { get { return yaw; } }
        public float Tilt { get { return tilt; } }
        /// <summary>0..1: how much of the sea behind the ship is in view (things drifting off there are kept a little longer).</summary>
        public static float LookingBack
        {
            get { return Instance == null || Instance.yaw == 0f ? 0f : Mathf.InverseLerp(40f, 80f, Mathf.Abs(Mathf.DeltaAngle(0f, Instance.yaw))); }
        }

        CameraAspectFit fit;
        float yaw, tilt, yawTo, tiltTo, yawSpeed, tiltSpeed;
        float idle, lift;
        Vector3 ship, eye;
        bool dragging;
        Vector2 swipe;
        bool swiped;
        readonly List<RaycastResult> hits = new List<RaycastResult>();

        /// <summary>The setting is on.</summary>
        public static bool Enabled { get { return SettingsManager.Instance == null || SettingsManager.Instance.LookAround; } }

        /// <summary>A finger's movement on the screen, in pixels (TouchControls). Call it every frame the finger is down.</summary>
        public static void Swipe(Vector2 pixels)
        {
            if (Instance == null) return;
            Instance.swipe += pixels;
            Instance.swiped = true;
        }

        protected override void Awake()
        {
            base.Awake();
            Instance = this;
            fit = GetComponent<CameraAspectFit>();
        }

        protected override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        void Update()
        {
            GameManager game = GameManager.Instance;
            BoatController boat = BoatController.Instance;
            Vector2 finger = swipe;
            bool touching = swiped;
            swipe = Vector2.zero;
            swiped = false;
            if (game == null || boat == null || game.State == GameState.Menu || game.State == GameState.Intro) { Straighten(); return; }

            // Paused, picking a card, taking a photo: the view waits where it is.
            if (game.State == GameState.Paused || game.State == GameState.LevelUp || PhotoMode.IsActive) { dragging = false; return; }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            bool free = game.State == GameState.Playing && !BossCinematic.Playing && Enabled &&
                        StarlitInput.Instance != null && StarlitInput.Instance.gameplayEnabled;
            float time = FollowTime;
            if (free)
            {
                bool held = touching;
                Vector2 turn = finger * (DegreesPerScreen / Mathf.Max(1, Screen.height));
                held |= ReadMouse(ref turn);
                if (held)
                {
                    idle = 0f;
                    yawTo += turn.x;
                    tiltTo -= turn.y;   // pull down: the view climbs
                }
                else idle += dt;
            }
            else { dragging = false; idle = ReturnAfter; time = FilmReturnTime; }

            if (idle >= ReturnAfter)
            {
                if (free) time = ReturnTime;
                // Home the short way round, however many turns were made.
                float turns = Mathf.Round(yawTo / 360f) * 360f;
                yaw -= turns;
                yawTo = tiltTo = 0f;
            }

            float sailing = Elevation;
            tiltTo = Mathf.Clamp(tiltTo, LowestView - sailing, HighestView - sailing);
            yaw = Mathf.SmoothDamp(yaw, yawTo, ref yawSpeed, time, Mathf.Infinity, dt);
            tilt = Mathf.SmoothDamp(tilt, tiltTo, ref tiltSpeed, time, Mathf.Infinity, dt);
            if (idle >= ReturnAfter && Mathf.Abs(yaw) < 0.02f && Mathf.Abs(tilt) < 0.02f) { Straighten(); return; }

            // (a full turn is back where it started, so measure the turn itself, not the turns made)
            float round = Mathf.Abs(Mathf.DeltaAngle(0f, yaw));
            Away = Mathf.SmoothStep(0f, 1f, Mathf.Max(round / 50f, Mathf.Abs(tilt) / 25f));

            Vector3 at = boat.transform.position;
            ship = Away < 0.001f ? at : Vector3.Lerp(ship, at, 1f - Mathf.Exp(-9f * Time.deltaTime));

            // Over the crests, also in a storm.
            float want = 0f;
            OceanController sea = OceanController.Instance;
            if (sea != null && Away > 0.001f) want = Mathf.Max(0f, sea.GetWaterHeight(eye) + Clearance - eye.y);
            lift = Mathf.Lerp(lift, want, 1f - Mathf.Exp(-(want > lift ? 12f : 2.5f) * dt));
        }

        // The sailing view's height over the ship, in degrees.
        float Elevation
        {
            get
            {
                Vector3 o = Offset;
                return Mathf.Atan2(o.y, -o.z) * Mathf.Rad2Deg;
            }
        }

        Vector3 Offset { get { return fit != null ? fit.followOffset : new Vector3(0f, 10.5f, -13f); } }

        void Straighten()
        {
            yaw = tilt = yawTo = tiltTo = yawSpeed = tiltSpeed = lift = 0f;
            Away = 0f;
            idle = ReturnAfter;
            dragging = false;
            if (BoatController.Instance != null) ship = BoatController.Instance.transform.position;
        }

        // Adds the mouse's or touchpad's turn (degrees). True while it is in use.
        bool ReadMouse(ref Vector2 turn)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) { dragging = false; return false; }

            bool down = mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed;
            bool began = mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame;
            if (!down) dragging = false;
            else if (began && !dragging) dragging = !OverButton(mouse.position.ReadValue());
            else if (dragging) turn += mouse.delta.ReadValue() * (DegreesPerScreen / Mathf.Max(1, Screen.height));

            // Two fingers move the picture the way they move a page (the same signs as Unity's own scroll views).
            Vector2 scroll = mouse.scroll.ReadValue();
            bool scrolling = scroll.sqrMagnitude > 1e-6f;
            if (scrolling) turn += Vector2.ClampMagnitude(new Vector2(scroll.x, -scroll.y) * DegreesPerScroll, MaxScrollStep);
            return dragging || scrolling;
        }

        // A press on a button belongs to the button.
        bool OverButton(Vector2 at)
        {
            EventSystem events = EventSystem.current;
            if (events == null) return false;
            hits.Clear();
            events.RaycastAll(new PointerEventData(events) { position = at }, hits);
            return hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Selectable>() != null;
        }

        protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
        {
            if (stage != CinemachineCore.Stage.Finalize) return;
            Vector3 from = state.GetCorrectedPosition();
            eye = from;
            if (yaw == 0f && tilt == 0f) return;

            // The sailing view hangs on a point that trails the ship; turned away, on the ship itself.
            Vector3 offset = Offset;
            Vector3 centre = from - offset;
            centre = Vector3.Lerp(centre, new Vector3(ship.x, centre.y, ship.z), Away);

            Quaternion around = Quaternion.Euler(0f, yaw, 0f);
            Quaternion turn = Quaternion.AngleAxis(tilt, around * Vector3.right) * around;
            eye = centre + turn * offset * Mathf.Lerp(1f, Close, Away);
            Vector3 to = eye + Vector3.up * lift;

            // As corrections: the camera's own damping never sees them.
            Quaternion look = state.GetCorrectedOrientation() * Quaternion.Euler(LookDown * Away, 0f, 0f);
            state.PositionCorrection += to - from;
            state.OrientationCorrection = Quaternion.Inverse(state.RawOrientation) * (turn * look);
        }
    }
}
