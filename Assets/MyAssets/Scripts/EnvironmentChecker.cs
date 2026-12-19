using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this on the sphere around the player (its SphereCollider sets the range). Every few seconds it counts the dirt
    /// (pee, poop, vomit and blood decals, and poop objects) inside the sphere that the player can see, and sets
    /// the player's Environment to 100 minus DirtPenalty for each one.
    /// Dirt registers itself with Register / Unregister, so the sphere doesn't need it to have a collider.
    /// </summary>
    public class EnvironmentChecker : MonoBehaviour
    {
        [Tooltip("The player's stats. Found in the parents if left empty")]
        public PlayerStats Stats;
        [Tooltip("Seconds between checks")]
        public float CheckInterval = 1.0f;

        [Header("Visibility")]
        [Tooltip("Only count dirt the player has a clear line to. Walls between the player and the dirt block it")]
        public bool RequireLineOfSight = true;
        [Tooltip("Where the line starts, relative to this object. Raise it to roughly eye height if the sphere is at the feet")]
        public Vector3 LineStartOffset = Vector3.zero;
        [Tooltip("The line ends this far off the dirt's surface, so the floor or wall it sits on doesn't block it")]
        public float SurfaceLift = 0.1f;
        [Tooltip("What can block the line. Only fixed, solid things block it, never triggers, items or the player")]
        public LayerMask BlockingLayers = ~0;

        // every piece of dirt and how much Environment it costs. set on the spawners that make the dirt
        private static readonly Dictionary<Transform, float> _dirt = new Dictionary<Transform, float>();
        private static readonly RaycastHit[] _hits = new RaycastHit[32];

        private SphereCollider _sphere;
        private float _timer;

        public static void Register(Transform dirt, float penalty) { if (dirt != null) _dirt[dirt] = penalty; }

        /// <summary>The dirt in the whole house added up: every piece's Environment penalty, seen or not.</summary>
        public static float TotalDirt
        {
            get
            {
                float total = 0.0f;
                foreach (KeyValuePair<Transform, float> entry in _dirt)
                {
                    if (entry.Key != null && entry.Key.gameObject.activeInHierarchy) total += Penalty(entry.Key, entry.Value);
                }
                return total;
            }
        }
        public static void Unregister(Transform dirt) { _dirt.Remove(dirt); }

        /// <summary>How much trash lying in a trash zone counts, out of its usual penalty.</summary>
        public const float TrashZoneShare = 0.5f;

        private static float Penalty(Transform dirt, float penalty) => TrashZone.Holds(dirt) ? penalty * TrashZoneShare : penalty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _dirt.Clear();
        }

        private void Awake()
        {
            _sphere = GetComponent<SphereCollider>();
            if (Stats == null) Stats = GetComponentInParent<PlayerStats>();
        }

        private void Update()
        {
            // passed out: the environment is left as it was until they wake up
            if (Stats != null && Stats.Frozen) return;

            _timer -= Time.deltaTime;
            if (_timer > 0.0f) return;

            _timer = CheckInterval;
            Check();
        }

        /// <summary>Counts the visible dirt now and updates the player's Environment.</summary>
        public void Check()
        {
            if (Stats == null) return;

            // world space range, so scaling the player or the sphere is accounted for
            float radius = 1.0f;
            Vector3 center = transform.position;

            if (_sphere != null)
            {
                Vector3 scale = transform.lossyScale;
                radius = _sphere.radius * Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z));
                center = transform.TransformPoint(_sphere.center);
            }

            Vector3 start = center + transform.TransformVector(LineStartOffset);
            float sqrRadius = radius * radius;
            float total = 0.0f;

            foreach (KeyValuePair<Transform, float> entry in _dirt)
            {
                Transform dirt = entry.Key;
                if (dirt == null) continue;
                if ((dirt.position - center).sqrMagnitude > sqrRadius) continue;
                if (RequireLineOfSight && !CanSee(start, dirt)) continue;

                total += Penalty(dirt, entry.Value);
            }

            Stats.Environment = PlayerStats.MaxValue - total;
        }

        private bool CanSee(Vector3 start, Transform dirt)
        {
            // decals face away from their surface along their Y axis, so lift along it. poop objects have no surface, so lift upwards
            Vector3 up = dirt.GetComponent<DecalAnchor>() != null ? dirt.up : Vector3.up;
            Vector3 end = dirt.position + up * SurfaceLift;

            Vector3 direction = end - start;
            float distance = direction.magnitude;
            if (distance < 0.001f) return true;

            int hitCount = Physics.RaycastNonAlloc(start, direction / distance, _hits, distance, BlockingLayers, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hitCount; i++)
            {
                Collider hit = _hits[i].collider;

                if (hit.attachedRigidbody != null) continue;                         // items, poops and other movable things don't block
                if (hit.GetComponentInParent<CharacterController>() != null) continue; // neither does the player
                if (hit.transform.IsChildOf(dirt)) continue;

                return false;
            }

            return true;
        }
    }
}
