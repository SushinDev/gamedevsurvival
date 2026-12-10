using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>A settings row with a slider and its value written next to it.</summary>
    public class SliderRow : MonoBehaviour
    {
        public TMP_Text Label;
        public Slider Slider;
        public TMP_Text Value;
        [Tooltip("How the value is written. {0} is the value, e.g. {0:0}% or {0:0.00}x")]
        public string Format = "{0:0}";
        [Tooltip("The value is multiplied by this before it's written, e.g. 100 to show 0-1 as a percentage")]
        public float DisplayMultiplier = 1.0f;

        /// <summary>Fires with the new value when the player moves the slider.</summary>
        public event Action<float> Changed;

        private bool _showing;

        private void Awake()
        {
            if (Slider != null) Slider.onValueChanged.AddListener(OnSlider);
        }

        /// <summary>Sets the range and value, without firing Changed.</summary>
        public void Show(float min, float max, float value, bool wholeNumbers = false)
        {
            if (Slider == null) return;
            _showing = true;
            Slider.wholeNumbers = wholeNumbers;
            Slider.minValue = min;
            Slider.maxValue = max;
            Slider.value = value;
            _showing = false;
            Refresh();
        }

        private void OnSlider(float value)
        {
            Refresh();
            if (!_showing) Changed?.Invoke(value);
        }

        private void Refresh()
        {
            if (Value != null && Slider != null) Value.text = string.Format(Format, Slider.value * DisplayMultiplier);
        }
    }
}
