using System.Collections;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// What happens when the player buys the apartment and wins: after Delay seconds the doorbell rings, the landlord's
    /// parting gift turns up at the Delivery Point and their letter is left by the door. It happens once for each game. A
    /// game quit before it arrived, or bought before this existed, gets it on the next load. Put it on the Master, next to
    /// the DayCycle and TipOfTheDay. Rent stops by itself (see DayCycle).
    /// </summary>
    public class ApartmentReward : MonoBehaviour
    {
        [Tooltip("Seconds after buying the apartment before the doorbell rings")]
        [Min(0.0f)] public float Delay = 5.0f;

        [Header("Gift")]
        [Tooltip("The landlord's parting gift")]
        public GameObject GiftPrefab;
        [Tooltip("Where the gift appears, the same place as the computer's deliveries")]
        public Transform DeliveryPoint;

        [Header("Letter")]
        [Tooltip("The landlord's letter, left where the tips are and on the same paper. Word bank tokens are picked when it arrives")]
        [TextArea(8, 20)] public string Letter =
            "It's your landlord. Former landlord, anyway. I got the money. Even though it was covered in *fluid* somehow it " +
            "pays off your apartment. Its yours now, so rent is no longer charged.\n\n" +
            "As a parting gift, you can have my flamethrower. I was going to use it to burn down your apartment once you " +
            "moved out, so I no longer have any use for it. Peace, keep on *gerund*, stay *positive adjective* and have a " +
            "nice *length of time*. *positive expletive*!";
        [Tooltip("The letter's name, shown when it's looked at")]
        public string LetterName = "Letter from your landlord";

        [Header("Sounds")]
        public SoundEvent Doorbell = new SoundEvent();
        [Tooltip("Where the doorbell is heard from. Uses the Delivery Point if left empty")]
        public Transform DoorbellPoint;

        [System.Serializable]
        private class SaveData
        {
            public bool Given;
        }

        private const string SaveKey = "apartmentReward";

        private DayCycle _days;
        private TipOfTheDay _letters;
        private bool _given;
        private bool _onItsWay;

        private void Awake()
        {
            SaveGame.Register(SaveKey, Capture);
            SaveData data = SaveGame.Read<SaveData>(SaveKey);
            if (data != null) _given = data.Given;
        }

        private SaveData Capture() => new SaveData { Given = _given };

        private void Start()
        {
            _days = DayCycle.Instance != null ? DayCycle.Instance : FindFirstObjectByType<DayCycle>();
            _letters = GetComponent<TipOfTheDay>();
            if (_letters == null) _letters = FindFirstObjectByType<TipOfTheDay>();

            if (_days == null)
            {
                Debug.LogWarning("ApartmentReward: there's no DayCycle in the scene, so the apartment can't be bought.", this);
                return;
            }

            _days.OnApartmentChanged += Check;
            Check();
        }

        private void OnDestroy()
        {
            SaveGame.Unregister(SaveKey, Capture);
            if (_days != null) _days.OnApartmentChanged -= Check;
        }

        // the event also fires for missed rent, so this looks at whether the apartment is owned
        private void Check()
        {
            if (_given || _onItsWay || !_days.OwnsApartment) return;
            _onItsWay = true;
            StartCoroutine(Deliver());
        }

        private IEnumerator Deliver()
        {
            yield return new WaitForSeconds(Delay);

            _given = true;
            Transform bell = DoorbellPoint != null ? DoorbellPoint : DeliveryPoint != null ? DeliveryPoint : transform;
            SoundManager.PlayAt(Doorbell, bell.position, SoundGroup.Items, this, "Doorbell");

            if (GiftPrefab == null || DeliveryPoint == null)
                Debug.LogError("ApartmentReward: needs a Gift Prefab and a Delivery Point to deliver the gift.", this);
            else Instantiate(GiftPrefab, DeliveryPoint.position, DeliveryPoint.rotation).name = GiftPrefab.name;

            if (_letters == null || !_letters.LeaveLetter(Letter, LetterName))
                Debug.LogError("ApartmentReward: the letter needs a TipOfTheDay with a Tip Prefab and Spawn Point.", this);

            PlaytestLog.Event("The landlord's parting gift arrived", PlaytestLog.Now());
            SaveGame.RequestSave();
        }
    }
}
