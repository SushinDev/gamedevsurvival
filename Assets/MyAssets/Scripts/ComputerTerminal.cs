using System.Collections.Generic;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>An app on a terminal's screen, for the things a controller does that the mouse does another way.</summary>
    public interface IControllerScreen
    {
        /// <summary>B was pressed. Go back a screen and return true, or return false to let the player get up.</summary>
        bool GoBack();

        /// <summary>Scrolls a list so the item can be seen, if it's in one of this app's lists.</summary>
        void ScrollTo(RectTransform item);

        /// <summary>Up or down was pressed with nothing that way to pick: scroll the list on anyway. 1 is down.</summary>
        void Nudge(int direction);

        /// <summary>Whether the controller should pass over this, like a scroll arrow it has no use for.</summary>
        bool Skips(Selectable item);
    }

    /// <summary>
    /// Put this on the computer. Pressing the pickup key on it sits the player down at it: they stop moving, the view
    /// switches to a camera facing the screen, and the mouse moves a cursor on the screen's world space canvas instead of
    /// turning the head. Left click presses the buttons under the cursor, right click goes back to the
    /// main screen, and gets up from there.
    /// With a controller there's no cursor: the stick or d-pad moves an outline between the buttons, A presses the
    /// outlined one and B goes back a screen, or gets up.
    /// The canvas's own Graphic Raycaster is switched off, so the real mouse can't click the screen from across the room.
    /// </summary>
    public class ComputerTerminal : MonoBehaviour, IInteractable
    {
        [Header("Interaction")]
        public string Name = "Computer";
        public string Prompt = "Use";

        [Header("Screen")]
        [Tooltip("The world space canvas on the computer's screen. Its front (the readable side) must face the player")]
        public Canvas ScreenCanvas;
        [Tooltip("The cursor image on the canvas. Its pivot is the cursor's tip")]
        public RectTransform Cursor;
        [Tooltip("How fast the cursor moves. The Look action already scales the mouse by 0.05, so 20 is one canvas unit per pixel")]
        public float CursorSpeed = 20.0f;
        [Tooltip("The Look action flips mouse up and down for the camera, so the cursor flips it back. Untick if the cursor moves upside down")]
        public bool FlipVertical = true;

        [Header("View")]
        [Tooltip("The Cinemachine camera used while at the computer. It is switched on while in use and placed in front of the screen")]
        public CinemachineCamera ScreenCamera;
        [Tooltip("How much of the view the screen fills. 1 is edge to edge, lower leaves a bit of the monitor showing")]
        [Range(0.3f, 1.0f)] public float ScreenFill = 0.85f;
        [Tooltip("Moves the camera this many metres further back from the screen than Screen Fill puts it. Negative moves it closer")]
        public float ExtraCameraDistance = 0.0f;
        [Tooltip("Optional. Where the player stands while using the computer. Leave empty to keep them where they are")]
        public Transform StandPoint;
        [Tooltip("Seconds the camera takes to glide from the player's view to the screen when sitting down. 0 snaps straight there")]
        [Min(0.0f)] public float SitDownTime = 0.6f;
        [Tooltip("Seconds the camera takes to glide back to the player's view when getting up. 0 snaps straight back")]
        [Min(0.0f)] public float GetUpTime = 0.5f;
        [Tooltip("Where the exit hint sits beside this screen. X is how far past the screen's right edge, in screen widths. " +
                 "Y is how far up the screen: 0 the bottom, 1 the top")]
        public Vector2 ExitHintPlace = new Vector2(0.08f, 0.5f);

        [Header("Status")]
        [Tooltip("Optional. Text on the screen that shows what the last button did")]
        public TMP_Text StatusText;
        [Tooltip("Optional. Shown behind the status text only while it says something, so it can be read over whatever is under it")]
        public GameObject StatusBacking;

        [Header("Sounds")]
        [Tooltip("Plays the computer's one-shot sounds: sitting down, clicks, typing")]
        public AudioSource Audio;
        [Tooltip("Plays the loop while a hold button (like Create Foundation) is held down")]
        public AudioSource HoldAudio;
        [Tooltip("Sitting down at the computer")]
        public SoundEvent SitDown = new SoundEvent();
        [Tooltip("Getting up from the computer")]
        public SoundEvent GetUp = new SoundEvent();
        [Tooltip("The mouse button going down, anywhere on the screen")]
        public SoundEvent MouseDown = new SoundEvent();
        [Tooltip("The mouse button coming back up")]
        public SoundEvent MouseUp = new SoundEvent();
        [Tooltip("A button on the screen being clicked")]
        public SoundEvent ButtonClick = new SoundEvent();
        [Tooltip("Loops while a hold button is held down")]
        public SoundEvent HoldLoop = new SoundEvent();
        [Tooltip("A key typed into a text box")]
        public SoundEvent KeyTyped = new SoundEvent();
        [Tooltip("Backspace in a text box")]
        public SoundEvent Backspace = new SoundEvent();
        [Tooltip("Enter pressed in a text box")]
        public SoundEvent Submit = new SoundEvent();

        public string InteractName => Name;
        public string InteractPrompt => Prompt;

        /// <summary>The player sitting at the computer, or null.</summary>
        public PlayerInteraction User { get; private set; }

        /// <summary>Called when the player gets up, so the apps on the screen can go back to their home screen.</summary>
        public event System.Action OnExited;

        private FirstPersonController _controller;
        private PlayerActions _actions;
        private InputAction _clickAction;
        private InputAction _exitAction;
        private InputAction _lookAction;

        private Vector2 _cursorPosition;
        private GameObject _hovered;
        private GameObject _pressed;
        private PointerEventData _pointer;

        // the sit down glide: from where the player's view was to in front of the screen
        private bool _gliding;
        private float _glideTimer;
        private Vector3 _glideFromPosition, _glideToPosition;
        private Quaternion _glideFromRotation, _glideToRotation;
        private float _glideFromFov, _screenFov;
        private CinemachineCore.GetBlendOverrideDelegate _previousBlendOverride;

        // controller
        private SelectionFrame _frame;
        private IControllerScreen _app;
        private readonly MenuRepeat _repeat = new MenuRepeat();
        private readonly List<Selectable> _choices = new List<Selectable>();
        private int _satFrame = -1;

        // hooked in when sitting down rather than in OnEnable, because Cinemachine clears the hook when the game starts
        // (after OnEnable has already run)
        private void HookBlendOverride()
        {
            CinemachineCore.GetBlendOverrideDelegate mine = OverrideBlend;
            if (CinemachineCore.GetBlendOverride == mine) return;

            _previousBlendOverride = CinemachineCore.GetBlendOverride;
            CinemachineCore.GetBlendOverride = mine;
        }

        private void OnDisable()
        {
            CinemachineCore.GetBlendOverrideDelegate mine = OverrideBlend;
            if (CinemachineCore.GetBlendOverride == mine) CinemachineCore.GetBlendOverride = _previousBlendOverride;
        }

        // sitting down cuts to the screen camera, which then glides itself (Cinemachine would blend from the player's
        // view after they've been moved to the Stand Point, which is what made it jump). getting up is an ordinary
        // blend back to the player's live view, so they can look and walk off while it happens
        private CinemachineBlendDefinition OverrideBlend(ICinemachineCamera from, ICinemachineCamera to, CinemachineBlendDefinition defaultBlend, UnityEngine.Object owner)
        {
            if (ScreenCamera != null)
            {
                if (ReferenceEquals(to, ScreenCamera)) return new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0.0f);

                if (ReferenceEquals(from, ScreenCamera))
                {
                    return GetUpTime > 0.0f
                        ? new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, GetUpTime)
                        : new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0.0f);
                }
            }

            return _previousBlendOverride != null ? _previousBlendOverride(from, to, defaultBlend, owner) : defaultBlend;
        }

        private void Awake()
        {
            // the cursor does the clicking, so the mouse pointer itself must not
            GraphicRaycaster raycaster = ScreenCanvas != null ? ScreenCanvas.GetComponent<GraphicRaycaster>() : null;
            if (raycaster != null) raycaster.enabled = false;

            if (ScreenCamera != null)
            {
                _screenFov = ScreenCamera.Lens.FieldOfView;
                ScreenCamera.gameObject.SetActive(false);
            }

            if (Cursor != null) Cursor.gameObject.SetActive(false);

            _app = GetComponent<IControllerScreen>();
            if (ScreenCanvas != null) _frame = SelectionFrame.Create(ScreenCanvas.transform);

            // the status line keeps sample text in the editor so it can be laid out, but starts the game empty
            if (StatusText != null) StatusText.text = "";
            if (StatusBacking != null) StatusBacking.SetActive(false);

            // every button on the screen squashes a little while pressed
            if (ScreenCanvas != null)
            {
                foreach (Selectable selectable in ScreenCanvas.GetComponentsInChildren<Selectable>(true))
                {
                    bool isButton = selectable is Button || selectable.GetComponent<ComputerHoldButton>() != null;
                    if (isButton && selectable.GetComponent<PressScale>() == null) selectable.gameObject.AddComponent<PressScale>();
                }
            }
        }

        private void Start()
        {
            if (Audio == null) Debug.LogError("ComputerTerminal: no Audio assigned, so the computer's sounds play from the pool instead.", this);
            if (HoldAudio == null) Debug.LogError("ComputerTerminal: no Hold Audio assigned, so the hold button loop can't play.", this);
            SoundManager.Route(Audio, SoundGroup.Computer);
            SoundManager.Route(HoldAudio, SoundGroup.Computer);
        }

        /// <summary>Plays one of the computer's sounds. Text boxes use this for typing.</summary>
        public void PlaySound(SoundEvent sound, string label) => SoundManager.Play(Audio, sound, this, label);

        public void Interact(PlayerInteraction player)
        {
            if (User != null || player == null || ScreenCanvas == null) return;

            User = player;
            player.UsingComputer = this;

            _controller = player.GetComponent<FirstPersonController>();
            _actions = player.GetComponent<PlayerActions>();

            PlayerInput input = player.GetComponent<PlayerInput>();
            _clickAction = input != null ? input.actions.FindAction("Use") : null;
            _exitAction = input != null ? input.actions.FindAction("Throw") : null;
            _lookAction = input != null ? input.actions.FindAction("Look") : null;

            HookBlendOverride();

            // remember where the view is now, before the player is moved, so the camera can glide from here
            Camera view = Camera.main;
            if (view != null)
            {
                _glideFromPosition = view.transform.position;
                _glideFromRotation = view.transform.rotation;
                _glideFromFov = view.fieldOfView;
            }

            // lock the player in place, in front of the screen
            if (_controller != null) _controller.enabled = false;

            if (StandPoint != null)
            {
                // the character controller would undo a direct move, so switch it off for a moment
                CharacterController body = player.GetComponent<CharacterController>();
                if (body != null) body.enabled = false;
                player.transform.position = StandPoint.position;
                if (body != null) body.enabled = true;
            }

            Vector3 facing = Vector3.ProjectOnPlane(ScreenCanvas.transform.forward, Vector3.up);
            if (facing.sqrMagnitude > 0.0001f) player.transform.rotation = Quaternion.LookRotation(facing);

            PlaceCamera();

            if (ScreenCamera != null)
            {
                _glideToPosition = ScreenCamera.transform.position;
                _glideToRotation = ScreenCamera.transform.rotation;
                _gliding = view != null && SitDownTime > 0.0f;
                _glideTimer = 0.0f;
                UpdateGlide();
                ScreenCamera.gameObject.SetActive(true);
            }

            _pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            _cursorPosition = ((RectTransform)ScreenCanvas.transform).rect.center;

            if (Cursor != null)
            {
                Cursor.gameObject.SetActive(!InputMode.IsController && !InputMode.IsTouch);
                Cursor.SetAsLastSibling();
            }

            // the press that sat the player down mustn't also press something on the screen
            _satFrame = Time.frameCount;
            if (!InputMode.IsController && !InputMode.IsTouch) MoveCursor(Vector2.zero);
            PlaySound(SitDown, "Sit Down");
        }

        /// <summary>Gets the player up from the computer and gives them back control.</summary>
        public void Exit()
        {
            if (User == null) return;

            ComputerTextField.Unfocus();

            // let go of anything being held down, like a hold button
            if (_pressed != null) ExecuteEvents.Execute(_pressed, _pointer, ExecuteEvents.pointerUpHandler);
            SetHovered(null);
            _pressed = null;

            if (Cursor != null) Cursor.gameObject.SetActive(false);
            if (_frame != null) _frame.Show(null);
            OnScreenKeyboard.Close();
            _gliding = false;
            if (ScreenCamera != null) ScreenCamera.gameObject.SetActive(false);
            if (_controller != null) _controller.enabled = true;

            // the press that got the player up mustn't also throw what they're holding
            User.ForgetPresses();
            User.UsingComputer = null;
            User = null;

            SoundManager.StopLoop(HoldAudio);
            PlaySound(GetUp, "Get Up");

            OnExited?.Invoke();
        }

        private void Update()
        {
            if (User == null) return;

            UpdateGlide();

            // being sick gets the player up
            if (_actions != null && _actions.IsInSicknessEvent)
            {
                Exit();
                return;
            }

            // the pause menu and the on screen keyboard have the buttons to themselves
            if (PauseMenu.InputBlocked || OnScreenKeyboard.InputBlocked)
            {
                UpdateHoldSound();
                return;
            }

            bool controller = InputMode.IsController;
            Gamepad pad = controller ? Gamepad.current : null;

            if (_exitAction != null && _exitAction.WasPressedThisFrame())
            {
                // back steps through the screens first: out to the main screen, and only then up from the computer
                if (_app == null || !_app.GoBack())
                {
                    Exit();
                    return;
                }
                PlaySound(ButtonClick, "Button Click");
            }

            bool cursor = !controller && !InputMode.IsTouch;
            if (Cursor != null && Cursor.gameObject.activeSelf != cursor) Cursor.gameObject.SetActive(cursor);

            bool down, up, held;
            if (InputMode.IsTouch)
            {
                TouchPointer(out down, out up, out held);
            }
            else if (controller)
            {
                Navigate();
                down = pad != null && pad.buttonSouth.wasPressedThisFrame && Time.frameCount != _satFrame;
                up = pad != null && pad.buttonSouth.wasReleasedThisFrame && _pressed != null;
                held = pad != null && pad.buttonSouth.isPressed;
            }
            else
            {
                if (_frame != null) _frame.Show(null);
                Vector2 mouse = _lookAction != null ? _lookAction.ReadValue<Vector2>() : Vector2.zero;
                if (FlipVertical) mouse.y = -mouse.y;
                MoveCursor(mouse);
                down = _clickAction != null && _clickAction.WasPressedThisFrame();
                up = _clickAction != null && _clickAction.WasReleasedThisFrame();
                held = _clickAction != null && _clickAction.IsPressed();
            }

            // press on the button under the cursor, click it if the cursor is still on it when let go, like a real mouse
            // clicking anywhere but the text box being typed in stops the typing
            if (down && ComputerTextField.Focused != null && _hovered != ComputerTextField.Focused.gameObject)
            {
                ComputerTextField.Unfocus();
            }

            if (down) PlaySound(MouseDown, "Mouse Down");
            if (up) PlaySound(MouseUp, "Mouse Up");

            if (down && _hovered != null)
            {
                _pressed = _hovered;
                ExecuteEvents.Execute(_pressed, _pointer, ExecuteEvents.pointerDownHandler);
            }

            if (_pressed != null && !held)
            {
                GameObject pressed = _pressed;
                _pressed = null;
                ExecuteEvents.Execute(pressed, _pointer, ExecuteEvents.pointerUpHandler);

                if (pressed == _hovered)
                {
                    // hold buttons have their own loop instead, and text boxes just start typing
                    if (pressed.GetComponent<ComputerHoldButton>() == null && pressed.GetComponent<ComputerTextField>() == null)
                    {
                        PlaySound(ButtonClick, "Button Click");
                    }

                    ExecuteEvents.Execute(pressed, _pointer, ExecuteEvents.pointerClickHandler);
                }
            }

            // pressing a button also picks it for the menu system, which would then press it again with the same A
            if (controller && EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }

            UpdateHoldSound();
        }

        // -------------------------------------
        // Touch

        // a finger works like the mouse, pointing straight at what's under it. dragging scrolls instead of pressing
        private void TouchPointer(out bool down, out bool up, out bool held)
        {
            if (_frame != null) _frame.Show(null);
            down = TouchControls.PointerDown && Time.frameCount != _satFrame;
            held = TouchControls.PointerHeld;
            up = !held && _pressed != null;

            if (down) PointAt(TouchControls.PointerPosition);
            else if (TouchControls.PointerDragged) SetHovered(null);

            if (TouchControls.PointerScroll != 0 && _app != null) _app.Nudge(TouchControls.PointerScroll);
        }

        private void PointAt(Vector2 screenPoint)
        {
            RectTransform canvas = (RectTransform)ScreenCanvas.transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screenPoint, Camera.main, out Vector2 local)) return;
            _cursorPosition = local;
            MoveCursor(Vector2.zero);
        }

        /// <summary>The touch screen's Exit button: back a screen if there is one, otherwise gets up.</summary>
        public void BackOrExit()
        {
            if (User == null) return;
            if (_app != null && _app.GoBack()) PlaySound(ButtonClick, "Button Click");
            else Exit();
        }

        // -------------------------------------
        // Controller

        // keeps something on the screen outlined, and moves the outline with the stick or d-pad
        private void Navigate()
        {
            Vector2Int step = _repeat.Read();
            FindChoices();

            Selectable current = null;
            if (_hovered != null) _hovered.TryGetComponent(out current);

            // the screen changed, or the player just sat down or picked up the controller: start at the top, like a menu
            if (current == null || !_choices.Contains(current))
            {
                current = TopChoice();
                if (current != null && _app != null) _app.ScrollTo((RectTransform)current.transform);
                SetHovered(current != null ? current.gameObject : null);
                if (current != null) _cursorPosition = CentreOf(current);
            }
            // holding A on a hold button keeps hold of it, whatever the stick does
            else if (step != Vector2Int.zero && _pressed == null)
            {
                Selectable next = Neighbour(current, step);
                if (next != null)
                {
                    if (_app != null) _app.ScrollTo((RectTransform)next.transform);
                    current = next;
                    SetHovered(next.gameObject);
                    _cursorPosition = CentreOf(next);
                }
                else if (step.y != 0 && _app != null)
                {
                    _app.Nudge(-step.y);
                }
            }

            if (_frame != null) _frame.Show(current != null ? (RectTransform)current.transform : null);
        }

        private void FindChoices()
        {
            _choices.Clear();

            // a pop up takes over: only what's on it can be picked
            ModalPanel modal = ScreenCanvas.GetComponentInChildren<ModalPanel>();
            Transform root = modal != null ? modal.transform : ScreenCanvas.transform;

            foreach (Selectable selectable in root.GetComponentsInChildren<Selectable>())
            {
                if (!selectable.IsActive() || !selectable.IsInteractable() || selectable is Scrollbar) continue;
                if (_app != null && _app.Skips(selectable)) continue;
                _choices.Add(selectable);
            }
        }

        private Vector2 CentreOf(Selectable selectable)
        {
            RectTransform rect = (RectTransform)selectable.transform;
            return ScreenCanvas.transform.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
        }

        // the highest thing, preferring the middle of the screen. text boxes are passed over unless there's nothing else,
        // so a press of A as a screen opens doesn't bring the keyboard up
        private Selectable TopChoice()
        {
            Selectable best = null;
            float bestScore = float.MaxValue;
            foreach (Selectable choice in _choices)
            {
                Vector2 at = CentreOf(choice);
                float score = -at.y + Mathf.Abs(at.x) * 0.5f;
                if (choice is ComputerTextField) score += 10000.0f;
                if (score < bestScore) { best = choice; bestScore = score; }
            }
            return best;
        }

        // the next thing in that direction, preferring ones in line with this one
        private Selectable Neighbour(Selectable from, Vector2Int step)
        {
            Vector2 start = CentreOf(from);
            Vector2 direction = step;
            Selectable best = null;
            float bestScore = float.MaxValue;

            foreach (Selectable choice in _choices)
            {
                if (choice == from) continue;

                Vector2 to = CentreOf(choice) - start;
                float along = Vector2.Dot(to, direction);
                if (along <= 1.0f) continue;

                float across = Mathf.Abs(to.x * direction.y - to.y * direction.x);
                float score = along + across * 2.0f;
                if (score < bestScore) { best = choice; bestScore = score; }
            }
            return best;
        }

        // the hold loop plays for as long as a hold button is actually being held
        private void UpdateHoldSound()
        {
            ComputerHoldButton hold = _pressed != null ? _pressed.GetComponent<ComputerHoldButton>() : null;

            if (hold != null && hold.IsHeld && !hold.Silenced) SoundManager.StartLoop(HoldAudio, HoldLoop, this, "Hold Loop");
            else SoundManager.StopLoop(HoldAudio);
        }

        private void MoveCursor(Vector2 delta)
        {
            Rect screen = ((RectTransform)ScreenCanvas.transform).rect;
            _cursorPosition += delta * CursorSpeed;
            _cursorPosition.x = Mathf.Clamp(_cursorPosition.x, screen.xMin, screen.xMax);
            _cursorPosition.y = Mathf.Clamp(_cursorPosition.y, screen.yMin, screen.yMax);

            Vector3 world = ScreenCanvas.transform.TransformPoint(_cursorPosition);
            if (Cursor != null)
            {
                Cursor.position = world;
                // a pop up moved on top (the past ideas picker does) would hide the cursor, so it takes the top back
                if (Cursor.GetSiblingIndex() != Cursor.parent.childCount - 1) Cursor.SetAsLastSibling();
            }

            SetHovered(FindButtonAt(world));
        }

        // the top most clickable thing under the cursor. later children draw on top, so they are checked first
        private GameObject FindButtonAt(Vector3 world)
        {
            Selectable[] selectables = ScreenCanvas.GetComponentsInChildren<Selectable>();

            for (int i = selectables.Length - 1; i >= 0; i--)
            {
                Selectable selectable = selectables[i];
                if (!selectable.IsInteractable()) continue;

                // inside a scrolling list, a button scrolled out of view can't be clicked
                RectMask2D mask = selectable.GetComponentInParent<RectMask2D>();
                if (mask != null && mask.isActiveAndEnabled &&
                    !mask.rectTransform.rect.Contains((Vector2)mask.rectTransform.InverseTransformPoint(world))) continue;

                RectTransform rect = (RectTransform)selectable.transform;
                Vector2 point = rect.InverseTransformPoint(world);

                // a pressed button is drawn squashed, but still counts as its full size, so pressing near an edge
                // doesn't slide the cursor off it
                if (selectable.TryGetComponent(out PressScale press)) point *= press.CurrentScale;

                if (rect.rect.Contains(point)) return selectable.gameObject;
            }

            return null;
        }

        private void SetHovered(GameObject target)
        {
            if (target == _hovered) return;

            if (_hovered != null) ExecuteEvents.Execute(_hovered, _pointer, ExecuteEvents.pointerExitHandler);
            _hovered = target;
            if (_hovered != null) ExecuteEvents.Execute(_hovered, _pointer, ExecuteEvents.pointerEnterHandler);
        }

        // moves the screen camera along the sit down glide, easing in and out
        private void UpdateGlide()
        {
            if (ScreenCamera == null) return;

            float t = 1.0f;

            if (_gliding)
            {
                _glideTimer += Time.deltaTime;
                t = Mathf.Clamp01(_glideTimer / SitDownTime);
                if (t >= 1.0f) _gliding = false;
            }

            float eased = Mathf.SmoothStep(0.0f, 1.0f, t);
            ScreenCamera.transform.SetPositionAndRotation(
                Vector3.Lerp(_glideFromPosition, _glideToPosition, eased),
                Quaternion.Slerp(_glideFromRotation, _glideToRotation, eased));

            LensSettings lens = ScreenCamera.Lens;
            lens.FieldOfView = Mathf.Lerp(_glideFromFov, _screenFov, eased);
            ScreenCamera.Lens = lens;
        }

        // puts the camera straight in front of the screen, far enough back for the screen to fill ScreenFill of the view
        private void PlaceCamera()
        {
            if (ScreenCamera == null) return;

            RectTransform canvas = (RectTransform)ScreenCanvas.transform;
            Vector3 center = canvas.TransformPoint(canvas.rect.center);
            float height = canvas.rect.height * canvas.lossyScale.y;
            float width = canvas.rect.width * canvas.lossyScale.x;

            Camera view = Camera.main;
            float aspect = view != null ? view.aspect : 16.0f / 9.0f;
            float halfFov = _screenFov * 0.5f * Mathf.Deg2Rad;
            float fitHeight = Mathf.Max(height, width / aspect) / Mathf.Max(0.01f, ScreenFill);
            float distance = Mathf.Max(0.01f, fitHeight * 0.5f / Mathf.Tan(halfFov) + ExtraCameraDistance);

            // the readable side of a canvas faces against its forward axis
            ScreenCamera.transform.SetPositionAndRotation(center - canvas.forward * distance, Quaternion.LookRotation(canvas.forward, canvas.up));
        }

        // -------------------------------------
        // Status line

        public void ShowMessage(string message)
        {
            if (StatusText != null) StatusText.text = message;
            if (StatusBacking != null) StatusBacking.SetActive(!string.IsNullOrEmpty(message));
        }
    }
}
