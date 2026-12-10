using UnityEngine;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>
    /// A small button that empties a computer text box in one click, so the player doesn't have to backspace it all.
    /// Put it on a Button, usually a child sitting at the right end of the box. It hides itself while the box is empty
    /// or locked.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class ClearFieldButton : MonoBehaviour
    {
        [Tooltip("The box it empties. Found in the parents if left empty")]
        public ComputerTextField Field;
        [Tooltip("Puts the typing cursor in the box after emptying it, ready for something new")]
        public bool FocusAfterClearing = true;

        private Button _button;
        private Graphic[] _graphics;
        private bool _shown = true;

        private void Awake()
        {
            _button = GetComponent<Button>();
            _graphics = GetComponentsInChildren<Graphic>(true);
            if (Field == null) Field = GetComponentInParent<ComputerTextField>();
            _button.onClick.AddListener(Clear);
        }

        public void Clear()
        {
            if (Field == null || !Field.IsInteractable()) return;

            Field.Value = "";
            if (FocusAfterClearing) Field.Focus();
        }

        private void Update()
        {
            bool show = Field != null && Field.IsInteractable() && Field.Value.Length > 0;
            if (show == _shown) return;

            // hidden rather than switched off, so this keeps checking
            _shown = show;
            _button.interactable = show;
            foreach (Graphic graphic in _graphics) graphic.enabled = show;
        }
    }
}
