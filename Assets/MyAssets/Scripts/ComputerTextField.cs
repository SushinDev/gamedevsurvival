using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>
    /// A text box for the computer screen. Click it with the computer's cursor, then type. Enter submits, Tab moves to NextField, clicking
    /// anywhere else stops typing. Unity's own input field relies on the real mouse, which the computer doesn't use,
    /// so this reads the keyboard itself. While it has focus, the pee and poop keys are ignored (see KeyboardCaptured).
    /// </summary>
    public class ComputerTextField : Selectable, IPointerClickHandler, OnScreenKeyboard.ITarget
    {
        [Tooltip("The text that shows what was typed")]
        public TMP_Text Text;
        [Tooltip("Shown in grey while the box is empty")]
        public string Placeholder = "Type here...";
        [Tooltip("Most characters that can be typed. 0 means no limit")]
        [Min(0)] public int MaxLength = 24;
        public Color TextColor = Color.white;
        public Color PlaceholderColor = new Color(1f, 1f, 1f, 0.4f);

        /// <summary>The field being typed into, or null.</summary>
        public static ComputerTextField Focused { get; private set; }

        /// <summary>True while something is being typed, so keyboard shortcuts like pee and poop should be ignored.</summary>
        public static bool KeyboardCaptured => Focused != null;

        /// <summary>Raised when Enter is pressed while typing, with the text.</summary>
        public event Action<string> OnSubmitted;

        /// <summary>The box Tab moves to. Set by whatever owns the boxes, like the game making app.</summary>
        public ComputerTextField NextField { get; set; }

        private string _value = "";
        private float _backspaceRepeat;
        private int _focusedFrame = -1;

        public string Value
        {
            get => _value;
            set { _value = value ?? ""; Refresh(); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Focused = null; }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (Keyboard.current != null) Keyboard.current.onTextInput += HandleTextInput;
            Refresh();
        }

        protected override void OnDisable()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput -= HandleTextInput;
            if (Focused == this) Unfocus();
            base.OnDisable();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!IsInteractable()) return;
            Focus();
            if (InputMode.IsController) OnScreenKeyboard.Open(this);
        }

        public void Focus()
        {
            // the key that moved focus here (Enter or Tab) mustn't be read again by this box in the same frame
            _focusedFrame = Time.frameCount;
            ComputerTextField old = Focused;
            Focused = this;
            if (old != null && old != this) old.Refresh();   // takes its caret away
            Refresh();
            // a phone has no keys, so however a box gets picked, the keyboard comes with it
            if (InputMode.IsTouch) OnScreenKeyboard.Open(this);
        }

        public static void Unfocus()
        {
            ComputerTextField old = Focused;
            Focused = null;
            if (old != null) old.Refresh();
        }

        private void HandleTextInput(char c)
        {
            if (Focused != this || !IsInteractable() || PauseMenu.InputBlocked) return;
            if (char.IsControl(c)) return; // backspace and enter are handled in Update
            TypeCharacter(c);
        }

        private void TypeCharacter(char c)
        {
            if (MaxLength > 0 && _value.Length >= MaxLength) return;

            // fully drunk, vowels sometimes come out wrong
            _value += DrunkEffects.Slur(c);
            Refresh();
            PlayTerminalSound(t => t.KeyTyped, "Key Typed");
        }

        // -------------------------------------
        // The on screen keyboard, for controllers

        string OnScreenKeyboard.ITarget.Typed => _value;
        bool OnScreenKeyboard.ITarget.StillTyping => Focused == this && isActiveAndEnabled && IsInteractable();
        void OnScreenKeyboard.ITarget.Type(char c) => TypeCharacter(c);
        void OnScreenKeyboard.ITarget.Backspace() => Backspace();
        void OnScreenKeyboard.ITarget.Cancel() => Unfocus();

        // Done is the same as Enter. if that moved typing to another box, the keyboard follows it there
        bool OnScreenKeyboard.ITarget.Done()
        {
            PlayTerminalSound(t => t.Submit, "Submit");
            OnSubmitted?.Invoke(_value);

            if (Focused != null && Focused != this)
            {
                OnScreenKeyboard.Open(Focused);
                return true;
            }

            if (Focused == this) Unfocus();
            return false;
        }

        // the typing sounds live on the computer this text box is on, so every box on it sounds the same
        private ComputerTerminal _terminal;

        private void PlayTerminalSound(Func<ComputerTerminal, SoundEvent> pick, string label)
        {
            if (_terminal == null) _terminal = FindTerminal();
            if (_terminal != null) _terminal.PlaySound(pick(_terminal), label);
        }

        private ComputerTerminal FindTerminal()
        {
            ComputerTerminal parent = GetComponentInParent<ComputerTerminal>();
            if (parent != null) return parent;

            foreach (ComputerTerminal terminal in FindObjectsByType<ComputerTerminal>(FindObjectsSortMode.None))
            {
                if (terminal.ScreenCanvas != null && transform.IsChildOf(terminal.ScreenCanvas.transform)) return terminal;
            }

            return null;
        }

        private void Update()
        {
            if (Focused != this || PauseMenu.InputBlocked) return;

            if (!IsInteractable())
            {
                Unfocus();
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            // backspace repeats while held, after a short wait
            if (keyboard.backspaceKey.wasPressedThisFrame)
            {
                Backspace();
                _backspaceRepeat = 0.4f;
            }
            else if (keyboard.backspaceKey.isPressed)
            {
                _backspaceRepeat -= Time.deltaTime;
                if (_backspaceRepeat <= 0.0f)
                {
                    Backspace();
                    _backspaceRepeat = 0.05f;
                }
            }

            bool justFocused = _focusedFrame == Time.frameCount;

            if (!justFocused && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
            {
                PlayTerminalSound(t => t.Submit, "Submit");
                OnSubmitted?.Invoke(_value);
            }
            else if (!justFocused && keyboard.tabKey.wasPressedThisFrame && NextField != null && NextField.IsInteractable() &&
                     NextField.isActiveAndEnabled)
            {
                NextField.Focus();
            }

            // blink the caret
            Refresh();
        }

        private void Backspace()
        {
            if (_value.Length == 0) return;
            _value = _value.Substring(0, _value.Length - 1);
            Refresh();
            PlayTerminalSound(t => t.Backspace, "Backspace");
        }

        private void Refresh()
        {
            if (Text == null) return;

            bool focused = Focused == this;
            bool caret = focused && Mathf.Repeat(Time.unscaledTime, 1.0f) < 0.5f;

            if (_value.Length == 0 && !focused)
            {
                Text.text = Placeholder;
                Text.color = PlaceholderColor;
            }
            else
            {
                // the caret is drawn clear when hidden, so the text doesn't jump about as it blinks
                Text.text = TMP_EscapedText(_value) + (caret ? "|" : "<color=#0000>|</color>");
                Text.color = TextColor;
            }
        }

        // stops typed < and > from being read as rich text tags
        private static string TMP_EscapedText(string text) => text.Replace("<", "<noparse><</noparse>");
    }
}
