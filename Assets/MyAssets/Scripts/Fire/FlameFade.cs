using UnityEngine;

namespace StarterAssets
{
    /// <summary>Added to a fire that's gone out: shrinks it away quickly, then removes it.</summary>
    public class FlameFade : MonoBehaviour
    {
        private const float Duration = 0.4f;
        private Vector3 _scale;
        private float _left = Duration;

        private void Awake() { _scale = transform.localScale; }

        private void Update()
        {
            _left -= Time.deltaTime;
            if (_left <= 0.0f) Destroy(gameObject);
            else transform.localScale = _scale * (_left / Duration);
        }
    }
}
