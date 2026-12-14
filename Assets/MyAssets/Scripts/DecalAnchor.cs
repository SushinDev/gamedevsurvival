using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Added to every pee, poop and vomit decal when it is spawned. It remembers the surface the decal was put on and
    /// checks about once a second that the surface is still there. If the surface was destroyed, switched off, started
    /// moving, or the decal is no longer touching it, the decal is deleted so it can't hang in mid air.
    /// Also holds the check that decides which surfaces are allowed to get decals at all.
    /// </summary>
    public class DecalAnchor : MonoBehaviour
    {
        /// <summary>Seconds between checks that the decal is still on its surface.</summary>
        public const float CheckInterval = 1.0f;
        /// <summary>How far (in meters) the decal can be from the surface before it counts as floating.</summary>
        public const float Tolerance = 0.15f;

        private Collider _surface;
        private Vector3 _normal;
        private bool _isPee;

        /// <summary>Which way the surface it's on faces.</summary>
        public Vector3 Normal => _normal;
        /// <summary>True for pee, which other stains never wash away.</summary>
        public bool IsPee => _isPee;

        /// <summary>
        /// True if decals are allowed on this collider. Only fixed surfaces count: nothing with a Rigidbody (so no thrown items,
        /// poops or anything else that can move), nothing the player is made of, and not another decal.
        /// </summary>
        /// <summary>
        /// Gives a newly spawned decal one of these materials at random, on its URP Decal Projector (or its renderer, for a
        /// mesh decal). Empty slots are skipped. With no materials, the decal keeps the one from its prefab.
        /// </summary>
        public static void PickMaterial(GameObject decal, Material[] materials)
        {
            if (decal == null || materials == null || materials.Length == 0) return;

            Material picked = null;
            int found = 0;
            foreach (Material material in materials)
            {
                // pick one of the filled slots evenly, without building a list
                if (material == null) continue;
                found++;
                if (Random.Range(0, found) == 0) picked = material;
            }

            if (picked == null) return;

            var projector = decal.GetComponentInChildren<UnityEngine.Rendering.Universal.DecalProjector>(true);
            if (projector != null)
            {
                projector.material = picked;
                return;
            }

            Renderer renderer = decal.GetComponentInChildren<Renderer>(true);
            if (renderer != null) renderer.sharedMaterial = picked;
        }

        // how far apart, in degrees, a hit's normal and the face under it can be before it counts as hitting an edge
        private const float EdgeAngle = 15.0f;

        /// <summary>
        /// Checks a hit is on a flat face, not an edge or corner, and lines the normal up exactly with that face.
        /// A collision on an edge reports a normal blended between the faces that meet there, so a decal placed with it would sit
        /// tilted through the corner, facing no real surface and impossible to clean. Returns false for those: no decal should go there.
        /// The point isn't moved. A surface that can't be checked counts as fine.
        /// </summary>
        public static bool OnFace(Collider surface, Vector3 point, ref Vector3 normal)
        {
            if (surface == null || normal.sqrMagnitude < 0.0001f) return true;

            // particle hits are reported at the particle's middle, a little off the surface, so the ray reaches a fair way
            const float backOff = 0.05f;
            const float reach = 0.5f;
            normal.Normalize();
            Ray ray = new Ray(point + normal * backOff, -normal);

            // missing the surface altogether means it was only just clipped, on an edge
            if (!surface.Raycast(ray, out RaycastHit hit, backOff + reach)) return false;
            if (Vector3.Angle(hit.normal, normal) > EdgeAngle) return false;

            normal = hit.normal;
            return true;
        }

        public static bool IsStaticSurface(Collider surface)
        {
            if (surface == null) return false;
            if (surface.attachedRigidbody != null) return false;
            if (surface.GetComponentInParent<CharacterController>() != null) return false;
            if (surface.GetComponentInParent<DecalAnchor>() != null) return false;

            return true;
        }

        /// <summary>Call right after spawning a decal. Remembers its surface, and switches off its colliders so nothing lands on top of it.</summary>
        public static void Attach(GameObject decal, Collider surface, Vector3 normal, bool isPee = false)
        {
            // the decal prefabs have box colliders. left on, particles and poops would land on the decal itself, and anything placed
            // there would be floating above the ground
            Collider[] colliders = decal.GetComponentsInChildren<Collider>();

            for (int i = 0; i < colliders.Length; i++)
            {
                colliders[i].enabled = false;
            }

            // some surfaces, like the computer screen, need their decals drawn later to be seen
            DecalsDrawOnTop.Apply(decal, surface);

            DecalAnchor anchor = decal.AddComponent<DecalAnchor>();
            anchor._surface = surface;
            anchor._normal = normal;
            anchor._isPee = isPee;

            // where it covers, for items checking whether they've touched it. decals don't move, so it's worked out once
            anchor._isDirty = decal.GetComponentInParent<Dirt>() != null;
            Renderer shape = decal.GetComponentInChildren<Renderer>();
            anchor._area = shape != null ? shape.bounds : new Bounds(decal.transform.position, Vector3.one * 0.3f);
        }

        private bool _isDirty;
        private Bounds _area;

        /// <summary>True if these bounds (an item's) overlap a decal that counts as dirt, like a poop or vomit splat.</summary>
        public static bool TouchesDirtyDecal(Bounds bounds)
        {
            // a little slack, since something resting on the floor only just reaches the decal
            bounds.Expand(0.04f);

            for (int i = 0; i < _all.Count; i++)
            {
                DecalAnchor decal = _all[i];
                if (decal._isDirty && decal._area.Intersects(bounds)) return true;
            }

            return false;
        }

        private void OnEnable() { _all.Add(this); }
        private void OnDisable() { _all.Remove(this); }

        private static readonly List<DecalAnchor> _all = new List<DecalAnchor>();

        /// <summary>Every stain (decal) in the level right now. Read only: clean them with CleanNear and the like.</summary>
        public static IReadOnlyList<DecalAnchor> All => _all;
        private static readonly List<DecalAnchor> _washed = new List<DecalAnchor>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _all.Clear(); }

        // how closely a decal has to face the same way as the surface being cleaned. looser than pee washing (0.5), so a stain
        // that was placed a bit tilted, like one on a corner, can still be wiped off the face it shows on. still well short of 0,
        // so aiming at a wall doesn't clean the floor beside it
        private const float CleanFacing = 0.3f;

        /// <summary>True if there's a decal of any kind within radius of point on a surface facing the same way, that CleanNear would remove.</summary>
        public static bool AnyNear(Vector3 point, Vector3 normal, float radius)
        {
            float sqrRadius = radius * radius;

            for (int i = 0; i < _all.Count; i++)
            {
                DecalAnchor decal = _all[i];
                if ((decal.transform.position - point).sqrMagnitude <= sqrRadius && Vector3.Dot(decal._normal, normal) >= CleanFacing) return true;
            }

            return false;
        }

        /// <summary>Deletes every decal of any kind within radius of point on a surface facing the same way. Returns how many were removed.</summary>
        public static int CleanNear(Vector3 point, Vector3 normal, float radius)
        {
            float sqrRadius = radius * radius;
            _washed.Clear();

            for (int i = 0; i < _all.Count; i++)
            {
                DecalAnchor decal = _all[i];
                if ((decal.transform.position - point).sqrMagnitude > sqrRadius) continue;
                if (Vector3.Dot(decal._normal, normal) < CleanFacing) continue;

                _washed.Add(decal);
            }

            int count = _washed.Count;

            for (int i = 0; i < count; i++)
            {
                Sparkle(_washed[i].transform.position, _washed[i]._normal);
                Destroy(_washed[i].gameObject);
            }

            return count;
        }

        /// <summary>Plays the Master's Clean Effect (a sparkle) at point, facing out along normal. Does nothing if there's none.</summary>
        public static void Sparkle(Vector3 point, Vector3 normal)
        {
            GameObject effect = GameMaster.Instance != null ? GameMaster.Instance.CleanEffect : null;
            if (effect == null) return;

            if (normal.sqrMagnitude < 0.0001f) normal = Vector3.up;
            // a touch off the surface so it isn't half buried in it
            Instantiate(effect, point + normal.normalized * 0.02f, Quaternion.LookRotation(normal));
        }

        /// <summary>
        /// Deletes every decal of any kind inside a box, given in space's local coordinates (so it turns and scales with it).
        /// Returns how many were removed.
        /// </summary>
        public static int CleanInside(Transform space, Vector3 center, Vector3 size)
        {
            Vector3 half = size * 0.5f;
            _washed.Clear();

            for (int i = 0; i < _all.Count; i++)
            {
                Vector3 local = space.InverseTransformPoint(_all[i].transform.position) - center;
                if (Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z) _washed.Add(_all[i]);
            }

            int count = _washed.Count;

            for (int i = 0; i < count; i++)
            {
                Sparkle(_washed[i].transform.position, _washed[i]._normal);
                Destroy(_washed[i].gameObject);
            }

            return count;
        }

        /// <summary>
        /// Deletes every non-pee decal within radius of point that is on the same kind of surface (facing the same way).
        /// Called when a new pee decal is created, so pee washes away harsher stains. Pee decals are never washed away.
        /// </summary>
        public static void WashAway(Vector3 point, Vector3 normal, float radius)
        {
            float sqrRadius = radius * radius;
            _washed.Clear();

            for (int i = 0; i < _all.Count; i++)
            {
                DecalAnchor decal = _all[i];
                if (decal._isPee) continue;
                if ((decal.transform.position - point).sqrMagnitude > sqrRadius) continue;
                if (Vector3.Dot(decal._normal, normal) < 0.5f) continue;

                _washed.Add(decal);
            }

            for (int i = 0; i < _washed.Count; i++)
            {
                Destroy(_washed[i].gameObject);
            }
        }

        private IEnumerator Start()
        {
            // spread the checks out so they don't all land on the same frame
            yield return new WaitForSeconds(Random.Range(0.0f, CheckInterval));

            while (true)
            {
                if (!IsStillOnSurface())
                {
                    Destroy(gameObject);
                    yield break;
                }

                yield return new WaitForSeconds(CheckInterval);
            }
        }

        private bool IsStillOnSurface()
        {
            if (_surface == null || !_surface.enabled || !_surface.gameObject.activeInHierarchy) return false;
            if (_surface.attachedRigidbody != null) return false;

            // cast from just above the decal down into the surface. a decal that is on it (or sunk into it a little) gets a hit
            float back = 0.1f;
            Ray ray = new Ray(transform.position + _normal * back, -_normal);

            return _surface.Raycast(ray, out RaycastHit hit, back + Tolerance);
        }
    }
}
