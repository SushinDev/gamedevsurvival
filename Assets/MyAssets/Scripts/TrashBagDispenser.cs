using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this on the trash bag dispenser (or a parent of its collider). It's fixed in place, like the mailbox. Pressing
    /// the pickup key on it with empty hands takes the price of a trash bag and puts a fresh one in the player's hand.
    /// It never runs out. Without enough money it plays Cant Afford Sound and gives nothing.
    /// </summary>
    public class TrashBagDispenser : MonoBehaviour, IInteractable
    {
        public string Name = "Trash Bag Dispenser";
        [Tooltip("Shown next to the pickup key. {price} is the price")]
        public string TakePrompt = "Take trash bag ({price})";
        [Tooltip("Shown instead while the player can't afford one. {price} is the price")]
        public string CantAffordPrompt = "Can't afford a trash bag ({price})";

        [Header("Bag")]
        [Tooltip("What it hands out")]
        public GameObject BagPrefab;
        [Tooltip("Optional. Where the bag appears before it flies to the player's hand. The middle of the dispenser if left empty")]
        public Transform SpawnPoint;

        [Header("Price")]
        [Tooltip("Optional. The phone's shop. If it sells something called Shop Item Name, that price is used, so the two always match. " +
                 "Found in the scene if left empty")]
        public StoreApp Shop;
        public string ShopItemName = "Trash Bag";
        [Tooltip("Used when the shop doesn't sell Shop Item Name")]
        [Min(0.0f)] public float Price = 10.0f;
        [Tooltip("Shown next to the money on the HUD when a bag is bought")]
        public string MoneyNote = "Trash bag";

        [Header("Sounds")]
        [Tooltip("Plays the sounds here. Plays from the pool at the dispenser if left empty")]
        public AudioSource Audio;
        public SoundEvent TakeSound = new SoundEvent();
        public SoundEvent CantAffordSound = new SoundEvent();

        private PlayerStats _stats;
        private MoneyDisplay _moneyDisplay;

        public string InteractName => Name;

        public string InteractPrompt
        {
            get
            {
                float price = CurrentPrice;
                string text = CanAfford(price) ? TakePrompt : CantAffordPrompt;
                return text.Replace("{price}", PlayerStats.WholeDollars(price, "${0:0}"));
            }
        }

        /// <summary>The shop's price for a trash bag, or Price if the shop doesn't sell one.</summary>
        public float CurrentPrice
        {
            get
            {
                if (Shop != null)
                {
                    foreach (StoreItem item in Shop.Items)
                    {
                        if (item != null && item.Name == ShopItemName) return item.Price;
                    }
                }
                return Price;
            }
        }

        private void Start()
        {
            if (Shop == null) Shop = FindFirstObjectByType<StoreApp>();
            if (Audio != null) SoundManager.Route(Audio, SoundGroup.Items);
        }

        private PlayerStats Stats
        {
            get
            {
                if (_stats == null) _stats = FindFirstObjectByType<PlayerStats>();
                return _stats;
            }
        }

        private bool CanAfford(float price) => Stats == null || Stats.Money >= price;

        public void Interact(PlayerInteraction player)
        {
            if (player == null || BagPrefab == null) return;

            PlayerStats stats = player.GetComponent<PlayerStats>();
            if (stats == null) stats = Stats;
            float price = CurrentPrice;

            // like the shop, the money has to be there up front
            if (stats != null && stats.Money < price)
            {
                PlaySound(CantAffordSound, "Cant Afford Sound");
                return;
            }

            Vector3 position = SpawnPoint != null ? SpawnPoint.position : Middle();
            Quaternion rotation = SpawnPoint != null ? SpawnPoint.rotation : BagPrefab.transform.rotation;
            GameObject bag = Instantiate(BagPrefab, position, rotation);
            bag.name = BagPrefab.name;

            Item item = bag.GetComponent<Item>();
            if (item == null)
            {
                Debug.LogWarning("TrashBagDispenser: Bag Prefab '" + BagPrefab.name + "' has no Item, so it can't be handed over.", this);
                Destroy(bag);
                return;
            }

            if (stats != null && price > 0.0f)
            {
                stats.AddMoney(-price);
                if (_moneyDisplay == null) _moneyDisplay = FindFirstObjectByType<MoneyDisplay>();
                if (_moneyDisplay != null) _moneyDisplay.ShowNote(MoneyNote, -price);
            }

            player.GiveItem(item);
            PlaySound(TakeSound, "Take Sound");
        }

        private Vector3 Middle()
        {
            Collider col = GetComponentInChildren<Collider>();
            return col != null ? col.bounds.center : transform.position;
        }

        private void PlaySound(SoundEvent sound, string label)
        {
            if (Audio != null) SoundManager.Play(Audio, sound, this, label);
            else SoundManager.PlayAt(sound, transform.position, SoundGroup.Items, this, label);
        }
    }
}
