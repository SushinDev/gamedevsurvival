using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Turns items it touches into their dirty versions (the item's Dirty Prefab). Put it on the pee stream, whose particles
    /// need Send Collision Messages ticked in their Collision module, and on the poop, which counts bumping into an item.
    /// </summary>
    public class MakesItemsDirty : MonoBehaviour
    {
        [Tooltip("Particles hitting an item make it dirty. For the pee stream")]
        public bool FromParticles = true;
        [Tooltip("This object bumping into an item makes it dirty. For poop")]
        public bool FromCollisions = true;
        [Tooltip("Ignores bumps softer than this, in metres per second, so an item only resting against it stays clean. 0 counts any touch")]
        [Min(0.0f)] public float MinimumBumpSpeed = 0.0f;

        private void OnParticleCollision(GameObject other)
        {
            if (FromParticles) Dirty(other);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!FromCollisions || collision.relativeVelocity.magnitude < MinimumBumpSpeed) return;
            Dirty(collision.gameObject);
        }

        private void Dirty(GameObject other)
        {
            if (other == null) return;

            Item item = other.GetComponentInParent<Item>();
            if (item == null || item.gameObject == gameObject) return;

            item.MakeDirty();
        }
    }
}
