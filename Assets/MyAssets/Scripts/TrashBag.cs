using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this next to Item and a UsageMeter on a trash bag. Using it while aiming at a piece of trash (an item with a Dirt
    /// component: poop, used paper towels, old bills, dead rats, dirty food) bins it for good. Each piece is a tick of the
    /// UsageMeter, which swells the bag and swaps it for the full bag once it's taken Capacity items. Each piece also gives
    /// the player Motivation Per Item.
    /// Using it while aiming at nothing that's trash does nothing, costs nothing and makes no sound.
    /// </summary>
    [RequireComponent(typeof(Item))]
    [RequireComponent(typeof(UsageMeter))]
    public class TrashBag : MonoBehaviour, IUsable, IUseCanMiss, IUsedOnAimedThing
    {
        [Tooltip("How far away the player can bag things")]
        [Min(0.1f)] public float Reach = 3.0f;
        [Tooltip("Motivation the player gains for each piece of trash bagged. 0 for none")]
        public float MotivationPerItem = 3.0f;
        [Tooltip("Pops up the Motivation gained beside its bar (needs a StatChangePopup on the HUD)")]
        public bool ShowPopup = true;

        /// <summary>Whether the last use bagged anything.</summary>
        public bool LastUseWorked { get; private set; }

        private Item _item;
        private UsageMeter _meter;

        private void Awake()
        {
            _item = GetComponent<Item>();
            _meter = GetComponent<UsageMeter>();
        }

        /// <summary>Whether it's aimed at a piece of trash it could bin right now.</summary>
        public bool CanUseNow => _meter != null && !_meter.IsFinished && IsTrash(AimedItem.Find(_item, Reach));

        public void OnUse(PlayerStats user)
        {
            LastUseWorked = false;
            if (_meter.IsFinished) return;

            Item target = AimedItem.Find(_item, Reach);
            if (target == null || !IsTrash(target)) return;

            LastUseWorked = true;
            target.gameObject.SetActive(false);
            Destroy(target.gameObject);
            _meter.Tick();

            if (user != null && MotivationPerItem != 0.0f)
            {
                float before = user.Motivation;
                user.AddMotivation(MotivationPerItem);
                if (ShowPopup) StatChangePopup.ShowSince(user, StatType.Motivation, before);
            }
        }

        /// <summary>
        /// Things that count as trash: anything with a Dirt component, but never another bag, a crate, a live critter, or an
        /// item with Can Be Bagged unticked.
        /// </summary>
        public static bool IsTrash(Item item)
        {
            if (item == null || !item.CanBeBagged || item.AsCrate != null) return false;
            if (item.GetComponent<TrashBag>() != null || item.GetComponent<CritterBrain>() != null) return false;
            return item.GetComponent<Dirt>() != null;
        }
    }
}
