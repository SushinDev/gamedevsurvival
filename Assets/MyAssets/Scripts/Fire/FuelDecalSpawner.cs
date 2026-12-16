using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// On the flamethrower's stream. Where the burning fuel hits a wall or floor it leaves a burning splash, and an item it
    /// hits catches fire. The particle system's Collision module needs "Send Collision Messages" ticked.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class FuelDecalSpawner : MonoBehaviour
    {
        [Tooltip("The burning splash. Needs a Fuel Decal")]
        public GameObject DecalPrefab;

        private ParticleSystem _particles;
        private readonly List<ParticleCollisionEvent> _events = new List<ParticleCollisionEvent>();
        // shared, so the cap holds across all the copies of the stream
        private static readonly List<FuelDecal> _decals = new List<FuelDecal>();

        private void Awake() { _particles = GetComponent<ParticleSystem>(); }

        private void OnParticleCollision(GameObject other)
        {
            Item item = other.GetComponentInParent<Item>();
            if (item != null)
            {
                FireSystem.Ignite(item);
                return;
            }

            int count = _particles.GetCollisionEvents(other, _events);

            for (int i = 0; i < count; i++)
            {
                Collider surface = _events[i].colliderComponent as Collider;
                if (!DecalAnchor.IsStaticSurface(surface)) continue;

                Vector3 point = _events[i].intersection;
                Vector3 normal = _events[i].normal;

                // the hit is reported a particle's radius off the surface
                if (surface.Raycast(new Ray(point + normal * 0.05f, -normal), out RaycastHit hit, 0.25f)) point = hit.point;
                Place(point, normal, surface);
            }
        }

        private void Place(Vector3 point, Vector3 normal, Collider surface)
        {
            if (DecalPrefab == null || !DecalAnchor.OnFace(surface, point, ref normal)) return;

            _decals.RemoveAll(decal => decal == null || !decal.isActiveAndEnabled);
            FireSettings settings = FireSystem.Settings;

            // too close to one that's burning, from this gun or anything else: that one is topped up instead
            if (FireSystem.TopUpFuel(point, normal)) return;

            // full: the oldest burns out early
            if (_decals.Count >= settings.MaxFuelDecals)
            {
                _decals[0].BurnOut();
                _decals.RemoveAt(0);
            }

            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0.0f, Random.Range(0.0f, 360.0f), 0.0f);
            GameObject made = Instantiate(DecalPrefab, point, rotation);
            DecalAnchor.Attach(made, surface, normal);

            FuelDecal fuel = made.GetComponent<FuelDecal>();
            if (fuel == null) return;
            fuel.Begin(surface, normal, settings.FuelBurnTime, settings.FuelFlameHeight);
            _decals.Add(fuel);
        }
    }
}
