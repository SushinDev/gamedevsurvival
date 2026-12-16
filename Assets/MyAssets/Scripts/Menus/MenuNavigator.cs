using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>
    /// Moves a controller round a flat menu, like the pause and settings screens. Stick or d-pad picks a button or a
    /// whole settings row, left and right changes the row's value, and A presses.
    /// </summary>
    public class MenuNavigator
    {
        private readonly Transform _root;
        private readonly SelectionFrame _frame;
        private readonly MenuRepeat _repeat = new MenuRepeat();
        private readonly List<Component> _items = new List<Component>();   // a Button, SliderRow or OptionRow
        private Component _current;
        private int _shownFrame = -1;

        public MenuNavigator(Transform root)
        {
            _root = root;
            _frame = SelectionFrame.Create(root);
        }

        public void Hide()
        {
            _frame.Show(null);
            _shownFrame = -1;
        }

        /// <summary>Moves the outline straight to something.</summary>
        public void Pick(Component item) => _current = item;

        public void Update(Transform screen)
        {
            Vector2Int step = _repeat.Read();
            Find(screen);

            // a new screen or tab starts at its top. the press that got here mustn't also press it
            bool fresh = _shownFrame < 0 || _current == null || !_items.Contains(_current);
            if (fresh)
            {
                _current = TopItem();
                _shownFrame = Time.frameCount;
            }

            Gamepad pad = Gamepad.current;
            if (_current != null && !fresh && pad != null)
            {
                if (step.x != 0 && _current is SliderRow slider) Slide(slider, step.x);
                else if (step.x != 0 && _current is OptionRow option) Press(step.x < 0 ? option.Previous : option.Next);
                else if (step != Vector2Int.zero) _current = Neighbour(step) ?? _current;
                else if (pad.buttonSouth.wasPressedThisFrame)
                {
                    if (_current is Button button) Press(button);
                    else if (_current is OptionRow row) Press(row.Next);
                }
            }

            _frame.Show(_current != null ? (RectTransform)_current.transform : null);
        }

        private static void Press(Button button)
        {
            if (button != null && button.IsInteractable()) button.onClick.Invoke();
        }

        private static void Slide(SliderRow row, int direction)
        {
            Slider slider = row.Slider;
            if (slider == null || !slider.IsInteractable()) return;
            float step = (slider.maxValue - slider.minValue) / 20.0f;
            if (slider.wholeNumbers) step = Mathf.Max(1.0f, Mathf.Round(step));
            slider.value += step * direction;
        }

        private void Find(Transform screen)
        {
            _items.Clear();
            foreach (SliderRow row in screen.GetComponentsInChildren<SliderRow>()) _items.Add(row);
            foreach (OptionRow row in screen.GetComponentsInChildren<OptionRow>())
            {
                if (row.Group == null || row.Group.interactable) _items.Add(row);
            }
            foreach (Button button in screen.GetComponentsInChildren<Button>())
            {
                // a row's own arrows are worked with left and right, not picked one by one
                if (button.IsInteractable() && button.GetComponentInParent<OptionRow>() == null) _items.Add(button);
            }
        }

        private Vector2 CentreOf(Component item)
        {
            RectTransform rect = (RectTransform)item.transform;
            return _root.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
        }

        private Component TopItem()
        {
            Component best = null;
            float bestScore = float.MinValue;
            foreach (Component item in _items)
            {
                // highest first, then leftmost
                Vector2 at = CentreOf(item);
                float score = at.y * 1000.0f - at.x;
                if (score > bestScore) { best = item; bestScore = score; }
            }
            return best;
        }

        // the nearest thing that way. going up or down, rows count before how far off to the side they are
        private Component Neighbour(Vector2Int step)
        {
            Vector2 start = CentreOf(_current);
            Vector2 direction = step;
            Component best = null;
            float bestScore = float.MaxValue;

            foreach (Component item in _items)
            {
                if (item == _current) continue;

                Vector2 to = CentreOf(item) - start;
                float along = Vector2.Dot(to, direction);
                if (along <= 1.0f) continue;

                float across = Mathf.Abs(to.x * direction.y - to.y * direction.x);
                float score = along + across * (step.y != 0 ? 0.2f : 2.0f);
                if (score < bestScore) { best = item; bestScore = score; }
            }
            return best;
        }
    }
}
