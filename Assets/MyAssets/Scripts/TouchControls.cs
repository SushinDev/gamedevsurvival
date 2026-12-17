using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Finger = UnityEngine.InputSystem.EnhancedTouch.Touch;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace StarterAssets
{
    /// <summary>
    /// The on screen controls for phones, laid out like a mobile shooter: a thumb stick wherever the left side is
    /// touched (push past the ring to sprint), dragging on the right side looks around, and the buttons on the right show
    /// only when they'd do something. The buttons press a pretend controller, so the game's actions work as they are.
    /// Turned on by the Touch Controls setting. Made by itself when the game starts.
    /// </summary>
    [DefaultExecutionOrder(-300)]
    public class TouchControls : MonoBehaviour
    {
        // the look speed: degrees turned by dragging the whole height of the screen, at sensitivity 1
        private const float LookDegrees = 180.0f;
        private const float StickRadius = 130.0f;   // these are in the canvas's 1920 x 1080
        private const float SprintPush = 1.5f;      // how far past the ring, in radii, starts sprinting
        private const float ScrollStep = 90.0f;     // a drag this long moves a list on the computer a row

        /// <summary>The pretend controller the buttons press.</summary>
        public static Gamepad Pad { get; private set; }

        /// <summary>A finger on the computer's screen, used there like the mouse.</summary>
        public static Vector2 PointerPosition { get; private set; }
        public static bool PointerDown { get; private set; }
        public static bool PointerHeld { get; private set; }
        /// <summary>True once the finger has moved far enough to be scrolling rather than tapping.</summary>
        public static bool PointerDragged { get; private set; }
        /// <summary>Rows to scroll this frame.</summary>
        public static int PointerScroll { get; private set; }

        private class Button
        {
            public RectTransform Rect;
            public TMP_Text Label;
            public GamepadButton? Press;
            public System.Action Tap;
            public bool Visible => Rect.gameObject.activeSelf;
        }

        private class Held
        {
            public Button Button;
            public bool Stick, Look, Pointer;
            public string Label;   // what the button said when the finger landed
            public bool Spent;     // the button changed under the finger, so it presses nothing until lifted
        }

        private readonly Dictionary<int, Held> _fingers = new Dictionary<int, Held>();
        private readonly List<Button> _buttons = new List<Button>();
        private Button _use, _grab, _throw, _jump, _pee, _poop, _pause, _back;
        private RectTransform _stickRing, _stickKnob, _root;
        private TMP_Text _sprintLabel, _rotateLabel;
        private Canvas _canvas;
        private Sprite _circle;

        private StarterAssetsInputs _inputs;
        private FirstPersonController _controller;
        private PlayerInteraction _interaction;
        private PlayerActions _actions;
        private PlayerStats _stats;
        private PassOut _passOut;
        private PauseMenu _pauseMenu;

        private Vector2 _stickOrigin, _stick;
        private bool _sprinting;
        private float _scrolled;
        private GamepadState _sent;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Pad = null;
            PointerDown = PointerHeld = PointerDragged = false;
            PointerScroll = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Make()
        {
            if (FindFirstObjectByType<StarterAssetsInputs>() == null) return;
            new GameObject("Touch Controls").AddComponent<TouchControls>();
        }

        private void Awake()
        {
            EnhancedTouchSupport.Enable();
            Pad = InputSystem.AddDevice<Gamepad>("TouchGamepad");

            _inputs = FindFirstObjectByType<StarterAssetsInputs>();
            _controller = _inputs.GetComponent<FirstPersonController>();
            _interaction = _inputs.GetComponent<PlayerInteraction>();
            _actions = _inputs.GetComponent<PlayerActions>();
            _stats = _inputs.GetComponent<PlayerStats>();
            _passOut = _inputs.GetComponent<PassOut>();
            _pauseMenu = FindFirstObjectByType<PauseMenu>();

            Build();
        }

        private void OnDestroy()
        {
            if (Pad != null && Pad.added) InputSystem.RemoveDevice(Pad);
            Pad = null;
            EnhancedTouchSupport.Disable();
        }

        private void Update()
        {
            PointerDown = false;
            PointerScroll = 0;

            _canvas.enabled = GameSettings.TouchControls && !PauseMenu.InputBlocked;
            if (!_canvas.enabled)
            {
                Release();
                return;
            }

            _rotateLabel.gameObject.SetActive(Screen.height > Screen.width);

            bool typing = OnScreenKeyboard.IsOpen;
            bool computer = _interaction != null && _interaction.UsingComputer != null;
            bool walking = !computer && !typing && !LetterWriter.IsOpen && (_passOut == null || !_passOut.IsOut);
            ShowButtons(walking, computer, typing);

            Vector2 look = Vector2.zero;
            bool stickHeld = false, pointerHeld = false;
            GamepadState state = new GamepadState();

            foreach (Finger touch in Finger.activeTouches)
            {
                int id = touch.touchId;
                if (touch.phase == Phase.Began)
                {
                    InputMode.NoteTouch();
                    Begin(id, touch.screenPosition, walking, computer, typing);
                }
                // a finger that was already down when the controls came up is left alone
                if (!_fingers.TryGetValue(id, out Held held)) continue;

                bool lifted = touch.phase == Phase.Ended || touch.phase == Phase.Canceled;

                // a tap that starts and ends between two frames still counts as a press
                bool tapped = lifted && touch.time - touch.startTime < Time.unscaledDeltaTime;
                // "Place" must not turn into "Pick Up" and press again under the same finger
                if (held.Button != null && (!held.Button.Visible || held.Button.Label.text != held.Label)) held.Spent = true;
                if (held.Button != null && held.Button.Press != null && !held.Spent && (!lifted || tapped))
                {
                    GamepadButton press = held.Button.Press.Value;
                    state = state.WithButton(press);
                    if (press == GamepadButton.LeftTrigger) state.leftTrigger = 1.0f;
                    if (press == GamepadButton.RightTrigger) state.rightTrigger = 1.0f;
                }

                if (held.Look && walking) look += touch.delta;

                if (held.Stick && walking && !lifted)
                {
                    stickHeld = true;
                    MoveStick(touch.screenPosition);
                }

                if (held.Pointer && computer)
                {
                    PointerPosition = touch.screenPosition;
                    pointerHeld |= !lifted;
                    Scroll(touch);
                }

                if (lifted) _fingers.Remove(id);
            }

            if (!stickHeld)
            {
                _stick = Vector2.zero;
                _sprinting = false;
                _stickRing.gameObject.SetActive(false);
            }
            PointerHeld = pointerHeld;

            state.leftStick = _stick;
            if (_sprinting) state = state.WithButton(GamepadButton.RightShoulder);
            Send(state);

            Look(look);
        }

        private void Begin(int id, Vector2 at, bool walking, bool computer, bool typing)
        {
            Held held = new Held();
            foreach (Button button in _buttons)
            {
                if (!button.Visible || !Covers(button.Rect, at)) continue;
                held.Button = button;
                held.Label = button.Label.text;
                // dragging from a button also looks, so peeing and the flamethrower can be aimed while held
                held.Look = button.Press != null;
                button.Tap?.Invoke();
                break;
            }

            if (held.Button == null)
            {
                // the on screen keyboard takes its own taps
                if (typing) return;
                if (computer)
                {
                    held.Pointer = true;
                    PointerPosition = at;
                    PointerDown = true;
                    PointerDragged = false;
                    _scrolled = 0.0f;
                }
                else if (walking && at.x < Screen.width * 0.5f && !AnyStick())
                {
                    held.Stick = true;
                    _stickOrigin = at;
                    _stickRing.gameObject.SetActive(true);
                    _stickRing.position = at;
                    _stickKnob.anchoredPosition = Vector2.zero;
                    _sprintLabel.gameObject.SetActive(false);
                }
                else held.Look = true;
            }

            _fingers[id] = held;
        }

        private bool AnyStick()
        {
            foreach (Held held in _fingers.Values) if (held.Stick) return true;
            return false;
        }

        private static bool Covers(RectTransform rect, Vector2 at) =>
            Vector2.Distance(at, rect.position) <= rect.rect.width * 0.5f * rect.lossyScale.x;

        private void MoveStick(Vector2 at)
        {
            Vector2 push = (at - _stickOrigin) / (StickRadius * _root.lossyScale.x);
            // forward and well past the ring runs
            _sprinting = push.y > SprintPush && push.y > Mathf.Abs(push.x);
            _stick = Vector2.ClampMagnitude(push, 1.0f);
            _stickKnob.anchoredPosition = _stick * StickRadius;
            _sprintLabel.gameObject.SetActive(_sprinting);
        }

        private void Scroll(Finger touch)
        {
            float scale = Screen.height / 1080.0f;
            if ((touch.screenPosition - touch.startScreenPosition).magnitude > 30.0f * scale) PointerDragged = true;
            if (!PointerDragged) return;

            _scrolled += touch.delta.y / (ScrollStep * scale);
            int rows = (int)_scrolled;
            PointerScroll += rows;
            _scrolled -= rows;
        }

        private void Look(Vector2 pixels)
        {
            if (pixels == Vector2.zero || _controller == null || !_controller.enabled) return;

            Vector2 turn = pixels * (LookDegrees * GameSettings.MouseSensitivity / Mathf.Max(1, Screen.height));
            // dragging up looks up, which is a smaller pitch
            _controller.TouchLook(turn.x, GameSettings.InvertY ? turn.y : -turn.y);
        }

        // only changes are sent, so a real controller stays the current one while the screen isn't being touched
        private void Send(GamepadState state)
        {
            if (Pad == null || !Pad.added) return;
            if (state.buttons == _sent.buttons && state.leftStick == _sent.leftStick &&
                state.leftTrigger == _sent.leftTrigger && state.rightTrigger == _sent.rightTrigger) return;

            _sent = state;
            InputSystem.QueueStateEvent(Pad, state);
        }

        private void Release()
        {
            _fingers.Clear();
            _stick = Vector2.zero;
            _sprinting = false;
            PointerHeld = false;
            if (_stickRing != null) _stickRing.gameObject.SetActive(false);
            Send(new GamepadState());
        }

        // -------------------------------------
        // Which buttons show

        private void ShowButtons(bool walking, bool computer, bool typing)
        {
            Show(_pause, !typing && !LetterWriter.IsOpen, "Pause");
            Show(_back, computer || typing || LetterWriter.IsOpen, typing || LetterWriter.IsOpen ? "Cancel" : "Exit");

            bool free = walking && _interaction != null && (_actions == null || !_actions.IsVomiting);
            Item held = free ? _interaction.HeldItem : null;
            Crate crate = free ? _interaction.LookedAtCrate : null;
            bool fullCrate = free && held == null && crate != null && crate.Count > 0;

            string grab = null, use = null;
            if (free && held == null)
            {
                if (fullCrate) grab = "Take";
                else if (_interaction.LookedAtItem != null) grab = "Pick Up";
                else if (_interaction.LookedAtInteractable != null) grab = "Interact";
                if (_interaction.LookedAtWater != null) use = "Drink";
            }
            else if (held != null)
            {
                IHeldItemReceiver receiver = _interaction.LookedAtReceiver;
                if (receiver != null && receiver.CanReceive(held)) grab = "Give";
                else if (crate != null && crate.CanStore(held)) grab = "Store";
                else grab = _interaction.PlaceInsteadOfDrop && _interaction.CanPlaceHeldItem ? "Place" : "Drop";

                use = !held.HoldToConsume ? "Use" : held.IsDrink ? "Drink" : "Eat";
            }

            Show(_grab, grab != null, grab);
            Show(_use, use != null, use);
            Show(_throw, held != null || fullCrate, fullCrate ? "Lift" : "Throw");
            Show(_jump, walking, "Jump");
            Show(_pee, walking && _actions != null && (_stats.PeeNeed > _actions.PeeStartThreshold || GameMaster.CheatInfinitePee || Pressed(_pee)), "Pee");
            Show(_poop, walking && _actions != null && (_actions.CanPoop || Pressed(_poop)), "Poop");
        }

        // a held button stays up until the finger lifts, so peeing doesn't cut out as the bar passes the start mark
        private bool Pressed(Button button)
        {
            foreach (Held held in _fingers.Values) if (held.Button == button) return true;
            return false;
        }

        private static void Show(Button button, bool visible, string label)
        {
            if (button.Visible != visible) button.Rect.gameObject.SetActive(visible);
            if (visible && button.Label.text != label) button.Label.text = label;
        }

        private void Back()
        {
            if (OnScreenKeyboard.IsOpen) OnScreenKeyboard.CancelTyping();
            else if (_interaction.UsingComputer != null) _interaction.UsingComputer.BackOrExit();
        }

        // -------------------------------------
        // Making it

        private void Build()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 95;   // over the on screen keyboard, under the pause menu
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920.0f, 1080.0f);
            scaler.matchWidthOrHeight = 1.0f;
            _root = (RectTransform)transform;
            _circle = MakeCircle();

            Vector2 bottomRight = new Vector2(1.0f, 0.0f);
            _use = MakeButton("Use", bottomRight, -330.0f, 330.0f, 200.0f, GamepadButton.RightTrigger);
            _grab = MakeButton("Grab", bottomRight, -150.0f, 500.0f, 160.0f, GamepadButton.South);
            _jump = MakeButton("Jump", bottomRight, -130.0f, 260.0f, 150.0f, GamepadButton.North);
            _throw = MakeButton("Throw", bottomRight, -540.0f, 240.0f, 140.0f, GamepadButton.East);
            _pee = MakeButton("Pee", bottomRight, -540.0f, 430.0f, 130.0f, GamepadButton.LeftTrigger);
            _poop = MakeButton("Poop", bottomRight, -360.0f, 560.0f, 130.0f, GamepadButton.LeftShoulder);
            _pause = MakeButton("Pause", Vector2.one, -90.0f, -190.0f, 110.0f, null);
            _pause.Tap = () => { if (_pauseMenu != null) _pauseMenu.Pause(); };
            _back = MakeButton("Back", Vector2.one, -90.0f, -330.0f, 130.0f, null);
            _back.Tap = Back;

            _stickRing = MakeCircleImage(transform, "Stick", new Color(1.0f, 1.0f, 1.0f, 0.15f), StickRadius * 2.0f).rectTransform;
            _stickKnob = MakeCircleImage(_stickRing, "Knob", new Color(1.0f, 1.0f, 1.0f, 0.45f), 110.0f).rectTransform;
            _sprintLabel = MakeText(_stickRing, "Sprint", 32.0f);
            _sprintLabel.text = "Sprint";
            _sprintLabel.rectTransform.anchoredPosition = new Vector2(0.0f, StickRadius + 40.0f);
            _stickRing.gameObject.SetActive(false);

            _rotateLabel = MakeText(transform, "Rotate", 48.0f);
            _rotateLabel.text = "Turn your phone sideways";
            _rotateLabel.rectTransform.sizeDelta = new Vector2(900.0f, 80.0f);
        }

        private Button MakeButton(string name, Vector2 corner, float x, float y, float size, GamepadButton? press)
        {
            RectTransform rect = MakeCircleImage(transform, name, new Color(0.08f, 0.08f, 0.1f, 0.55f), size).rectTransform;
            rect.anchorMin = rect.anchorMax = corner;
            rect.anchoredPosition = new Vector2(x, y);

            TMP_Text label = MakeText(rect, "Label", size * 0.2f);
            label.rectTransform.sizeDelta = new Vector2(size, size);
            label.text = name;

            Button button = new Button { Rect = rect, Label = label, Press = press };
            _buttons.Add(button);
            return button;
        }

        private Image MakeCircleImage(Transform parent, string name, Color color, float size)
        {
            GameObject made = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            made.transform.SetParent(parent, false);
            Image image = made.GetComponent<Image>();
            image.sprite = _circle;
            image.color = color;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(size, size);
            return image;
        }

        private static TMP_Text MakeText(Transform parent, string name, float size)
        {
            GameObject made = new GameObject(name, typeof(RectTransform));
            made.transform.SetParent(parent, false);
            TextMeshProUGUI text = made.AddComponent<TextMeshProUGUI>();
            text.fontSize = size;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        private static Sprite MakeCircle()
        {
            const int size = 128;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            float middle = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float inside = middle - Mathf.Sqrt((x - middle) * (x - middle) + (y - middle) * (y - middle));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(inside) * 255.0f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}
