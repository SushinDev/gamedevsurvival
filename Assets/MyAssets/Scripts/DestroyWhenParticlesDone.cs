using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this on the root of a one-shot effect (like DestroyedItem). Once every particle system on it and its children has
    /// finished playing and its last particle has faded, the whole object is destroyed.
    /// </summary>
    public class DestroyWhenParticlesDone : MonoBehaviour
    {
        [Tooltip("Destroyed after this many seconds even if something is still playing (a looping system, say). 0 = never")]
        [Min(0.0f)] public float MaxLifetime = 10.0f;

        private ParticleSystem[] _systems;
        private float _age;

        private void Awake()
        {
            _systems = GetComponentsInChildren<ParticleSystem>(true);
        }

        private void Update()
        {
            _age += Time.deltaTime;

            if (MaxLifetime > 0.0f && _age >= MaxLifetime)
            {
                Destroy(gameObject);
                return;
            }

            // a frame to start playing first, so it isn't gone before it began
            if (_age < 0.1f) return;

            for (int i = 0; i < _systems.Length; i++)
            {
                if (_systems[i] != null && _systems[i].IsAlive(false)) return;
            }

            Destroy(gameObject);
        }
    }
}
