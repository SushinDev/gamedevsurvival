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
        [Tooltip("The rat to spawn")]
        public GameObject RatPrefab;
        [Tooltip("Rats appear at a random spot within this distance of the spawner. 0 spawns right on it")]
        [Min(0.0f)] public float Radius = 0.0f;
        [Tooltip("How far from that spot to look for floor the rats can walk on")]
        [Min(0.1f)] public float NavMeshSearchDistance = 2.0f;

        private void OnEnable() => RatSpawning.Register(this);
        private void OnDisable() => RatSpawning.Unregister(this);

        /// <summary>Makes a rat here. Returns null if there's no prefab or no walkable floor nearby.</summary>
        public GameObject Spawn()
        {
            if (RatPrefab == null)
            {
                Debug.LogWarning("[RatSpawner] No Rat Prefab set on " + name + ".", this);
                return null;
            }

            Vector2 offset = Radius > 0.0f ? Random.insideUnitCircle * Radius : Vector2.zero;
            Vector3 spot = transform.position + new Vector3(offset.x, 0.0f, offset.y);

            // look on the rats' own NavMesh, not the default humanoid one
            NavMeshQueryFilter filter = new NavMeshQueryFilter { areaMask = NavMesh.AllAreas };
            NavMeshAgent agent = RatPrefab.GetComponent<NavMeshAgent>();
            if (agent != null) filter.agentTypeID = agent.agentTypeID;

            if (!NavMesh.SamplePosition(spot, out NavMeshHit hit, NavMeshSearchDistance, filter))
            {
                Debug.LogWarning("[RatSpawner] " + name + " has no walkable floor within " + NavMeshSearchDistance + "m, so no rat.", this);
                return null;
            }

            Quaternion facing = Quaternion.Euler(0.0f, Random.Range(0.0f, 360.0f), 0.0f);
            GameObject rat = Instantiate(RatPrefab, hit.position, facing);
            rat.name = RatPrefab.name;
            if (GameMaster.Debugging) Debug.Log("[RatSpawner] " + name + " spawned a rat.", rat);
            return rat;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.8f, 0.4f, 0.1f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, Mathf.Max(Radius, 0.15f));
        }
    }
}
