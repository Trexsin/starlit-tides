// OrbitCamera: look around the ship while sailing.
//
//   Mouse, touchpad   just move it, no button: the pointer is put away while sailing
//   Phone             swipe on the right half of the screen (TouchControls sends the swipe here)
//
// Right turns the view to the right and up looks up, as in most games. The view goes all the way
// round the ship. From behind it looks down at the sea ahead; as it comes round it sinks to a
// calm height, moves in and looks at the ship itself, with the horizon always level and in view.
// Stop moving (or lift the finger) and about a second later the sailing view is back, so the sea
// ahead is never lost for long and left stays left. A knock on the mouse does nothing.
// Settings > "Look around" switches it off.
//
// It is a Cinemachine extension on the gameplay camera: it takes the finished sailing view and
// carries it round the ship. With no turn it changes nothing at all, so the framing, the
// speed and dash zoom, the zone title's view and the way in and out of the films stay as they
// are. Films and photo mode use cameras of their own. CameraAspectFit adds it.

using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StarlitTides
{
    [DefaultExecutionOrder(105)]   // after the boat and CameraAnchor (100), before the Cinemachine brain's LateUpdate
    public class OrbitCamera : CinemachineExtension
    {
        public static OrbitCamera Instance { get; private set; }

        const float TouchDegrees = 200f, MouseDegrees = 130f;   // moving the height of the screen turns this far
        const float TiltShare = 0.55f;           // up and down turns less than round
        const float WakeUp = 0.02f, WakeTime = 0.25f;   // the mouse has to move this share of the screen's height within this time
        const float MostAtOnce = 14f;            // degrees in one frame (a pointer that jumps)
        const float LowestView = 7f, HighestView = 68f;   // degrees above the ship
        const float SideView = 19f;              // the height it settles at beside and in front of the ship
        const float SideDistance = 12.5f;        // metres to the ship there
        const float ShipMiddle = 1.7f;           // metres over the water: what it looks at
        const float AimOver = 4f;                // degrees over that, so the ship sits a little under the middle
        const float MouseWait = 0.45f, TouchWait = 0.25f;   // seconds of rest before the view goes home
        const float HomeTime = 0.6f, HomeTimeBehind = 0.85f;   // the way home: from close by, from right behind
        const float FollowTime = 0.09f, FilmReturnTime = 0.25f;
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

        float yaw, tilt, yawTo, tiltTo, yawSpeed, tiltSpeed;
        float idle, lift;
        float gliding, yawFrom, tiltFrom;        // the glide home: seconds so far, and where it set out
        Vector3 ship, eye;
        Vector2 swipe;
        bool swiped;
        float wait = TouchWait;
        Vector2 nudge;                           // the mouse's first small movement, not yet a look
        float nudgeAge;
        bool pointerAway;                        // the pointer is hidden and held (while sailing with a mouse)
        int settle;                              // frames to skip after that: the pointer's jump is not a movement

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
        }

        protected override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            HoldPointer(false);
            base.OnDestroy();
        }

        void OnApplicationFocus(bool focus) { if (!focus) HoldPointer(false); }

        // While sailing with a mouse the pointer is put away, or it would run into the screen's edge
        // and wander over the picture. Every screen with buttons gets it back.
        void HoldPointer(bool hold)
        {
            if (hold == pointerAway && (!hold || Cursor.lockState == CursorLockMode.Locked)) return;
            if (hold != pointerAway) { settle = 3; nudge = Vector2.zero; }
            pointerAway = hold;
            Cursor.lockState = hold ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !hold;
        }

        void Update()
        {
            GameManager game = GameManager.Instance;
            BoatController boat = BoatController.Instance;
            Vector2 finger = swipe;
            bool touching = swiped;
            swipe = Vector2.zero;
            swiped = false;
            HoldPointer(game != null && game.State == GameState.Playing && Enabled && !PhotoMode.IsActive &&
                        !Application.isMobilePlatform && Mouse.current != null && Application.isFocused);
            if (game == null || boat == null || game.State == GameState.Menu || game.State == GameState.Intro) { Straighten(); return; }

            // Paused, picking a card, taking a photo: the view waits where it is.
            if (game.State == GameState.Paused || game.State == GameState.LevelUp || PhotoMode.IsActive) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            bool free = game.State == GameState.Playing && !BossCinematic.Playing && Enabled &&
                        StarlitInput.Instance != null && StarlitInput.Instance.gameplayEnabled;
            float time = FollowTime;
            if (free)
            {
                Vector2 turn = finger * (TouchDegrees / Mathf.Max(1, Screen.height));
                if (touching) wait = TouchWait;
                if (ReadMouse(dt, ref turn)) { touching = true; wait = MouseWait; }
                if (touching)
                {
                    idle = 0f;
                    if (gliding > 0f) { yawTo = yaw; tiltTo = tilt; }   // on its way home: turn on from here
                    turn = Vector2.ClampMagnitude(turn, MostAtOnce);
                    yawTo += turn.x;
                    tiltTo -= turn.y * TiltShare;   // up: the camera sinks and looks up
                }
                else idle += dt;
            }
            else { nudge = Vector2.zero; idle = wait; time = FilmReturnTime; }

            if (idle >= wait)
            {
                // Home the short way round, however many turns were made.
                float turns = Mathf.Round(yawTo / 360f) * 360f;
                yaw -= turns;
                yawTo = tiltTo = 0f;
            }
            bool home = free && idle >= wait;
            if (!home) gliding = 0f;
            else if (gliding == 0f) { yawFrom = yaw; tiltFrom = tilt; }

            float sailing = Elevation(yaw);
            tiltTo = Mathf.Clamp(tiltTo, LowestView - sailing, HighestView - sailing);
            if (home)
            {
                // A set time, only a little longer from far round, so the way back never drags on.
                gliding += dt / Mathf.Lerp(HomeTime, HomeTimeBehind, Mathf.InverseLerp(60f, 180f, Mathf.Abs(yawFrom)));
                float t = Mathf.Clamp01(gliding);
                float left = 1f - t * t * t * (t * (6f * t - 15f) + 10f);
                yaw = yawFrom * left;
                tilt = tiltFrom * left;
                yawSpeed = tiltSpeed = 0f;
            }
            else
            {
                yaw = Mathf.SmoothDamp(yaw, yawTo, ref yawSpeed, time, Mathf.Infinity, dt);
                tilt = Mathf.SmoothDamp(tilt, tiltTo, ref tiltSpeed, time, Mathf.Infinity, dt);
            }
            if (idle >= wait && Mathf.Abs(yaw) < 0.02f && Mathf.Abs(tilt) < 0.02f) { Straighten(); return; }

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

        // The view's height over the ship before the player tilts it, in degrees: the sailing view's
        // from behind, lower as it comes round.
        float Elevation(float at)
        {
            Vector3 o = CameraAspectFit.SailOffset;
            return Mathf.Lerp(Mathf.Atan2(o.y, -o.z) * Mathf.Rad2Deg, SideView, Round(at));
        }

        // 0 = behind the ship, 1 = beside it or further round.
        static float Round(float at) { return Mathf.SmoothStep(0f, 1f, Mathf.Abs(Mathf.DeltaAngle(0f, at)) / 75f); }

        void Straighten()
        {
            yaw = tilt = yawTo = tiltTo = yawSpeed = tiltSpeed = lift = gliding = 0f;
            Away = 0f;
            idle = wait;
            if (BoatController.Instance != null) ship = BoatController.Instance.transform.position;
        }

        // Adds the mouse's or touchpad's turn (degrees). True while it moves.
        bool ReadMouse(float dt, ref Vector2 turn)
        {
            if (!pointerAway) return false;
            Vector2 moved = Mouse.current.delta.ReadValue();
            if (settle > 0) { settle--; return false; }
            if (moved == Vector2.zero && nudge == Vector2.zero) return false;

            float screen = Mathf.Max(1, Screen.height);
            if (yaw == 0f && tilt == 0f && yawTo == 0f && tiltTo == 0f)
            {
                // Still the sailing view: a knock on the desk must not turn it.
                nudge += moved;
                nudgeAge += dt;
                if (nudge.magnitude < WakeUp * screen)
                {
                    if (nudgeAge > WakeTime) { nudge = Vector2.zero; nudgeAge = 0f; }
                    return false;
                }
                moved = Vector2.zero;
                yawTo = 0.01f * Mathf.Sign(nudge.x);   // awake
            }
            nudge = Vector2.zero;
            nudgeAge = 0f;
            turn += moved * (MouseDegrees / screen);
            return true;
        }

        protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
        {
            if (stage != CinemachineCore.Stage.Finalize) return;
            Vector3 from = state.GetCorrectedPosition();
            eye = from;
            if (yaw == 0f && tilt == 0f) return;

            // The sailing view hangs on a point that trails the ship; turned away, on the ship itself.
            Vector3 offset = CameraAspectFit.SailOffset;
            Vector3 centre = from - offset;
            centre = Vector3.Lerp(centre, new Vector3(ship.x, centre.y, ship.z), Away);

            float up = Mathf.Clamp(Elevation(yaw) + tilt, LowestView, HighestView);
            eye = centre + Quaternion.Euler(up, yaw, 0f) * Vector3.back * Mathf.Lerp(offset.magnitude, SideDistance, Away);

            // It looks ahead from behind, and at the ship once turned away: only ever round and
            // up or down, so the horizon stays level.
            Vector3 look = state.GetCorrectedOrientation().eulerAngles;
            Vector3 toShip = centre + Vector3.up * (ShipMiddle - lift) - eye;
            float down = Mathf.Atan2(-toShip.y, new Vector2(toShip.x, toShip.z).magnitude) * Mathf.Rad2Deg - AimOver;
            Quaternion to = Quaternion.Euler(Mathf.LerpAngle(look.x, down, Away), look.y + yaw, look.z);

            state.PositionCorrection += eye + Vector3.up * lift - from;
            state.OrientationCorrection = Quaternion.Inverse(state.RawOrientation) * to;
        }
    }
}
