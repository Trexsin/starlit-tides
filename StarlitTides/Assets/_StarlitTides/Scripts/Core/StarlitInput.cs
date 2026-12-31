// StarlitInput: reads the keyboard and gamepad using the new Input System.
//
// The input actions are made in code, so there is no .inputactions file to set up.
//   Move    = WASD, arrow keys, left stick, d-pad
//   Dash    = Space, gamepad A / Cross
//   Ability = Q E F C V (or 1-5), gamepad X, B, RB, LB, RT: one for each active ability held
//   Pause   = Esc, gamepad Start
//   Skills  = Tab, gamepad right stick pressed in (the list of skills held)
//   Restart = R, gamepad Y / Triangle
//   Photo   = P, gamepad Select (used later for Photo Mode)
//   Skip    = Space, Enter or Esc, gamepad A or Start (skips the intro)
// On phones TouchControls adds an on-screen stick, a dash tap, ability buttons and a pause button.
// Other scripts just read StarlitInput.Instance.Move, .DashPressed and so on.

using UnityEngine;
using UnityEngine.InputSystem;

namespace StarlitTides
{
    // Run before other scripts so they all see this frame's input.
    [DefaultExecutionOrder(-100)]
    public class StarlitInput : MonoBehaviour
    {
        public static StarlitInput Instance { get; private set; }

        // Turned off during menus, cutscenes and game over.
        public bool gameplayEnabled = true;

        // Set by the UI while the player types in a text box (e.g. their name),
        // so typing "r" or "p" doesn't restart the game or open photo mode.
        public static bool TextFieldFocused;

        InputAction moveAction;
        InputAction dashAction;
        InputAction pauseAction;
        InputAction restartAction;
        InputAction photoAction;
        InputAction skipAction;
        InputAction skillsAction;

        /// <summary>How many active abilities can have a key (every ability slot there can be).</summary>
        public const int AbilityKeys = 5;
        /// <summary>The key after them, for a boat skin's own ability (SkinForms).</summary>
        public const int PowerKey = AbilityKeys;
        const int AllKeys = AbilityKeys + 1;
        static readonly string[] abilityKeyNames = { "q", "e", "f", "c", "v", "x" };
        static readonly string[] abilityPadNames = { "buttonWest", "buttonEast", "rightShoulder", "leftShoulder", "rightTrigger", "leftTrigger" };
        readonly InputAction[] abilityActions = new InputAction[AllKeys];

        /// <summary>The player's last input came from a gamepad, so key hints name its buttons.</summary>
        public static bool UsingGamepad { get; private set; }

        // Steering direction. x = left/right, y = forward/back. Length is at most 1.
        public Vector2 Move
        {
            get
            {
                if (!gameplayEnabled) return Vector2.zero;
                return Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>() + TouchControls.Move, 1f);
            }
        }

        public bool DashPressed { get { return gameplayEnabled && (dashAction.WasPressedThisFrame() || TouchControls.DashFrame == Time.frameCount); } }
        /// <summary>The key of the active ability in this place (0 = Q) went down.</summary>
        public bool AbilityPressed(int key)
        {
            return gameplayEnabled && key >= 0 && key < AllKeys &&
                   (abilityActions[key].WasPressedThisFrame() || TouchControls.AbilityFrame[key] == Time.frameCount);
        }
        public bool PausePressed { get { return pauseAction.WasPressedThisFrame() || TouchControls.PauseFrame == Time.frameCount; } }
        public bool SkillsPressed { get { return !TextFieldFocused && (skillsAction.WasPressedThisFrame() || TouchControls.SkillsFrame == Time.frameCount); } }
        public bool RestartPressed { get { return !TextFieldFocused && restartAction.WasPressedThisFrame(); } }
        public bool PhotoModePressed { get { return !TextFieldFocused && photoAction.WasPressedThisFrame(); } }
        public bool SkipPressed { get { return skipAction.WasPressedThisFrame() || TouchControls.TapFrame == Time.frameCount; } }

