using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>
    /// The keyboard shown for typing with a controller. It draws over everything at the bottom of the screen and works
    /// itself: stick or d-pad to move, A to type, X backspace, Y space, LB shift, Start done, B close. It makes itself
    /// the first time it's needed, so there is nothing to put in the scene.
    /// </summary>
    [DefaultExecutionOrder(-400)]
    public class OnScreenKeyboard : MonoBehaviour
    {
        /// <summary>What is being typed into.</summary>
        public interface ITarget
        {
            string Typed { get; }
            void Type(char c);
            void Backspace();
            /// <summary>Done was pressed. Return true to leave the keyboard open, like when typing moved on to another box.</summary>
            bool Done();
            void Cancel();
            /// <summary>False once the box is gone or no longer being typed into, which closes the keyboard.</summary>
            bool StillTyping { get; }
        }

        private static readonly string[] Rows = { "1234567890", "qwertyuiop", "asdfghjkl'", "zxcvbnm-.," };
        private static readonly string[] Bottom = { "Shift [LB]", "Space [Y]", "Delete [X]", "Done [Start]" };

        private static readonly Color PanelColor = new Color(0.08f, 0.08f, 0.1f, 0.95f);
        private static readonly Color KeyColor = new Color(0.22f, 0.22f, 0.26f, 1.0f);
        private static readonly Color PickedColor = new Color(0.95f, 0.75f, 0.3f, 1.0f);

        private static OnScreenKeyboard _instance;
        private static int _closedFrame = -1;

        /// <summary>True while it's open.</summary>
        public static bool IsOpen => _instance != null && _instance._target != null;

        /// <summary>
        /// True while open, and for the rest of the frame it closed in, so the button that closed it isn't also read by
        /// something else (like B getting up from the computer).
        /// </summary>
        public static bool InputBlocked => IsOpen || Time.frameCount == _closedFrame;

        private ITarget _target;
        private GameObject _panel;
        private TMP_Text _typed;
        private readonly Image[][] _keys = new Image[5][];
        private readonly TMP_Text[][] _labels = new TMP_Text[5][];
        private readonly MenuRepeat _repeat = new MenuRepeat();
        private int _row = 1, _column;
        private bool _shift;
        private int _openedFrame;
        private float _backspaceRepeat;
        private readonly System.Collections.Generic.HashSet<int> _touching = new System.Collections.Generic.HashSet<int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _closedFrame = -1;
        }

        public static void Open(ITarget target)
        {
            if (target == null) return;

            if (_instance == null)
            {
                GameObject made = new GameObject("On Screen Keyboard");
                _instance = made.AddComponent<OnScreenKeyboard>();
                _instance.Build();
            }

            bool already = _instance._target != null;
            _instance._target = target;
            _instance._panel.SetActive(true);
            if (!already)
            {
                _instance._touching.Clear();
                _instance._openedFrame = Time.frameCount;
                _instance._row = 1;
                _instance._column = 0;
            }
            // names start with a capital
            _instance._shift = string.IsNullOrEmpty(target.Typed);
            _instance.Refresh();
        }

        public static void Close()
        {
            if (_instance == null || _instance._target == null) return;
            _instance._target = null;
            _instance._panel.SetActive(false);
            _closedFrame = Time.frameCount;
        }

        private void Update()
        {
            if (_target == null) return;

            // picking up the mouse or keyboard puts it away. typing carries on with the real keys
            if (!InputMode.IsController && !InputMode.IsTouch || !_target.StillTyping)
            {
                Close();
                return;
            }

            if (PauseMenu.InputBlocked) return;

            Fit();
            if (InputMode.IsTouch)
            {
                Taps();
                return;
            }

            Gamepad pad = Gamepad.current;
            // the press that opened the keyboard mustn't also type a letter
            if (pad == null || Time.frameCount == _openedFrame) return;

            Vector2Int step = _repeat.Read();
            if (step != Vector2Int.zero) Move(step);

            if (pad.buttonSouth.wasPressedThisFrame) Press();
            else if (pad.buttonNorth.wasPressedThisFrame) Type(' ');
            else if (pad.leftShoulder.wasPressedThisFrame) _shift = !_shift;
            else if (pad.startButton.wasPressedThisFrame) Done();
            else if (pad.buttonEast.wasPressedThisFrame)
            {
                ITarget target = _target;
                Close();
                target.Cancel();
                return;
            }

            // delete repeats while held, after a short wait
            if (pad.buttonWest.wasPressedThisFrame)
            {
                _target?.Backspace();
                _backspaceRepeat = 0.4f;
            }
            else if (pad.buttonWest.isPressed)
            {
                _backspaceRepeat -= Time.unscaledDeltaTime;
                if (_backspaceRepeat <= 0.0f)
                {
                    _target?.Backspace();
                    _backspaceRepeat = 0.08f;
                }
            }

            if (_target != null) Refresh();
        }

        /// <summary>Puts the keyboard away and drops what was being typed, for the touch screen's Cancel button.</summary>
        public static void CancelTyping()
        {
            if (_instance == null || _instance._target == null) return;
            ITarget target = _instance._target;
            Close();
            target.Cancel();
        }

        // bigger keys for fingers, and names without the controller's buttons
        private void Fit()
        {
            bool touch = InputMode.IsTouch;
            GetComponent<CanvasScaler>().referenceResolution = touch ? new Vector2(1280.0f, 720.0f) : new Vector2(1920.0f, 1080.0f);
            for (int c = 0; c < Bottom.Length; c++)
                _labels[Rows.Length][c].text = "<noparse>" + (touch ? Bottom[c].Substring(0, Bottom[c].IndexOf(' ')) : Bottom[c]) + "</noparse>";
        }

        private void Taps()
        {
            foreach (UnityEngine.InputSystem.EnhancedTouch.Touch touch in UnityEngine.InputSystem.EnhancedTouch.Touch.activeTouches)
            {
                // only fingers that landed on the open keyboard count, so the tap that opened it doesn't type a letter
                if (touch.phase == UnityEngine.InputSystem.TouchPhase.Began)
                {
                    if (Time.frameCount != _openedFrame) _touching.Add(touch.touchId);
                    continue;
                }
                if (touch.phase != UnityEngine.InputSystem.TouchPhase.Ended || !_touching.Remove(touch.touchId)) continue;

                for (int r = 0; r < _keys.Length && _target != null; r++)
                {
                    for (int c = 0; c < _keys[r].Length; c++)
                    {
                        if (!RectTransformUtility.RectangleContainsScreenPoint(_keys[r][c].rectTransform, touch.screenPosition)) continue;
                        _row = r;
                        _column = c;
                        Press();
                        break;
                    }
                }
            }

            if (_target != null) Refresh();
        }

        private void Move(Vector2Int step)
        {
            if (step.y != 0)
            {
                int from = _row;
                _row = (_row - step.y + _keys.Length) % _keys.Length;
                // the bottom row has fewer, wider keys, so the column is carried across by how far along it is
                int fromCount = _keys[from].Length, toCount = _keys[_row].Length;
                if (fromCount != toCount) _column = Mathf.FloorToInt((_column + 0.5f) * toCount / fromCount);
            }
            else _column = (_column + step.x + _keys[_row].Length) % _keys[_row].Length;

            _column = Mathf.Clamp(_column, 0, _keys[_row].Length - 1);
        }

        private void Press()
        {
            if (_row < Rows.Length)
            {
                char c = Rows[_row][_column];
                Type(_shift ? char.ToUpperInvariant(c) : c);
                return;
            }

            if (_column == 0) _shift = !_shift;
            else if (_column == 1) Type(' ');
            else if (_column == 2) _target.Backspace();
            else Done();
        }

        private void Type(char c)
        {
            if (_target == null) return;
            _target.Type(c);
            _shift = false;
        }

        private void Done()
        {
            ITarget target = _target;
            if (target == null) return;
            // finishing may open the keyboard again on the next box, which replaces the target
            if (!target.Done() && _target == target) Close();
        }

        private void Refresh()
        {
            _typed.text = "<noparse>" + _target.Typed + "</noparse>|";

            for (int r = 0; r < _keys.Length; r++)
            {
                for (int c = 0; c < _keys[r].Length; c++)
                {
                    bool picked = r == _row && c == _column;
                    bool lit = picked || (r == Rows.Length && c == 0 && _shift);
                    _keys[r][c].color = picked ? PickedColor : lit ? Color.Lerp(KeyColor, PickedColor, 0.4f) : KeyColor;
                    _labels[r][c].color = picked ? Color.black : Color.white;
                    if (r < Rows.Length) _labels[r][c].text = (_shift ? char.ToUpperInvariant(Rows[r][c]) : Rows[r][c]).ToString();
                }
            }
        }

        // -------------------------------------
        // Making it

        private void Build()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;   // under the pause menu
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920.0f, 1080.0f);
            scaler.matchWidthOrHeight = 1.0f;

            const float keyWidth = 76.0f, keyHeight = 56.0f, gap = 6.0f, edge = 16.0f, typedHeight = 52.0f;
            float width = Rows[0].Length * (keyWidth + gap) - gap + edge * 2.0f;
            float height = (Rows.Length + 1) * (keyHeight + gap) - gap + typedHeight + gap + edge * 2.0f;

            // taps and clicks on the keyboard mustn't also press the buttons it covers
            gameObject.AddComponent<GraphicRaycaster>();
            Image panel = MakeImage(transform, "Panel", PanelColor);
            panel.raycastTarget = true;
            RectTransform rect = panel.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.0f);
            rect.anchoredPosition = new Vector2(0.0f, 24.0f);
            rect.sizeDelta = new Vector2(width, height);
            _panel = panel.gameObject;

            _typed = MakeText(rect, "Typed", 32.0f);
            Place(_typed.rectTransform, edge, edge, width - edge * 2.0f, typedHeight);

            float top = edge + typedHeight + gap;
            for (int r = 0; r <= Rows.Length; r++)
            {
                int count = r < Rows.Length ? Rows[r].Length : Bottom.Length;
                float each = (width - edge * 2.0f - gap * (count - 1)) / count;
                _keys[r] = new Image[count];
                _labels[r] = new TMP_Text[count];

                for (int c = 0; c < count; c++)
                {
                    _keys[r][c] = MakeImage(rect, "Key", KeyColor);
                    Place(_keys[r][c].rectTransform, edge + c * (each + gap), top + r * (keyHeight + gap), each, keyHeight);

                    _labels[r][c] = MakeText(_keys[r][c].rectTransform, "Label", r < Rows.Length ? 30.0f : 24.0f);
                    _labels[r][c].rectTransform.anchorMin = Vector2.zero;
                    _labels[r][c].rectTransform.anchorMax = Vector2.one;
                    _labels[r][c].rectTransform.sizeDelta = Vector2.zero;
                    if (r == Rows.Length) _labels[r][c].text = "<noparse>" + Bottom[c] + "</noparse>";
                }
            }
        }

        // from the panel's top left corner
        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.0f, 1.0f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static Image MakeImage(Transform parent, string name, Color color)
        {
            GameObject made = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            made.transform.SetParent(parent, false);
            Image image = made.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text MakeText(Transform parent, string name, float size)
        {
            GameObject made = new GameObject(name, typeof(RectTransform));
            made.transform.SetParent(parent, false);
            TextMeshProUGUI text = made.AddComponent<TextMeshProUGUI>();
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }
    }
}
