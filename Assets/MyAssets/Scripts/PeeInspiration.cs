using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Peeing on things is inspiring: the pee stream hitting an item gives the player some Inspiration, with a popup.
    /// Each item only does it once in a while. Put it on the pee stream, whose particles need Send Collision Messages ticked
    /// in their Collision module (the same as Makes Items Dirty). Floors, walls and other fixed things don't count.
    /// </summary>
    public class PeeInspiration : MonoBehaviour
    {
        [Tooltip("Inspiration given for peeing on an item")]
        [Min(0.0f)] public float Amount = 1.0f;
        [Tooltip("Seconds before the same item gives Inspiration again. An item that turns dirty from the pee keeps its wait")]
        [Min(0.0f)] public float Cooldown = 30.0f;
        [Tooltip("Whose Inspiration goes up. Found above this object, or in the scene, if left empty")]
        public PlayerStats Stats;

        private void Awake()
        {
            if (Stats == null) Stats = GetComponentInParent<PlayerStats>();
        }

        private void OnParticleCollision(GameObject other)
        {
            if (other == null || Amount <= 0.0f) return;

            Item item = other.GetComponentInParent<Item>();
            if (item == null || Time.time < item.PeeInspirationReadyAt) return;

            if (Stats == null) Stats = FindFirstObjectByType<PlayerStats>();
            if (Stats == null) return;

            item.PeeInspirationReadyAt = Time.time + Cooldown;

            float before = Stats.Inspiration;
            Stats.AddInspiration(Amount);
            StatChangePopup.ShowSince(Stats, StatType.Inspiration, before, true);
        }
    }
}
