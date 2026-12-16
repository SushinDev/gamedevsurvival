using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>
    /// The pause menu's Full Screen button, for the browser version (on PC it hides: Display Mode in Settings does that).
    /// A browser only goes full screen on a click or key press, so it acts as the button is pushed down, which lets Unity
    /// ask as it's let go. A controller's buttons don't count, so it's greyed out while one is being used.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class FullScreenButton : MonoBehaviour, IPointerDownHandler, ISubmitHandler
    {
        public string EnterText = "Full Screen";
        public string ExitText = "Exit Full Screen";
        [Tooltip("Shown, greyed out, while a controller is being used")]
        public string ControllerText = "Full Screen (Mouse)";

        private Button _button;
        private TMP_Text _label;

        private void Awake()
        {
            _button = GetComponent<Button>();
            _label = GetComponentInChildren<TMP_Text>(true);
            if (!GameSettings.IsWeb) gameObject.SetActive(false);
        }

        // read every frame: Esc leaves full screen without the game being told
        private void Update()
        {
            bool controller = InputMode.IsController;
            _button.interactable = !controller;
            if (_label == null) return;

            string text = controller ? ControllerText : Screen.fullScreen ? ExitText : EnterText;
            if (_label.text != text) _label.text = text;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) Toggle();
        }

        public void OnSubmit(BaseEventData eventData) => Toggle();

        private void Toggle()
        {
            if (_button.IsInteractable()) Screen.fullScreen = !Screen.fullScreen;
        }
    }
}
