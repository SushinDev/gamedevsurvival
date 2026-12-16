using TMPro;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// The piggy bank by the bed: a little monitor showing what it costs to buy the apartment, which is Price plus all the
    /// rent the player has missed (kept by the DayCycle). With that much money, using it buys the apartment, and no more
    /// rent is charged. Put it on an object with a collider.
    /// </summary>
    public class PiggyBank : MonoBehaviour, IInteractable, IInteractableNow
    {
        public string Name = "Piggy Bank";
        [Tooltip("What the apartment costs, before any missed rent")]
        [Min(0.0f)] public float Price = 10000.0f;
        [Tooltip("Shown next to the pickup key. Greyed out until there's enough money. {price} is the whole cost")]
        public string BuyPrompt = "Buy apartment ({price})";

        [Header("Screen")]
        [Tooltip("The text on the piggy's screen. Found in the children if left empty")]
        public TMP_Text Text;
        [Tooltip("{price} is Price, {missed} is the missed rent, {total} is the two added together")]
        [TextArea(2, 6)] public string Format = "Apartment Purchase Goal:\n<size=190%>{price} + {missed}</size>\nMissed rent added to cost";
        [Tooltip("On the screen once the apartment is bought")]
        [TextArea(2, 6)] public string BoughtText = "<size=150%>Apartment\nPurchased!</size>\nNo more rent";

        [Header("Buying")]
        [Tooltip("Shown by the money when the apartment is bought")]
        public string BuyReason = "Bought the apartment!";
        public SoundEvent BuySound = new SoundEvent();

        private DayCycle _days;
        private PlayerStats _stats;
        private MoneyDisplay _money;

        private bool Owned => _days != null && _days.OwnsApartment;
        private float Missed => _days != null ? _days.MissedRent : 0.0f;

        /// <summary>What buying the apartment costs right now.</summary>
        public float Total => Price + Missed;

        public string InteractName => Name;
        public string InteractPrompt => Owned ? "" : BuyPrompt.Replace("{price}", Dollars(Total));
        public bool CanInteractNow => !Owned && _stats != null && _stats.Money >= Total;

        private void Start()
        {
            if (Text == null) Text = GetComponentInChildren<TMP_Text>(true);
            _days = DayCycle.Instance != null ? DayCycle.Instance : FindFirstObjectByType<DayCycle>();
            _stats = FindFirstObjectByType<PlayerStats>();
            _money = FindFirstObjectByType<MoneyDisplay>();

            if (_days == null) Debug.LogWarning("PiggyBank: there's no DayCycle in the scene, so the apartment can't be bought.", this);
            else _days.OnApartmentChanged += Show;
            Show();
        }

        private void OnDestroy()
        {
            if (_days != null) _days.OnApartmentChanged -= Show;
        }

        public void Interact(PlayerInteraction player)
        {
            if (_days == null || !CanInteractNow) return;

            float total = Total;
            PlaytestLog.Snapshot before = PlaytestLog.Now();
            _stats.AddMoney(-total);
            _days.BuyApartment();
            PlaytestLog.Event("Bought the apartment for $" + total.ToString("0"), before);

            if (_money != null) _money.ShowNote(BuyReason, -total);
            SoundManager.PlayAt(BuySound, transform.position, SoundGroup.Items, this, "Buy Sound");
        }

        private void Show()
        {
            if (Text == null) return;
            Text.text = Owned ? BoughtText : Format
                .Replace("{price}", Dollars(Price))
                .Replace("{missed}", Dollars(Missed))
                .Replace("{total}", Dollars(Total));
        }

        private static string Dollars(float amount) => "$" + Mathf.RoundToInt(amount).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
    }
}
