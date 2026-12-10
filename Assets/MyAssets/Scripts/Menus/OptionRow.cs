using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>A settings row that steps through a list of choices with arrow buttons, like "&lt; Medium &gt;".</summary>
    public class OptionRow : MonoBehaviour
    {
        public TMP_Text Label;
        public TMP_Text Value;
        public Button Previous;
        public Button Next;
        [Tooltip("Faded and locked when the row doesn't apply right now")]
        public CanvasGroup Group;

        /// <summary>Fires with the new choice's number when the player changes it.</summary>
        public event Action<int> Changed;

        private string[] _options = new string[0];
        public int Index { get; private set; }

        private void Awake()
        {
            if (Previous != null) Previous.onClick.AddListener(() => Step(-1));
            if (Next != null) Next.onClick.AddListener(() => Step(1));
        }

        /// <summary>Sets the choices and which is picked, without firing Changed.</summary>
        public void Show(string[] options, int index)
        {
            _options = options ?? new string[0];
            Index = _options.Length > 0 ? Mathf.Clamp(index, 0, _options.Length - 1) : 0;
            Refresh();
        }

        public void SetInteractable(bool interactable)
        {
            if (Group != null)
            {
                Group.alpha = interactable ? 1.0f : 0.4f;
                Group.interactable = interactable;
            }
        }

        private void Step(int direction)
        {
            if (_options.Length == 0) return;
            Index = (Index + direction + _options.Length) % _options.Length;
            Refresh();
            Changed?.Invoke(Index);
        }

        private void Refresh()
        {
            if (Value != null) Value.text = _options.Length > 0 ? _options[Index] : "-";
        }
    }
}