        /// <summary>What is printed on an ability's key: "Q", or the gamepad's own name for its button. Empty on phones.</summary>
        public static string AbilityKeyName(int key)
        {
            if (key < 0 || key >= AllKeys || Application.isMobilePlatform) return "";
            if (UsingGamepad && Gamepad.current != null) return NameOf(Gamepad.current, abilityPadNames[key]);
            return Keyboard.current != null ? NameOf(Keyboard.current, abilityKeyNames[key]) : abilityKeyNames[key].ToUpperInvariant();
        }

        public static string DashKeyName
        {
            get { return UsingGamepad && Gamepad.current != null ? NameOf(Gamepad.current, "buttonSouth") : "SPACE"; }
        }

        public static string SkillsKeyName
        {
            get { return UsingGamepad && Gamepad.current != null ? NameOf(Gamepad.current, "rightStickButton") : "TAB"; }
        }

        // The short name if there is one ("RB"), in this keyboard layout's own letters.
        static string NameOf(InputDevice device, string control)
        {
            InputControl c = device.TryGetChildControl(control);
            if (c == null) return "";
            return (string.IsNullOrEmpty(c.shortDisplayName) ? c.displayName : c.shortDisplayName).ToUpperInvariant();
        }

        void Update()
        {
            NoteDevice(moveAction);
            NoteDevice(dashAction);
            foreach (InputAction a in abilityActions) NoteDevice(a);
        }

        static void NoteDevice(InputAction action)
        {
            InputControl c = action != null ? action.activeControl : null;
            if (c != null) UsingGamepad = c.device is Gamepad;
        }

        void Awake()
        {
            // Only one input reader in the scene.
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            moveAction = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            moveAction.AddBinding("<Gamepad>/leftStick");
            moveAction.AddBinding("<Gamepad>/dpad");

            dashAction = new InputAction("Dash", InputActionType.Button, "<Keyboard>/space");
            dashAction.AddBinding("<Gamepad>/buttonSouth");

            for (int i = 0; i < AllKeys; i++)
            {
                abilityActions[i] = new InputAction("Ability " + (i + 1), InputActionType.Button, "<Keyboard>/" + abilityKeyNames[i]);
                abilityActions[i].AddBinding("<Keyboard>/" + (i + 1));
                abilityActions[i].AddBinding("<Gamepad>/" + abilityPadNames[i]);
            }

            pauseAction = new InputAction("Pause", InputActionType.Button, "<Keyboard>/escape");
            pauseAction.AddBinding("<Gamepad>/start");

            skillsAction = new InputAction("Skills", InputActionType.Button, "<Keyboard>/tab");
            skillsAction.AddBinding("<Gamepad>/rightStickPress");

            restartAction = new InputAction("Restart", InputActionType.Button, "<Keyboard>/r");
            restartAction.AddBinding("<Gamepad>/buttonNorth");

            photoAction = new InputAction("PhotoMode", InputActionType.Button, "<Keyboard>/p");
            photoAction.AddBinding("<Gamepad>/select");

            skipAction = new InputAction("Skip", InputActionType.Button, "<Keyboard>/space");
            skipAction.AddBinding("<Keyboard>/enter");
            skipAction.AddBinding("<Keyboard>/escape");
            skipAction.AddBinding("<Gamepad>/buttonSouth");
            skipAction.AddBinding("<Gamepad>/start");
        }

        void OnEnable()
        {
            if (moveAction == null) return;   // Awake destroyed a duplicate
            moveAction.Enable();
            dashAction.Enable();
            foreach (InputAction a in abilityActions) a.Enable();
            pauseAction.Enable();
            restartAction.Enable();
            photoAction.Enable();
            skipAction.Enable();
            skillsAction.Enable();
        }

        void OnDisable()
        {
            if (moveAction == null) return;
            moveAction.Disable();
            dashAction.Disable();
            foreach (InputAction a in abilityActions) a.Disable();
            pauseAction.Disable();
            restartAction.Disable();
            photoAction.Disable();
            skipAction.Disable();
            skillsAction.Disable();
        }

        void OnDestroy()
        {
            if (moveAction != null)
            {
                moveAction.Dispose();
                dashAction.Dispose();
                foreach (InputAction a in abilityActions) a.Dispose();
                pauseAction.Dispose();
                restartAction.Dispose();
                photoAction.Dispose();
                skipAction.Dispose();
                skillsAction.Dispose();
            }
            if (Instance == this) Instance = null;
        }
    }
}
