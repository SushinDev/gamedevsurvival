using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Goes on a dead critter that a necromancer can bring back. Zombie is the live critter it becomes: the necromancer
    /// walks up to it like a rat goes for food, casts for its Eat Time, and the corpse is swapped for the zombie.
    /// A dead critter without this is left alone by necromancers.
    /// </summary>
    [RequireComponent(typeof(Item))]
    public class Resurrectable : MonoBehaviour
    {
        [Tooltip("What it comes back as")]
        public GameObject Zombie;
    }
}
