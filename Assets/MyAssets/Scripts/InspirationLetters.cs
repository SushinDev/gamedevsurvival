using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Once a day, a while after the player first sits at a computer, an inspiration letter turns up by the door, as long as
    /// the player's Inspiration is at or below Only Below Inspiration (otherwise it waits until it is).
    /// The sentence is a random one from the Review Database's Inspiration Letters. Letters not mailed are gone once the
    /// player passes out or goes to sleep. Put it on the Master, next to the DayCycle.
    /// </summary>
    public class InspirationLetters : MonoBehaviour
    {
        [Tooltip("The letter that's left. Needs an Item and an InspirationLetter")]
        public GameObject LetterPrefab;
        [Tooltip("Where the letter appears. Put it just inside the door")]
        public Transform SpawnPoint;
        [Tooltip("Where the sentences come from (its Inspiration Letters list)")]
        public ReviewDatabase Reviews;

        [Header("Timing")]
        [Tooltip("Seconds after the player first sits at a computer each day before the letter arrives")]
        [Min(0.0f)] public float DelayAfterComputer = 30.0f;
        [Tooltip("The letter only comes while the player's Inspiration is at or below this. If it's higher when the delay is up, " +
                 "the letter waits and arrives the moment Inspiration drops to it (the same day). 100 = always comes")]
        [Range(PlayerStats.MinValue, PlayerStats.MaxValue)] public float OnlyBelowInspiration = 50.0f;

        [Header("Sounds")]
        [Tooltip("Played where the letter appears")]
        public SoundEvent DropSound = new SoundEvent();

        [System.Serializable]
        private class SaveData
        {
            public int LastSentDay = -1;
        }

        private DayCycle _days;
        private PlayerInteraction _player;
        private PassOut _passOut;
        private PlayerStats _stats;
        private int _lastSentDay = -1;
        private float _timer = -1.0f;   // counting down to today's letter, or -1 when not waiting
        private int _timerDay = -1;
        private string _lastLetter;

        private const string SaveKey = "letters";
        private int Today => _days != null ? _days.DaysPassed : 0;

        private void Start()
        {
            _days = GetComponent<DayCycle>();
            if (_days == null) _days = FindFirstObjectByType<DayCycle>();
            _player = FindFirstObjectByType<PlayerInteraction>();
            _passOut = _player != null ? _player.GetComponent<PassOut>() : FindFirstObjectByType<PassOut>();
            _stats = _player != null ? _player.GetComponent<PlayerStats>() : null;
            if (_stats == null) _stats = FindFirstObjectByType<PlayerStats>();

            if (_passOut != null)
            {
                _passOut.OnPassedOut += ClearLetters;
                _passOut.OnSlept += ClearLetters;
            }

            Load();
        }

        private void OnDestroy()
        {
            SaveGame.Unregister(SaveKey, Capture);
            if (_passOut != null)
            {
                _passOut.OnPassedOut -= ClearLetters;
                _passOut.OnSlept -= ClearLetters;
            }
        }

        private void Update()
        {
            if (_lastSentDay == Today) return;

            // the first time at a computer today starts the countdown. it keeps going after the player gets up
            if (_timer < 0.0f || _timerDay != Today)
            {
                _timer = -1.0f;
                if (_player != null && _player.UsingComputer != null)
                {
                    _timer = DelayAfterComputer;
                    _timerDay = Today;
                }
                return;
            }

            // no post while the player is out cold. it comes once they're up, if the day hasn't changed
            if (_passOut != null && (_passOut.IsPassedOut || _passOut.IsAsleep)) return;

            _timer = Mathf.Max(0.0f, _timer - Time.deltaTime);
            if (_timer > 0.0f) return;

            // the delay is up. an inspired player gets nothing yet: it waits for Inspiration to drop
            if (_stats != null && _stats.Inspiration > OnlyBelowInspiration) return;

            SendLetter();
        }

        /// <summary>Leaves a letter by the door now, whatever the day. Returns it, or null if it couldn't.</summary>
        public InspirationLetter SendLetter()
        {
            _timer = -1.0f;
            _lastSentDay = Today;
            Save();

            if (LetterPrefab == null || SpawnPoint == null || Reviews == null)
            {
                Debug.LogWarning("InspirationLetters: needs a Letter Prefab, a Spawn Point and the Review Database to send a letter.", this);
                return null;
            }

            string sentence = PickSentence();
            if (sentence == null)
            {
                Debug.LogWarning("InspirationLetters: the Review Database has no Inspiration Letters to send.", Reviews);
                return null;
            }

            GameObject made = Instantiate(LetterPrefab, SpawnPoint.position, SpawnPoint.rotation);
            made.name = LetterPrefab.name;
            InspirationLetter letter = made.GetComponent<InspirationLetter>();

            if (letter == null || !letter.Setup(Reviews, sentence))
            {
                if (letter == null) Debug.LogWarning("InspirationLetters: the Letter Prefab has no InspirationLetter on it.", LetterPrefab);
                Destroy(made);
                return null;
            }

            SoundManager.PlayAt(DropSound, SpawnPoint.position, SoundGroup.Items, this, "Letter Drop Sound");
            return letter;
        }

        // a random sentence, not the same as yesterday's if there's another
        private string PickSentence()
        {
            List<string> options = new List<string>();
            foreach (string line in Reviews.InspirationLetters)
            {
                if (!string.IsNullOrWhiteSpace(line) && Reviews.SplitLetter(line, out _, out _, out _, out _)) options.Add(line);
            }

            if (options.Count == 0) return null;
            if (options.Count > 1) options.Remove(_lastLetter);

            _lastLetter = options[Random.Range(0, options.Count)];
            return _lastLetter;
        }

        /// <summary>Gets rid of every letter not mailed: lying around, in a crate or in the player's hands.</summary>
        public void ClearLetters()
        {
            foreach (InspirationLetter letter in FindObjectsByType<InspirationLetter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Item item = letter.GetComponent<Item>();

                if (item != null && _player != null && _player.HeldItem == item)
                {
                    _player.ReplaceHeldItem(null);
                    continue;
                }

                // a crate it's in forgets it by itself once it's destroyed
                letter.gameObject.SetActive(false);
                Destroy(letter.gameObject);
            }
        }

        // remembers which day's letter has been sent, so reloading doesn't send it again
        private void Save() => SaveGame.RequestSave();

        private SaveData Capture() => new SaveData { LastSentDay = _lastSentDay };

        private void Load()
        {
            SaveGame.Register(SaveKey, Capture);

            SaveData data = SaveGame.Read<SaveData>(SaveKey);
            if (data != null) _lastSentDay = data.LastSentDay;
        }
    }
}
