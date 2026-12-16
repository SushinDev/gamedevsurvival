using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this on the pee particle system. When particles hit a surface it places a decal
    /// there, as long as there aren't already too many decals overlapping that spot.
    /// Decals are permanent, apart from the oldest being removed if MaxTotalDecals is passed.
    /// Requires the particle system's Collision module to be on with "Send Collision Messages" ticked.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class PeeDecalSpawner : MonoBehaviour
    {
        [Header("Decal")]
        [Tooltip("The pee decal prefab that gets spawned where the pee hits")]
        public GameObject DecalPrefab;
        [Tooltip("Optional. Each decal gets one of these materials at random, for variety. Leave empty to use the prefab's own")]
        public Material[] RandomMaterials = new Material[0];
        [Tooltip("How far the decal's origin is pushed into the surface, against the surface normal. 0 puts the origin exactly on the surface")]
        public float SurfaceInset = 0.0f;
        [Tooltip("Moves the hit point from where the particle's centre was down onto the actual surface. Needed for big particles, which otherwise leave the decal floating by about half the particle size")]
        public bool SnapToSurface = true;
        [Tooltip("Spin each decal by a random amount around the surface normal so they don't all look the same")]
        public bool RandomizeRotation = true;

        [Header("Washing")]
        [Tooltip("Tick this on the pee emitter only. Its decals wash away any non-pee decals they land on (poop, vomit, blood), and are never washed away themselves")]
        public bool IsPee = false;
        [Tooltip("Non-pee decals within this distance of a new pee decal are removed")]
        public float WashRadius = 0.4f;

        [Tooltip("Fires within this distance of where pee lands go out")]
        public float DouseRadius = 0.2f;

        [Header("Limits")]
        [Tooltip("Existing decals within this distance of a hit count as overlapping it")]
        public float OverlapRadius = 0.4f;
        [Tooltip("A new decal is only created if fewer than this many existing decals overlap the hit point. Existing decals are never removed because of overlap")]
        public int MaxOverlappingDecals = 2;
        [Tooltip("Most decals allowed in the scene at once. When this is passed the oldest one is removed. Set to 0 for no limit")]
        public int MaxTotalDecals = 300;

        private ParticleSystem _particleSystem;
        private readonly List<ParticleCollisionEvent> _collisionEvents = new List<ParticleCollisionEvent>();
        private readonly List<GameObject> _decals = new List<GameObject>();

        private void Awake()
        {
            _particleSystem = GetComponent<ParticleSystem>();
        }

        private void OnParticleCollision(GameObject other)
        {
            if (DecalPrefab == null) return;

            // forget about any decals that have been destroyed by something else
            _decals.RemoveAll(decal => decal == null);

            int eventCount = _particleSystem.GetCollisionEvents(other, _collisionEvents);

            for (int i = 0; i < eventCount; i++)
            {
                Vector3 point = _collisionEvents[i].intersection;
                Vector3 normal = _collisionEvents[i].normal;
                Collider surface = _collisionEvents[i].colliderComponent as Collider;

                // pee puts out whatever is burning where it lands
                if (IsPee) FireSystem.Douse(point, DouseRadius);

                // only fixed surfaces get decals, not things that can move
                if (!DecalAnchor.IsStaticSurface(surface)) continue;

                if (SnapToSurface)
                {
                    point = FindSurfacePoint(point, normal, surface);
                }

                TryPlaceDecal(point, normal, surface);
            }
        }

        // the collision point Unity reports is where the particle's centre was, which is one particle radius above the surface.
        // big particles (like vomit) would leave the decal floating, so cast back down onto the collider to find the real surface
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

        private void TryPlaceDecal(Vector3 point, Vector3 normal, Collider surface)
        {
            // hitting an edge gives a normal halfway between two faces, which would leave the stain tilted through the corner
            // where it can't be cleaned. no stain there
            if (!DecalAnchor.OnFace(surface, point, ref normal)) return;

            // if enough decals already cover this spot, leave them alone and don't add another
            float sqrRadius = OverlapRadius * OverlapRadius;
            int overlapping = 0;

            for (int i = 0; i < _decals.Count; i++)
            {
                if ((_decals[i].transform.position - point).sqrMagnitude <= sqrRadius)
                {
                    overlapping++;

                    if (overlapping >= MaxOverlappingDecals) return;
                }
            }

            // point the decal's Y axis away from the surface, along the surface normal
            // (straight up on a floor, straight out from the wall on a wall)
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, normal);

            if (RandomizeRotation)
            {
                // spin around the decal's own Y axis, which is the surface normal
                rotation *= Quaternion.Euler(0.0f, Random.Range(0.0f, 360.0f), 0.0f);
            }

            GameObject decal = Instantiate(DecalPrefab, point - normal * SurfaceInset, rotation);
            DecalAnchor.PickMaterial(decal, RandomMaterials);
            DecalAnchor.Attach(decal, surface, normal, IsPee);

            // only when the pee decal is created, so pooping on old pee doesn't wash anything
            if (IsPee) DecalAnchor.WashAway(point, normal, WashRadius);
            _decals.Add(decal);

            // over the total limit, so remove the oldest decal
            if (MaxTotalDecals > 0 && _decals.Count > MaxTotalDecals)
            {
                Destroy(_decals[0]);
                _decals.RemoveAt(0);
            }
        }
    }
}