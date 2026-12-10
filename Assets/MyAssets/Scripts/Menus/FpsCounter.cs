using TMPro;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>Shows frames per second, averaged over a short time so it's readable. Switched on with Show FPS in the settings.</summary>
    public class FpsCounter : MonoBehaviour
    {
        public TMP_Text Text;
        [Tooltip("Seconds between updates of the number")]
        [Min(0.05f)] public float UpdateInterval = 0.5f;
        public string Format = "{0:0} FPS";

        private float _time;
        private int _frames;

        private void Awake()
        {
            if (Text == null) Text = GetComponentInChildren<TMP_Text>(true);
        }

        private void Update()
        {
            // real time, so it keeps counting while the game is paused
            _time += Time.unscaledDeltaTime;
            _frames++;
            if (_time < UpdateInterval) return;

            if (Text != null) Text.text = string.Format(Format, _frames / _time);
            _time = 0.0f;
            _frames = 0;
        }
    }
}
