using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this on the pee particle system (next to PeeDecalSpawner). When a pee particle hits a surface,
    /// it moves the splash particle system to the hit point, points it away from the surface and emits a few particles.
    /// Requires the pee particle system's Collision module to be on with "Send Collision Messages" ticked.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class PeeSplash : MonoBehaviour
    {
        [Tooltip("The splash particle system. Keep it in the scene on its own (not a child of the player), with Simulation Space set to World")]
        public ParticleSystem SplashParticles;
        [Tooltip("How many splash particles are emitted each time a pee particle hits a surface")]
        public int ParticlesPerHit = 2;
        [Tooltip("Moves the hit point from where the particle's centre was down onto the actual surface, so big particles don't start the splash in mid air")]
        public bool SnapToSurface = true;
        [Tooltip("How far the splash sits off the surface, so it doesn't start inside the wall or floor")]
        public float SurfaceOffset = 0.02f;

        private ParticleSystem _particleSystem;
        private readonly List<ParticleCollisionEvent> _collisionEvents = new List<ParticleCollisionEvent>();

        private void Awake()
        {
            _particleSystem = GetComponent<ParticleSystem>();
        }

        private void Start()
        {
            if (SplashParticles == null) Debug.LogWarning("PeeSplash: no Splash Particles assigned.", this);
        }

        private void OnParticleCollision(GameObject other)
        {
            if (SplashParticles == null) return;

            int eventCount = _particleSystem.GetCollisionEvents(other, _collisionEvents);
            Transform splash = SplashParticles.transform;

            for (int i = 0; i < eventCount; i++)
            {
                Vector3 point = _collisionEvents[i].intersection;
                Vector3 normal = _collisionEvents[i].normal;

                if (SnapToSurface)
                {
                    point = FindSurfacePoint(point, normal, _collisionEvents[i].colliderComponent as Collider);
                }

                // move the splash to the hit and point its forward (Z) axis away from the surface,
                // then emit. The splash system's Shape module decides how the particles spread out
                splash.SetPositionAndRotation(point + normal * SurfaceOffset, Quaternion.LookRotation(normal));
                SplashParticles.Emit(ParticlesPerHit);
            }
        }

        // the collision point Unity reports is where the particle's centre was, which is one particle radius above the surface.
        // cast back down onto the collider to find the real surface, so the splash starts on it for big particles too
        private Vector3 FindSurfacePoint(Vector3 point, Vector3 normal, Collider surface)
        {
            if (surface == null) return point;

            float maxRadius = _particleSystem.main.startSize.constantMax * 0.5f * _particleSystem.collision.radiusScale;
            float backOff = 0.05f;
            Ray ray = new Ray(point + normal * backOff, -normal);

            if (surface.Raycast(ray, out RaycastHit hit, backOff + maxRadius * 2.0f + 0.1f))
            {
                return hit.point;
            }

            return point;
        }
    }
}