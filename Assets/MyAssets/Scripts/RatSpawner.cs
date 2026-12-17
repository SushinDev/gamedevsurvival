using UnityEngine;
using UnityEngine.AI;

namespace StarterAssets
{
    /// <summary>
    /// A place rats can appear. It doesn't decide when: the RatSpawning script on the Master does that for every spawner at once.
    /// Put this on any number of objects around the house.
    /// </summary>
    public class RatSpawner : MonoBehaviour
    {
        [Tooltip("The rat to spawn when the RatSpawning script has no spawn table to pick from")]
        public GameObject RatPrefab;
        [Tooltip("Rats appear at a random spot within this distance of the spawner. 0 spawns right on it")]
        [Min(0.0f)] public float Radius = 0.0f;
        [Tooltip("How far from that spot to look for floor the rats can walk on")]
        [Min(0.1f)] public float NavMeshSearchDistance = 2.0f;

        [Header("Out Of Sight")]
        [Tooltip("No rat appears where the player can see it: on screen with nothing solid, like a wall, in the way")]
        public bool OnlyWhenUnseen = true;
        [Tooltip("How big a space around the spot has to be out of sight, about the size of a rat")]
        [Min(0.0f)] public float SeenSize = 0.15f;

        /// <summary>True if the last Spawn made nothing only because the player was looking.</summary>
        public bool WasWatched { get; private set; }

        private static readonly RaycastHit[] Hits = new RaycastHit[32];

        private void OnEnable() => RatSpawning.Register(this);
        private void OnDisable() => RatSpawning.Unregister(this);

        /// <summary>
        /// Makes a rat here. Returns null if there's no prefab, no walkable floor nearby, or the player would see it appear.
        /// </summary>
        public GameObject Spawn() => Spawn(null);

        /// <summary>Makes this rat here, or the Rat Prefab if none is given.</summary>
        public GameObject Spawn(GameObject rat)
        {
            WasWatched = false;
            GameObject prefab = rat != null ? rat : RatPrefab;

            if (prefab == null)
            {
                Debug.LogWarning("[RatSpawner] No Rat Prefab set on " + name + ".", this);
                return null;
            }

            Vector2 offset = Radius > 0.0f ? Random.insideUnitCircle * Radius : Vector2.zero;
            Vector3 spot = transform.position + new Vector3(offset.x, 0.0f, offset.y);

            // look on the rats' own NavMesh, not the default humanoid one
            NavMeshQueryFilter filter = new NavMeshQueryFilter { areaMask = NavMesh.AllAreas };
            NavMeshAgent agent = prefab.GetComponent<NavMeshAgent>();
            if (agent != null) filter.agentTypeID = agent.agentTypeID;

            if (!NavMesh.SamplePosition(spot, out NavMeshHit hit, NavMeshSearchDistance, filter))
            {
                Debug.LogWarning("[RatSpawner] " + name + " has no walkable floor within " + NavMeshSearchDistance + "m, so no rat.", this);
                return null;
            }

            if (OnlyWhenUnseen && PlayerCanSee(hit.position))
            {
                WasWatched = true;
                return null;
            }

            Quaternion facing = Quaternion.Euler(0.0f, Random.Range(0.0f, 360.0f), 0.0f);
            GameObject made = Instantiate(prefab, hit.position, facing);
            made.name = prefab.name;
            if (GameMaster.Debugging) Debug.Log("[RatSpawner] " + name + " spawned a rat.", made);
            return made;
        }

        // whether any of a few points around a rat-sized spot on the floor is on screen with a clear line to the camera
        private bool PlayerCanSee(Vector3 floor)
        {
            Camera view = Camera.main;
            if (view == null) return false;

            Vector3 eye = view.transform.position;
            Vector3 middle = floor + Vector3.up * SeenSize;
            Vector3 side = view.transform.right * SeenSize;

            return CanSee(view, eye, middle)
                || CanSee(view, eye, middle + Vector3.up * SeenSize)
                || CanSee(view, eye, middle + side)
                || CanSee(view, eye, middle - side);
        }

        private static bool CanSee(Camera view, Vector3 eye, Vector3 point)
        {
            Vector3 screen = view.WorldToViewportPoint(point);
            if (screen.z <= 0.0f || screen.x < 0.0f || screen.x > 1.0f || screen.y < 0.0f || screen.y > 1.0f) return false;

            Vector3 direction = point - eye;
            float distance = direction.magnitude;
            if (distance < 0.001f) return true;

            int count = Physics.RaycastNonAlloc(eye, direction / distance, Hits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hit = Hits[i].collider;

                // only fixed things hide it: items and other movable things don't, and neither does the player
                if (hit.attachedRigidbody != null) continue;
                if (hit.GetComponentInParent<CharacterController>() != null) continue;

                return false;
            }

            return true;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.8f, 0.4f, 0.1f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, Mathf.Max(Radius, 0.15f));
        }
    }
}
