using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// A splash of burning fuel on a wall or floor. It sets alight any item touching it and hurts the player, then turns into
    /// a burn mark. Washing or cleaning it off (pee, the cleaning spray) puts it out.
    /// </summary>
    public class FuelDecal : MonoBehaviour
    {
        /// <summary>The space the flames take up, for touching items and the player.</summary>
        public Bounds Area { get; private set; }

        public Vector3 Normal => _normal;

        private Vector3 _normal;
        private Collider _surface;
        private ParticleSystem _flames;
        private float _timeLeft;

        public void Begin(Collider surface, Vector3 normal, float seconds, float flameHeight)
        {
            _surface = surface;
            _normal = normal;
            _timeLeft = seconds;

            // a flat box over the splash, a bit inside its edges, as tall as the flames. not the renderer's box, which
            // grows with the splash's random turn
            Renderer shape = GetComponentInChildren<Renderer>();
            float width = shape != null ? shape.transform.lossyScale.x * 0.8f : 0.3f;
            Vector3 flat = Vector3.one - new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
            Bounds area = new Bounds(transform.position, flat * width + (Vector3.one - flat) * 0.05f);
            area.Encapsulate(transform.position + normal * flameHeight);
            Area = area;

            // held off a wall so it isn't half inside it
            _flames = FireSystem.MakeFlames(transform.position + normal * (Mathf.Abs(normal.y) > 0.7f ? 0.02f : 0.15f), 0.6f, false);
        }

        /// <summary>Sprayed again: burns for the full time once more.</summary>
        public void Refresh(float seconds) => _timeLeft = seconds;

        private void Update()
        {
            _timeLeft -= Time.deltaTime;
            if (_timeLeft <= 0.0f) BurnOut();
        }

        /// <summary>Turns into its burn mark now.</summary>
        public void BurnOut()
        {
            if (!enabled) return;
            enabled = false;
            FireSystem.PlaceBurnMark(transform.position, _normal, _surface, 1.0f);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void OnEnable() { FireSystem.Add(this); }

        private void OnDisable()
        {
            // BurnOut switches the script off first, so the object going inactive doesn't call this twice
            FireSystem.Remove(this);
            if (_flames == null) return;

            FireSystem.PutOut(_flames);
            _flames = null;
        }
    }
}
