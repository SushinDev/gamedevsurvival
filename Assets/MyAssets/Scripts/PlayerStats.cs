using System;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Holds all of the player's stats. Every stat is clamped between 0 and 100 (pee and poop need up to their capacity).
    /// Other scripts (UI, actions, etc.) can read the values or subscribe to the events.
    /// </summary>
    public class PlayerStats : MonoBehaviour
    {
        public const float MinValue = 0f;
        public const float MaxValue = 100f;

        [Header("Starting Values")]
        [SerializeField, Range(MinValue, MaxValue)] private float _health = 100f;
        [SerializeField, Range(MinValue, MaxValue)] private float _peeNeed = 50f;
        [SerializeField, Range(MinValue, MaxValue)] private float _poopNeed = 50f;
        // Rest, Hunger, Thirst and Environment: 100 is good (rested, fed, hydrated, comfortable), 0 is bad
        [SerializeField, Range(MinValue, MaxValue)] private float _rest = 100f;
        [SerializeField, Range(MinValue, MaxValue)] private float _hunger = 100f;
        [SerializeField, Range(MinValue, MaxValue)] private float _thirst = 100f;
        [SerializeField, Range(MinValue, MaxValue)] private float _environment = 100f;
        // Sickness: 0 is healthy, 100 is as sick as you can get (higher is worse, like the pee and poop needs)
        [SerializeField, Range(MinValue, MaxValue)] private float _sickness = 0f;
        // Inspiration and Motivation: 100 is good, 0 is bad
        [SerializeField, Range(MinValue, MaxValue)] private float _inspiration = 100f;
        [SerializeField, Range(MinValue, MaxValue)] private float _motivation = 100f;
        // Drunkenness: hidden, with no bar. 0 is sober, above 0 slightly drunk, Fully Drunk At and up fully drunk
        [SerializeField, Range(MinValue, MaxValue)] private float _drunkenness = 0f;
        // Money: not a 0-100 stat. It can go as high as it likes, and below 0 into debt (only rent does that, if the Day Cycle's Allow Debt is on: buying
        // something needs the money up front)
        [SerializeField] private float _money = 0f;

        [Header("Decay")]
        [Tooltip("Seconds between decay checks. Everything that decays over time is worked out once per tick, not every frame")]
        [Min(0.1f)] public float TickInterval = 1.0f;

        [Header("Health")]
        [Tooltip("Health lost per second while Hunger is 0")]
        public float HealthLossPerSecondWhenStarving = 0.5f;
        [Tooltip("Health lost per second while Thirst is 0. If both Hunger and Thirst are 0 the two losses add together")]
        public float HealthLossPerSecondWhenDehydrated = 1.0f;

        [Header("Rest")]
        [Tooltip("Rest lost per second. 0.0333 is 1 every 30 seconds")]
        public float RestLossPerSecond = 1.0f / 30.0f;

        [Header("Hunger")]
        [Tooltip("Hunger lost per second")]
        public float HungerLossPerSecond = 0.1f;
        [Tooltip("PoopNeed gained for every 1 Hunger lost. 1 means equal amounts")]
        public float PoopNeedPerHungerLost = 1.0f;

        [Header("Thirst")]
        [Tooltip("Thirst lost per second")]
        public float ThirstLossPerSecond = 0.15f;
        [Tooltip("PeeNeed gained for every 1 Thirst lost. 1 means equal amounts")]
        public float PeeNeedPerThirstLost = 1.0f;

        [Header("Sickness")]
        [Tooltip("Sickness starts rising while Environment is below this")]
        public float SicknessEnvironmentThreshold = 50.0f;
        [Tooltip("Sickness gained per second when Environment is 0. It scales down to nothing as Environment rises to the threshold")]
        public float SicknessPerSecondAtZeroEnvironment = 1.0f;
        [Tooltip("Sickness lost per second when Environment is 100. It scales down to nothing as Environment drops to the threshold, " +
                 "so a clean room slowly makes the player better. 0 turns it off")]
        public float SicknessRecoveryPerSecondAtFullEnvironment = 0.5f;

        [Header("Motivation")]
        [Tooltip("Motivation lost per second")]
        public float MotivationLossPerSecond = 0.17f;
        [Tooltip("Motivation starts rising while Environment is above this. The mirror of sickness rising below its threshold")]
        public float MotivationEnvironmentThreshold = 50.0f;
        [Tooltip("Motivation gained per second when Environment is 100. It scales down to nothing as Environment drops to the threshold, " +
                 "so a clean room slowly motivates the player. 0 turns it off")]
        public float MotivationPerSecondAtFullEnvironment = 1.67f;

        [Header("Inspiration")]
        [Tooltip("Inspiration lost per second")]
        public float InspirationLossPerSecond = 0.33f;
        [Tooltip("Inspiration starts rising while Environment is below this. Squalor is inspiring, the same way it makes the player sick")]
        public float InspirationEnvironmentThreshold = 50.0f;
        [Tooltip("Inspiration gained per second when Environment is 0. It scales down to nothing as Environment rises to the threshold. 0 turns it off")]
        public float InspirationPerSecondAtZeroEnvironment = 1.67f;
        [Tooltip("A dirty environment also drains Motivation, at this fraction of the rate it gives Inspiration. 0.5 is half, 0 turns it off")]
        [Range(0.0f, 1.0f)] public float SqualorMotivationDrain = 0.5f;

        [Header("Drunkenness")]
        [Tooltip("Drunkenness lost per second as the player sobers up. 100 / 360 takes a full 100 down to sober in 6 minutes, " +
                 "the first 3 of them fully drunk")]
        public float DrunkennessLossPerSecond = 100.0f / 360.0f;
        [Tooltip("Drunkenness from this up counts as fully drunk. Anything above 0 and below it is slightly drunk")]
        [Range(MinValue, MaxValue)] public float FullyDrunkAt = 50.0f;

        [Header("Computer")]
        [Tooltip("Motivation and Inspiration don't drop over time while the player is at the computer. " +
                 "Working there costs them instead (see the Game Dev App's work drain and lock-in cost)")]
        public bool NoMotivationInspirationLossAtComputer = true;
        [Tooltip("How fast stats drain over time while sitting at the computer, compared to normal. 0.5 is half speed. " +
                 "Only the natural drain: work at the computer and the environment's effects are the same as anywhere")]
        [Range(0.0f, 1.0f)] public float ComputerDecayMultiplier = 0.5f;

        [Header("Running Low")]
        [Tooltip("Rest and Health drain slower once they're at or below this, so the end comes a little slower")]
        [Range(MinValue, MaxValue)] public float LowStatThreshold = 15.0f;
        [Tooltip("How fast Rest and Health drain while low, compared to normal. 0.5 is half speed")]
        [Range(0.0f, 1.0f)] public float LowStatDecayMultiplier = 0.5f;

        // how much pee and poop can be held, and how fast food and drink go down. upgrades bought on the computer change
        // these, and the computer sets them again from what's owned every time the game starts
        private float _peeCapacity = MaxValue;
        private float _poopCapacity = MaxValue;

        /// <summary>The most Pee Need can reach, where it starts coming out on its own. 100 unless an upgrade raises it.</summary>
        public float PeeCapacity
        {
            get => _peeCapacity;
            set { _peeCapacity = Mathf.Max(1.0f, value); _peeNeed = Mathf.Min(_peeNeed, _peeCapacity); OnPeeNeedChanged?.Invoke(_peeNeed); }
        }

        /// <summary>The most Poop Need can reach. 100 unless an upgrade raises it.</summary>
        public float PoopCapacity
        {
            get => _poopCapacity;
            set { _poopCapacity = Mathf.Max(1.0f, value); _poopNeed = Mathf.Min(_poopNeed, _poopCapacity); OnPoopNeedChanged?.Invoke(_poopNeed); }
        }

        /// <summary>How many times faster than normal food is eaten.</summary>
        public float EatSpeed { get; set; } = 1.0f;
        /// <summary>How many times faster than normal drinks, and water from the sink, are drunk.</summary>
        public float DrinkSpeed { get; set; } = 1.0f;
        /// <summary>How many times more filling food is. 1 is normal, more with an upgrade.</summary>
        public float Nourishment { get; set; } = 1.0f;

        private float _tickTimer;
        private PlayerInteraction _interaction;

        /// <summary>While true, nothing runs down over time and the Environment isn't recounted. Set while the player is passed out.</summary>
        public bool Frozen { get; set; }

        /// <summary>True while Health is draining because Hunger and/or Thirst is empty.</summary>
        public bool IsLosingHealthFromNeeds => !Frozen && _health > MinValue
            && ((_hunger <= MinValue && HealthLossPerSecondWhenStarving > 0.0f)
             || (_thirst <= MinValue && HealthLossPerSecondWhenDehydrated > 0.0f));

        /// <summary>True while the player is sitting at a computer.</summary>
        public bool IsUsingComputer => _interaction != null && _interaction.UsingComputer != null;

        // Each event passes the new value of the stat. Handy for hooking up UI bars.
        public event Action<float> OnHealthChanged;
        public event Action<float> OnPeeNeedChanged;
        public event Action<float> OnPoopNeedChanged;
        public event Action<float> OnRestChanged;
        public event Action<float> OnHungerChanged;
        public event Action<float> OnThirstChanged;
        public event Action<float> OnEnvironmentChanged;
        public event Action<float> OnSicknessChanged;
        public event Action<float> OnInspirationChanged;
        public event Action<float> OnMotivationChanged;
        public event Action<float> OnMoneyChanged;
        public event Action<float> OnDrunkennessChanged;

        public float Health
        {
            get => _health;
            set
            {
                // the Invincible cheat: nothing takes health away
                if (GameMaster.CheatInvincible && value < _health) return;
                SetStat(ref _health, value, OnHealthChanged);
            }
        }

        public float PeeNeed
        {
            get => _peeNeed;
            set => SetStat(ref _peeNeed, value, OnPeeNeedChanged, _peeCapacity);
        }

        public float PoopNeed
        {
            get => _poopNeed;
            set => SetStat(ref _poopNeed, value, OnPoopNeedChanged, _poopCapacity);
        }

        public float Rest
        {
            get => _rest;
            set => SetStat(ref _rest, value, OnRestChanged);
        }

        public float Hunger
        {
            get => _hunger;
            set => SetStat(ref _hunger, value, OnHungerChanged);
        }

        public float Thirst
        {
            get => _thirst;
            set => SetStat(ref _thirst, value, OnThirstChanged);
        }

        public float Environment
        {
            get => _environment;
            set => SetStat(ref _environment, value, OnEnvironmentChanged);
        }

        public float Sickness
        {
            get => _sickness;
            set => SetStat(ref _sickness, GameMaster.CheatNeverSick ? MinValue : value, OnSicknessChanged);
        }

        public float Inspiration
        {
            get => _inspiration;
            set => SetStat(ref _inspiration, value, OnInspirationChanged);
        }

        public float Motivation
        {
            get => _motivation;
            set => SetStat(ref _motivation, value, OnMotivationChanged);
        }

        /// <summary>How drunk the player is, 0 to 100. Hidden: it has no bar and no popups.</summary>
        public float Drunkenness
        {
            get => _drunkenness;
            set => SetStat(ref _drunkenness, value, OnDrunkennessChanged);
        }

        /// <summary>Above 0 but below Fully Drunk At.</summary>
        public bool IsSlightlyDrunk => _drunkenness > MinValue && _drunkenness < FullyDrunkAt;

        /// <summary>At or above Fully Drunk At.</summary>
        public bool IsFullyDrunk => _drunkenness > MinValue && _drunkenness >= FullyDrunkAt;

        /// <summary>Dollars the player has. Not clamped like the other stats: below 0 is debt.</summary>
        public float Money
        {
            get => _money;
            set
            {
                if (value == _money) return;
                _money = value;
                SavePlayer();
                OnMoneyChanged?.Invoke(_money);
            }
        }

        /// <summary>Writes an amount of money as $1,234.56, or -$1,234.56 for debt.</summary>
        public static string Dollars(float amount, string format = "${0:#,0.00}")
        {
            return (amount < 0.0f ? "-" : "") + string.Format(System.Globalization.CultureInfo.InvariantCulture, format, Mathf.Abs(amount));
        }

        /// <summary>Like Dollars, but in whole dollars, rounded up. What the HUD and the phone show.</summary>
        public static string WholeDollars(float amount, string format = "${0:#,0}")
        {
            // to the cent first, so float error can't push a whole amount up a dollar
            return Dollars(Mathf.Ceil(Mathf.Round(amount * 100.0f) / 100.0f), format);
        }

        // Use a negative amount to reduce a stat, e.g. AddPeeNeed(-10f)
        public void AddHealth(float amount) => Health += amount;
        public void AddPeeNeed(float amount) => PeeNeed += amount;
        public void AddPoopNeed(float amount) => PoopNeed += amount;
        public void AddRest(float amount) => Rest += amount;

        // Eating or drinking past 100 doesn't get wasted: the overflow goes straight into poop need (hunger) or pee need (thirst)
        public void AddHunger(float amount)
        {
            float overflow = Mathf.Max(0.0f, _hunger + amount - MaxValue);
            Hunger += amount;
            AddPoopNeed(overflow);
        }

        public void AddThirst(float amount)
        {
            float overflow = Mathf.Max(0.0f, _thirst + amount - MaxValue);
            Thirst += amount;
            AddPeeNeed(overflow);
        }

        /// <summary>
        /// Uses up this much Hunger the way the body does: whatever actually comes off becomes PoopNeed, rather than vanishing.
        /// Food only leaves without becoming poop by being vomited or pooped out directly.
        /// </summary>
        public void DigestHunger(float amount)
        {
            if (amount <= 0.0f) return;
            float before = _hunger;
            Hunger -= amount;
            AddPoopNeed((before - _hunger) * PoopNeedPerHungerLost);
        }

        /// <summary>Uses up this much Thirst the way the body does: whatever actually comes off becomes PeeNeed.</summary>
        public void DigestThirst(float amount)
        {
            if (amount <= 0.0f) return;
            float before = _thirst;
            Thirst -= amount;
            AddPeeNeed((before - _thirst) * PeeNeedPerThirstLost);
        }

        /// <summary>Adds to Hunger, or digests it when the amount is negative (so lost food becomes poop).</summary>
        public void ChangeHunger(float amount)
        {
            if (amount < 0.0f) DigestHunger(-amount);
            else AddHunger(amount);
        }

        /// <summary>Adds to Thirst, or digests it when the amount is negative (so lost drink becomes pee).</summary>
        public void ChangeThirst(float amount)
        {
            if (amount < 0.0f) DigestThirst(-amount);
            else AddThirst(amount);
        }

        public void AddEnvironment(float amount) => Environment += amount;
        public void AddSickness(float amount) => Sickness += amount;
        /// <summary>A stat's value by type, like the HUD bars read it.</summary>
        public float Get(StatType stat)
        {
            switch (stat)
            {
                case StatType.Health: return Health;
                case StatType.Rest: return Rest;
                case StatType.Hunger: return Hunger;
                case StatType.Thirst: return Thirst;
                case StatType.PeeNeed: return PeeNeed;
                case StatType.PoopNeed: return PoopNeed;
                case StatType.Environment: return Environment;
                case StatType.Inspiration: return Inspiration;
                case StatType.Motivation: return Motivation;
                default: return Sickness;
            }
        }

        public void AddInspiration(float amount) => Inspiration += amount;
        public void AddMotivation(float amount) => Motivation += amount;
        public void AddDrunkenness(float amount) => Drunkenness += amount;
        public void AddMoney(float amount) => Money += amount;

        // -------------------------------------
        // Saving, in the "player" part of the save file: the money and every stat

        private const string SaveKey = "player";

        [Serializable]
        private class PlayerSaveData
        {
            public float Money;
            // false in saves from before the stats were kept, which only had the money
            public bool HasStats;
            public float Health, PeeNeed, PoopNeed, Rest, Hunger, Thirst, Environment, Sickness, Inspiration, Motivation;
            // 0 in saves from before it was kept, which is sober
            public float Drunkenness;
        }

        private void Awake() => LoadPlayer();

        private void OnDestroy() => SaveGame.Unregister(SaveKey, Capture);

        private void SavePlayer() => SaveGame.RequestSave();

        private PlayerSaveData Capture() => new PlayerSaveData
        {
            Money = _money,
            HasStats = true,
            Health = _health, PeeNeed = _peeNeed, PoopNeed = _poopNeed, Rest = _rest, Hunger = _hunger, Thirst = _thirst,
            Environment = _environment, Sickness = _sickness, Inspiration = _inspiration, Motivation = _motivation,
            Drunkenness = _drunkenness,
        };

        private void LoadPlayer()
        {
            SaveGame.Register(SaveKey, Capture);

            PlayerSaveData data = SaveGame.Read<PlayerSaveData>(SaveKey);
            if (data == null) return;

            _money = data.Money;
            if (!data.HasStats) return;

            // straight into the fields: Start sends them all out to the HUD
            _health = Mathf.Clamp(data.Health, MinValue, MaxValue);
            _peeNeed = Mathf.Max(data.PeeNeed, MinValue);
            _poopNeed = Mathf.Max(data.PoopNeed, MinValue);
            _rest = Mathf.Clamp(data.Rest, MinValue, MaxValue);
            _hunger = Mathf.Clamp(data.Hunger, MinValue, MaxValue);
            _thirst = Mathf.Clamp(data.Thirst, MinValue, MaxValue);
            _environment = Mathf.Clamp(data.Environment, MinValue, MaxValue);
            _sickness = Mathf.Clamp(data.Sickness, MinValue, MaxValue);
            _inspiration = Mathf.Clamp(data.Inspiration, MinValue, MaxValue);
            _motivation = Mathf.Clamp(data.Motivation, MinValue, MaxValue);
            _drunkenness = Mathf.Clamp(data.Drunkenness, MinValue, MaxValue);
        }

        // Dragging a slider in the Inspector changes the fields directly, which skips the properties and their events.
        // So when a value is edited while playing, send every stat out again to keep the UI in sync
        private void OnValidate()
        {
            if (Application.isPlaying) NotifyAll();
        }

        private void Start()
        {
            _interaction = GetComponent<PlayerInteraction>();
            NotifyAll();
        }

        private void Update()
        {
            if (Frozen) return;

            _tickTimer += Time.deltaTime;

            if (_tickTimer < TickInterval) return;

            // if a frame was very long this still only ticks once, using the real time that passed
            float elapsed = _tickTimer;
            _tickTimer = 0.0f;
            Tick(elapsed);
        }

        private void Tick(float seconds)
        {
            // the natural drain slows down while sitting at the computer
            float decay = IsUsingComputer ? seconds * ComputerDecayMultiplier : seconds;

            // hunger and thirst decay first. whatever they lose turns into poop and pee need
            DigestHunger(HungerLossPerSecond * decay);
            DigestThirst(ThirstLossPerSecond * decay);

            Rest -= RestLossPerSecond * decay * (_rest <= LowStatThreshold ? LowStatDecayMultiplier : 1.0f);
            if (!(NoMotivationInspirationLossAtComputer && IsUsingComputer))
            {
                Motivation -= MotivationLossPerSecond * decay;
                Inspiration -= InspirationLossPerSecond * decay;
            }

            // sobering up goes at the same speed anywhere, at the computer or not
            if (_drunkenness > MinValue) Drunkenness -= DrunkennessLossPerSecond * seconds;

            // a dirty environment slowly makes the player sick, a clean one slowly makes them better.
            // the further from the threshold, the faster
            if (SicknessEnvironmentThreshold > 0.0f && _environment < SicknessEnvironmentThreshold)
            {
                float severity = 1.0f - Mathf.Max(0.0f, _environment) / SicknessEnvironmentThreshold;
                Sickness += SicknessPerSecondAtZeroEnvironment * severity * seconds;
            }
            else if (SicknessEnvironmentThreshold < MaxValue && _environment > SicknessEnvironmentThreshold)
            {
                float cleanliness = (Mathf.Min(MaxValue, _environment) - SicknessEnvironmentThreshold) / (MaxValue - SicknessEnvironmentThreshold);
                Sickness -= SicknessRecoveryPerSecondAtFullEnvironment * cleanliness * seconds;
            }

            // the mirror of sickness: a clean environment slowly motivates the player, the cleaner the faster
            if (MotivationEnvironmentThreshold < MaxValue && _environment > MotivationEnvironmentThreshold)
            {
                float cleanliness = (Mathf.Min(MaxValue, _environment) - MotivationEnvironmentThreshold) / (MaxValue - MotivationEnvironmentThreshold);
                Motivation += MotivationPerSecondAtFullEnvironment * cleanliness * seconds;
            }

            // the same as sickness: a dirty environment slowly inspires the player, the dirtier the faster
            if (InspirationEnvironmentThreshold > 0.0f && _environment < InspirationEnvironmentThreshold)
            {
                float squalor = 1.0f - Mathf.Max(0.0f, _environment) / InspirationEnvironmentThreshold;
                Inspiration += InspirationPerSecondAtZeroEnvironment * squalor * seconds;
                Motivation -= InspirationPerSecondAtZeroEnvironment * SqualorMotivationDrain * squalor * seconds;
            }

            // health drops while hunger and/or thirst are empty. if both are empty the losses add together
            float healthLoss = 0.0f;
            if (_hunger <= MinValue) healthLoss += HealthLossPerSecondWhenStarving;
            if (_thirst <= MinValue) healthLoss += HealthLossPerSecondWhenDehydrated;

            if (healthLoss > 0.0f)
            {
                Health -= healthLoss * seconds * (_health <= LowStatThreshold ? LowStatDecayMultiplier : 1.0f);
            }
        }

        private void NotifyAll()
        {
            // Send the starting values out once so any UI listening is in sync
            OnHealthChanged?.Invoke(_health);
            OnPeeNeedChanged?.Invoke(_peeNeed);
            OnPoopNeedChanged?.Invoke(_poopNeed);
            OnRestChanged?.Invoke(_rest);
            OnHungerChanged?.Invoke(_hunger);
            OnThirstChanged?.Invoke(_thirst);
            OnEnvironmentChanged?.Invoke(_environment);
            OnSicknessChanged?.Invoke(_sickness);
            OnInspirationChanged?.Invoke(_inspiration);
            OnMotivationChanged?.Invoke(_motivation);
            OnMoneyChanged?.Invoke(_money);
            OnDrunkennessChanged?.Invoke(_drunkenness);
        }

        private static void SetStat(ref float stat, float value, Action<float> changedEvent, float max = MaxValue)
        {
            float clamped = Mathf.Clamp(value, MinValue, max);

            // a hair from either end counts as being there. float rounding can leave a stat at 99.99996, which looks full
            // but never reaches the "at 100" checks (the sickness event, the automatic pee and poop)
            const float snap = 0.001f;
            if (clamped > max - snap) clamped = max;
            else if (clamped < MinValue + snap) clamped = MinValue;

            // only a real change counts. this used to ignore "approximately equal" changes, which near 100 meant any step
            // under about 0.0001, so a stat could get stuck just short of full and never get there
            if (clamped == stat) return;

            stat = clamped;
            changedEvent?.Invoke(stat);
        }
    }
}