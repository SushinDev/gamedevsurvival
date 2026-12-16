using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace StarterAssets
{
    /// <summary>
    /// Keeps track of whether the player last used the controller or the keyboard and mouse, and names the buttons to
    /// match. On screen prompts and menus read it, so they change as soon as the other one is touched.
    /// </summary>
    public static class InputMode
    {
        /// <summary>True while the controller was the last thing used.</summary>
        public static bool IsController { get; private set; }

        /// <summary>Fires when the player switches between the controller and the keyboard and mouse.</summary>
        public static event Action Changed;

        // a stick has to be pushed this far to count, so a worn one resting off centre doesn't take over
        private const float StickDeadZone = 0.4f;
        private const float MouseDeadZone = 2.0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsController = false;
            Changed = null;
            InputSystem.onAfterUpdate -= Check;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Listen()
        {
            InputSystem.onAfterUpdate -= Check;
            InputSystem.onAfterUpdate += Check;
        }

        private static void Check()
        {
            // only the updates the game reads, not the editor's own
            if (InputState.currentUpdateType == InputUpdateType.Editor) return;

            if (ControllerUsed()) Set(true);
            else if (KeyboardOrMouseUsed()) Set(false);
        }

        private static void Set(bool controller)
        {
            if (IsController == controller) return;
            IsController = controller;
            Changed?.Invoke();
        }

        private static bool ControllerUsed()
        {
            Gamepad pad = Gamepad.current;
            if (pad == null) return false;

            if (pad.leftStick.ReadValue().magnitude > StickDeadZone || pad.rightStick.ReadValue().magnitude > StickDeadZone) return true;

            foreach (InputControl control in pad.allControls)
            {
                if (control is ButtonControl button && !button.synthetic && button.wasPressedThisFrame) return true;
            }
            return false;
        }

        private static bool KeyboardOrMouseUsed()
        {
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true;

            Mouse mouse = Mouse.current;
            return mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame ||
                                     mouse.delta.ReadValue().magnitude > MouseDeadZone || Mathf.Abs(mouse.scroll.ReadValue().y) > 0.01f);
        }

        // -------------------------------------
        // Names

        /// <summary>
        /// What to call the button or key for one of the player's actions, for whatever is being used right now: "A" or
        /// "E", "RT" or "X". Fallback is used if the action has no binding.
        /// </summary>
        public static string Label(InputActionAsset actions, string actionName, string fallback)
        {
            InputAction action = actions != null ? actions.FindAction(actionName) : null;
            if (action == null) return fallback;

            string device = IsController ? "<Gamepad>" : "<Keyboard>";
            for (int i = 0; i < action.bindings.Count; i++)
            {
                string path = action.bindings[i].effectivePath;
                if (string.IsNullOrEmpty(path)) continue;
                if (!path.StartsWith(device) && (IsController || !path.StartsWith("<Mouse>"))) continue;
                return Name(path, action.GetBindingDisplayString(i, InputBinding.DisplayStringOptions.DontIncludeInteractions));
            }
            return fallback;
        }

        private static string Name(string path, string display)
        {
            string control = path.Substring(path.IndexOf('/') + 1);

            if (path.StartsWith("<Gamepad>"))
            {
                switch (control)
                {
                    case "buttonSouth": return "A";
                    case "buttonEast": return "B";
                    case "buttonWest": return "X";
                    case "buttonNorth": return "Y";
                    case "leftTrigger": return "LT";
                    case "rightTrigger": return "RT";
                    case "leftShoulder": return "LB";
                    case "rightShoulder": return "RB";
                    case "leftStick": return "Left Stick";
                    case "rightStick": return "Right Stick";
                    case "start": return "Start";
                    default: return display;
                }
            }

            switch (control)
            {
                case "leftButton": return "LMB";
                case "rightButton": return "RMB";
                case "ctrl": case "leftCtrl": case "rightCtrl": return "CTRL";
                case "leftShift": case "rightShift": return "SHIFT";
                case "space": return "SPACE";
                default: return string.IsNullOrEmpty(display) ? control.ToUpperInvariant() : display.ToUpperInvariant();
            }
        }
    }

    /// <summary>
    /// Turns the left stick and d-pad into single menu steps: one as it's pushed, then more if it's held there.
    /// Each menu keeps its own.
    /// </summary>
    public class MenuRepeat
    {
        private const float Threshold = 0.5f;
        private const float FirstDelay = 0.4f;
        private const float RepeatDelay = 0.14f;

        private Vector2Int _held;
        private float _next;

        /// <summary>The step to take this frame: one of up, down, left, right, or zero.</summary>
        public Vector2Int Read()
        {
            Gamepad pad = Gamepad.current;
            Vector2 push = Vector2.zero;
            if (pad != null)
            {
                push = pad.dpad.ReadValue();
                if (push.magnitude < Threshold) push = pad.leftStick.ReadValue();
            }

            Vector2Int direction = Vector2Int.zero;
            if (push.magnitude >= Threshold)
            {
                direction = Mathf.Abs(push.x) > Mathf.Abs(push.y)
                    ? new Vector2Int(push.x > 0.0f ? 1 : -1, 0)
                    : new Vector2Int(0, push.y > 0.0f ? 1 : -1);
            }

            if (direction == Vector2Int.zero)
            {
                _held = Vector2Int.zero;
                return Vector2Int.zero;
            }

            float now = Time.unscaledTime;
            if (direction != _held)
            {
                _held = direction;
                _next = now + FirstDelay;
                return direction;
            }

            if (now < _next) return Vector2Int.zero;
            _next = now + RepeatDelay;
            return direction;
        }
    }
}
