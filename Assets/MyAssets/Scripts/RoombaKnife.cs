using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// The knife on a knife roomba. Put it on the blade, with a trigger collider: any live rat that touches it dies.
    /// </summary>
    public class RoombaKnife : MonoBehaviour
    {
        [Tooltip("Kills count as the player's, earning the rat's Motivation. Off: the roomba gets no reward for the player")]
        public bool KillsCountForPlayer = false;
        [Tooltip("How hard the body is knocked away, in meters per second")]
        [Min(0.0f)] public float KnockSpeed = 1.5f;

        private void OnTriggerEnter(Collider other) => TryKill(other);
        private void OnTriggerStay(Collider other) => TryKill(other);

        private void TryKill(Collider other)
        {
            if (other.isTrigger) return;
            CritterBrain rat = other.GetComponentInParent<CritterBrain>();
            if (rat == null || rat.IsDead) return;

            Vector3 away = rat.transform.position - transform.position;
            away.y = 0.0f;
            Vector3 knock = away.sqrMagnitude > 0.0001f ? away.normalized * KnockSpeed : Vector3.zero;
            rat.Die(knock, KillsCountForPlayer);
        }
    }
}
