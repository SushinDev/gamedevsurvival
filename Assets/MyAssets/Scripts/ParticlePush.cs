using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this on a particle system (like the pee stream). Each particle that hits a Rigidbody pushes it,
    /// in the direction the particle was travelling. Requires the Collision module with "Send Collision Messages" ticked.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class ParticlePush : MonoBehaviour
    {
        [Tooltip("Force applied for each particle hit, scaled by the particle's speed. Raise it to push heavier things")]
        public float ForcePerHit = 0.5f;
        [Tooltip("Rigidbodies heavier than this barely move and are skipped. 0 for no limit")]
        public float MaxMass = 0.0f;
        [Tooltip("Which kind of force. Impulse is a single push per hit, independent of frame rate")]
        public ForceMode Mode = ForceMode.Impulse;

        [Tooltip("Damage each particle that hits a rat does to it")]
        public float RatDamagePerHit = 1.0f;

        private ParticleSystem _particleSystem;
        private readonly List<ParticleCollisionEvent> _events = new List<ParticleCollisionEvent>();

        private void Awake()
        {
            _particleSystem = GetComponent<ParticleSystem>();
        }

        private void OnParticleCollision(GameObject other)
        {
            int count = _particleSystem.GetCollisionEvents(other, _events);

            // one damage per particle that hits
            CritterBrain rat = other.GetComponentInParent<CritterBrain>();
            if (rat != null && RatDamagePerHit > 0.0f) rat.Damage(RatDamagePerHit * count);

            Rigidbody body = other.GetComponentInParent<Rigidbody>();
            if (body == null || body.isKinematic) return;
            if (MaxMass > 0.0f && body.mass > MaxMass) return;

            for (int i = 0; i < count; i++)
            {
                // velocity is the particle's velocity at the moment it hit
                body.AddForceAtPosition(_events[i].velocity * ForcePerHit, _events[i].intersection, Mode);
            }
        }
    }
}
