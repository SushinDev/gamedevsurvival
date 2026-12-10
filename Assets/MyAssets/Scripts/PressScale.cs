using UnityEngine;
using UnityEngine.EventSystems;

namespace StarterAssets
{
    /// <summary>
    /// Squashes a button a little while it's pressed down, and lets it spring back when it's released.
    /// The computer adds one to every button on its screen, so there's no need to add it by hand.
    /// The press and release sounds are the computer's Mouse Down and Mouse Up.
    /// </summary>
    public class PressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [Tooltip("Size while pressed, compared to normal")]
        [Range(0.5f, 1.5f)] public float PressedScale = 0.9f;
        [Tooltip("How quickly it squashes and springs back. Higher is snappier")]
        [Min(1.0f)] public float Speed = 30.0f;

        /// <summary>How squashed it is right now, 1 being normal. The computer uses it so the button can still be hit
        /// across its full, unsquashed size.</summary>
        public float CurrentScale => _scale;

        private bool _pressed;
        private float _scale = 1.0f;
        private Vector3 _baseScale = Vector3.one;
        private bool _baseSet;

        private void Awake() { RememberBase(); }

        private void RememberBase()
        {
            if (_baseSet) return;
            _baseScale = transform.localScale;
            _baseSet = true;
        }

        public void OnPointerDown(PointerEventData eventData) { RememberBase(); _pressed = true; }
        public void OnPointerUp(PointerEventData eventData) { _pressed = false; }

        private void OnDisable()
        {
            // switched off mid press (the screen changed): come back at normal size
            _pressed = false;
            _scale = 1.0f;
            if (_baseSet) transform.localScale = _baseScale;
        }

        private void LateUpdate()
        {
            float target = _pressed ? PressedScale : 1.0f;
            if (Mathf.Approximately(_scale, target)) return;

            _scale = Mathf.MoveTowards(_scale, target, Speed * Mathf.Abs(1.0f - PressedScale) * Time.unscaledDeltaTime);
            transform.localScale = _baseScale * _scale;
        }
    }
}
