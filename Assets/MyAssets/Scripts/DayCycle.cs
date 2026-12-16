using System;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Counts the days. A new day starts every time the player wakes up in bed, from sleeping or (optionally) from
    /// passing out. Every Rent Every Days days, rent and utilities are taken from their money (rent goes up a little each
    /// day, up to Max Rent), with a note by the money. Passing out charges the rent while the screen is dark, before the
    /// pass out bill, and takes Pass Out Rent Mercy Percent off how much rent has gone up so far
    /// on the HUD. The number of days is kept in the save file. Continuing a saved game starts the next day too
    /// (Continue Starts New Day), so the morning's tip and letter come as if the player had slept (rent only if Continue
    /// Charges Rent is on). Waking in bed also takes out the trash: items in any TrashZone are destroyed and their fee is
    /// charged with the rent. Rent the player can't pay is added to the price of the apartment (see PiggyBank), and once
    /// they've bought it there's no more rent. Put it on the Master.
    /// </summary>
    public class DayCycle : MonoBehaviour
    {
        public static DayCycle Instance { get; private set; }

        [Header("Days")]
        [Tooltip("Days since the game was started. Kept in the save file")]
        [Min(0)] public int DaysPassed;
        [Tooltip("Waking up in bed after passing out counts as a new day too")]
        public bool PassingOutCountsAsDay = true;
        [Tooltip("Loading a saved game counts as waking up to a new day: the day count goes up, and the tip of the day and " +
                 "inspiration letter come again. Off, the game carries on the same day it was left")]
        public bool ContinueStartsNewDay = true;
        [Tooltip("Continuing a saved game charges that morning's rent too. Off, rent is only charged when the player wakes up in bed")]
        public bool ContinueChargesRent = false;

        [Header("Rent")]
        [Tooltip("Rent on the first day. It goes up by Rent Increase Per Day every day after, up to Max Rent")]
        [Min(0.0f)] public float RentAmount = 25.0f;
        [Tooltip("How much rent goes up each day. 0 keeps it the same")]
        [Min(0.0f)] public float RentIncreasePerDay = 10.0f;
        [Tooltip("The most rent can ever be")]
        [Min(0.0f)] public float MaxRent = 500.0f;
        [Tooltip("1 charges rent every morning, 3 every third morning, and so on")]
        [Min(1)] public int RentEveryDays = 1;
        [Tooltip("Mercy for passing out: it takes this percent off how much rent has gone up so far, so 50 turns $50 + $50 " +
                 "into $50 + $25. Rent never goes below Rent Amount, and carries on going up as normal after")]
        [Range(0.0f, 100.0f)] public float PassOutRentMercyPercent = 50.0f;
        [Tooltip("Rent and the trash fee can take the player's money below 0, into debt. Off, they only take what the player " +
                 "has, and stop at $0")]
        public bool AllowDebt = false;
        [Tooltip("Why the money went down, shown next to the money")]
        public string RentReason = "Rent & utilities";
        [Tooltip("Why the money went down when only a trash fee was charged (for items left in a Trash Zone)")]
        public string TrashReason = "Trash fee";
        [Tooltip("Why the money went down when rent and a trash fee were charged together")]
        public string RentAndTrashReason = "Rent, utilities & trash";

        [Header("Links")]
        [Tooltip("The player. Found in the scene if left empty")]
        public PassOut Player;
        [Tooltip("The money on the HUD, for the rent note. Found in the scene if left empty")]
        public MoneyDisplay Money;

        /// <summary>Fires when the day count is known or changes (also once at the start), with the days passed.</summary>
        public event Action<int> OnDayChanged;
        /// <summary>Fires only when a new morning actually starts (not at the start of the game), with the days passed.</summary>
        public event Action<int> OnNewDay;
        /// <summary>Fires when rent is missed, or the apartment is bought.</summary>
        public event Action OnApartmentChanged;

        /// <summary>All the rent the player couldn't pay, which the apartment now costs on top of its price.</summary>
        public float MissedRent => _missedRent;
        /// <summary>True once the player has bought the apartment. No rent is due after that.</summary>
        public bool OwnsApartment => _ownsApartment;

        [Serializable]
        private class DaySaveData
        {
            public int DaysPassed;
            // how much rent has gone up so far. passing out takes some off, so it can't be worked out from the days
            public float RentIncrease;
            public bool HasRentIncrease;
            public float MissedRent;
            public bool OwnsApartment;
        }

        private float _missedRent;
        private bool _ownsApartment;

        // how much rent has gone up above Rent Amount so far. see RentIncreaseSoFar
        private float _rentIncrease;

        // true when a saved game was found, so this run is a continue rather than a brand new game
        private bool _continuing;

        /// <summary>True when this run carries on a saved game, false for a brand new one. Set in Awake.</summary>
        public bool IsContinuing => _continuing;

        private void Awake()
        {
            Instance = this;
            _continuing = GameMaster.SavingEnabled && SaveGame.HasSave;
            Load();
        }

        private void Start()
        {
            if (Player == null) Player = FindFirstObjectByType<PassOut>();
            if (Money == null) Money = FindFirstObjectByType<MoneyDisplay>();

            if (Player == null)
            {
                Debug.LogWarning("DayCycle: no player with a PassOut found, so days won't pass.", this);
                return;
            }

            Player.OnWokeFromSleep += NewDay;
            Player.OnOutBeforeBill += PassedOut;
            OnDayChanged?.Invoke(DaysPassed);

            // a game that's been played before carries on from a fresh morning. a new one is marked as started, so
            // continuing it later counts, even if the player quits before ever sleeping
            if (_continuing && ContinueStartsNewDay) StartCoroutine(NewDayNextFrame());
            else Save();
        }

        // a frame later, once everything listening for new days (tip of the day, the money) has started
        private System.Collections.IEnumerator NewDayNextFrame()
        {
            yield return null;
            NewDay(ContinueChargesRent);
        }

        private void OnDestroy()
        {
            SaveGame.Unregister(SaveKey, Capture);
            if (Instance == this) Instance = null;
            if (Player == null) return;
            Player.OnWokeFromSleep -= NewDay;
            Player.OnOutBeforeBill -= PassedOut;
        }

        // while the screen is dark after passing out, before the pass out bill: the new day starts here, so rent is paid
        // first and the bill only takes its share of what's left. passing out also takes some of the rent increase away
        private void PassedOut()
        {
            if (PassingOutCountsAsDay) NewDay(true, true);
            else
            {
                ApplyRentMercy();
                Save();
            }
        }

        private void ApplyRentMercy()
        {
            _rentIncrease = Mathf.Max(0.0f, _rentIncrease * (1.0f - PassOutRentMercyPercent / 100.0f));
        }

        /// <summary>Starts the next day, charging rent if it's due.</summary>
        public void NewDay() => NewDay(true);

        /// <summary>Starts the next day. Rent is only charged (when due) if chargeRent is true.</summary>
        public void NewDay(bool chargeRent) => NewDay(chargeRent, false);

        // passedOut: the rent increase is cut by the mercy percent before tonight's rent is worked out
        private void NewDay(bool chargeRent, bool passedOut)
        {
            DaysPassed++;
            if (DaysPassed > 1) _rentIncrease = ClampIncrease(_rentIncrease + RentIncreasePerDay);
            if (passedOut) ApplyRentMercy();
            Save();
            OnDayChanged?.Invoke(DaysPassed);

            // before the trash is collected, so an empty crate is never paid for
            Crate.RemoveEmpty();

            if (chargeRent)
            {
                float rent = DaysPassed % Mathf.Max(1, RentEveryDays) == 0 ? CurrentRent : 0.0f;
                // the trash is taken out overnight, so whatever's in a trash zone goes, and is paid for with the rent
                float trash = TrashZone.CollectAll();
                ChargeBills(rent, trash);
            }
            OnNewDay?.Invoke(DaysPassed);
        }

        /// <summary>
        /// Today's rent: the starting rent plus how much it's gone up so far (Rent Increase Per Day for every day since the
        /// first, less any taken off for passing out), never above Max Rent.
        /// </summary>
        public float CurrentRent => _ownsApartment ? 0.0f : RentAmount + _rentIncrease;

        /// <summary>The apartment is the player's: no more rent. The money is taken by whoever sells it (the PiggyBank).</summary>
        public void BuyApartment()
        {
            if (_ownsApartment) return;
            _ownsApartment = true;
            Save();
            OnApartmentChanged?.Invoke();
        }

        /// <summary>How much rent has gone up above Rent Amount so far.</summary>
        public float RentIncreaseSoFar => _rentIncrease;

        // the increase can only take rent as high as Max Rent
        private float ClampIncrease(float increase) => Mathf.Clamp(increase, 0.0f, Mathf.Max(0.0f, MaxRent - RentAmount));

        /// <summary>The rent that will be taken when the player next wakes to a new day. 0 if none is due then.</summary>
        public float RentDueTonight
        {
            get
            {
                int tomorrow = DaysPassed + 1;
                if (_ownsApartment || tomorrow % Mathf.Max(1, RentEveryDays) != 0) return 0.0f;
                return RentAmount + (tomorrow > 1 ? ClampIncrease(_rentIncrease + RentIncreasePerDay) : _rentIncrease);
            }
        }

        /// <summary>The rent on a day, counting the first morning as day 1, if the player never passed out.</summary>
        public float RentFor(int day)
        {
            return RentAmount + ClampIncrease(RentIncreasePerDay * Mathf.Max(0, day - 1));
        }

        private void ChargeBills(float rent, float trash)
        {
            if (rent <= 0.0f && trash <= 0.0f) return;

            PlayerStats stats = Player != null ? Player.GetComponent<PlayerStats>() : null;
            if (stats == null) return;

            // with Allow Debt on, bills are always paid in full, even if it takes the player into debt. off, they only
            // take what's there
            float before = stats.Money;

            // rent comes out first. what there isn't the money for goes on the price of the apartment
            float missed = AllowDebt ? 0.0f : Mathf.Round(rent - Mathf.Min(rent, Mathf.Max(0.0f, before)));
            if (missed > 0.0f)
            {
                _missedRent += missed;
                PlaytestLog.Event("Missed rent: $" + missed.ToString("0") + " added to the apartment price, $" + _missedRent.ToString("0") + " in all");
                Save();
                OnApartmentChanged?.Invoke();
            }

            float bill = rent + trash;
            if (!AllowDebt) bill = Mathf.Min(bill, Mathf.Max(0.0f, before));
            if (bill <= 0.0f) return;

            PlaytestLog.Snapshot unpaid = PlaytestLog.Now();
            stats.AddMoney(-bill);
            float paid = before - stats.Money;
            PlaytestLog.Event("Morning bills: rent $" + rent.ToString("0") + ", trash $" + trash.ToString("0") + ", paid $" + paid.ToString("0"), unpaid);

            // one note for both, as a second note would replace the first
            string reason = rent > 0.0f && trash > 0.0f ? RentAndTrashReason : rent > 0.0f ? RentReason : TrashReason;
            if (Money != null) Money.ShowNote(reason, -paid);
        }

        // -------------------------------------
        // Saving, in the "days" part of the save file

        private const string SaveKey = "days";

        private DaySaveData Capture() => new DaySaveData
        {
            DaysPassed = DaysPassed, RentIncrease = _rentIncrease, HasRentIncrease = true,
            MissedRent = _missedRent, OwnsApartment = _ownsApartment
        };

        private void Save() => SaveGame.RequestSave();

        private void Load()
        {
            SaveGame.Register(SaveKey, Capture);

            DaySaveData data = SaveGame.Read<DaySaveData>(SaveKey);
            if (data != null)
            {
                DaysPassed = Mathf.Max(0, data.DaysPassed);
                _missedRent = Mathf.Max(0.0f, data.MissedRent);
                _ownsApartment = data.OwnsApartment;
            }

            // saves from before passing out could lower rent only have the days, so the increase is worked out from them
            _rentIncrease = data != null && data.HasRentIncrease
                ? ClampIncrease(data.RentIncrease)
                : RentFor(DaysPassed) - RentAmount;
        }
    }
}
