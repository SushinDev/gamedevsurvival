using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// The first time a black (super) rat or a wizard (necromancer) rat turns up, a letter is left by the door explaining why
    /// it's trouble. Once each per game. Put it on the Master next to TipOfTheDay, which provides the paper and the spot.
    /// </summary>
    public class RatWarnings : MonoBehaviour
    {
        [Tooltip("Seconds between looks for a new kind of rat")]
        [Min(0.5f)] public float CheckInterval = 3.0f;

        [Header("Black Rats")]
        [TextArea(5, 14)] public string SuperRatLetter =
            "Heads up,\n\nThose <b>big black rats</b> have moved into the building. They <b>leap at you</b> and it hurts. " +
            "They <b>won't be held</b> either: grab one and it wriggles free and bites. And what they leave behind is " +
            "<b>not rat sized</b>.\n\nThrow things at them.\n\nYour *person*, *Name*";
        public string SuperRatLetterName = "A warning about black rats";

        [Header("Wizard Rats")]
        [TextArea(5, 14)] public string NecromancerLetter =
            "Heads up again,\n\nI saw a <b>blue rat in a hat</b>. It doesn't eat. It <b>raises dead rats</b> as green " +
            "ones, and those eat their own kind too.\n\n<b>Clear away dead rats</b>, or get the wizard first. Pick up the " +
            "body it's casting on and the spell breaks.\n\nYour *person*, *Name*";
        public string NecromancerLetterName = "A warning about wizard rats";

        [Tooltip("Played as a warning letter arrives")]
        public SoundEvent DropSound = new SoundEvent();

        [System.Serializable]
        private class SaveData
        {
            public bool Super;
            public bool Necromancer;
        }

        private const string SaveKey = "ratWarnings";

        private SaveData _data = new SaveData();
        private TipOfTheDay _letters;
        private float _timer;

        private void Awake()
        {
            SaveGame.Register(SaveKey, Capture);
            SaveData data = SaveGame.Read<SaveData>(SaveKey);
            if (data != null) _data = data;
        }

        private SaveData Capture() => _data;

        private void Start()
        {
            _letters = GetComponent<TipOfTheDay>();
            if (_letters == null) _letters = FindFirstObjectByType<TipOfTheDay>();
        }

        private void OnDestroy()
        {
            SaveGame.Unregister(SaveKey, Capture);
        }

        private void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer > 0.0f || _letters == null || (_data.Super && _data.Necromancer)) return;
            _timer = CheckInterval;

            foreach (CritterBrain rat in FindObjectsByType<CritterBrain>(FindObjectsSortMode.None))
            {
                if (rat.IsDead) continue;

                if (!_data.Super && rat.TryGetComponent(out SuperRat _))
                    _data.Super = Leave(SuperRatLetter, SuperRatLetterName);
                else if (!_data.Necromancer && rat.IsNecromancer)
                    _data.Necromancer = Leave(NecromancerLetter, NecromancerLetterName);
            }
        }

        private bool Leave(string letter, string letterName)
        {
            if (!_letters.LeaveLetter(letter, letterName)) return false;

            if (DropSound != null && DropSound.IsSet && _letters.SpawnPoint != null)
                SoundManager.PlayAt(DropSound, _letters.SpawnPoint.position, SoundGroup.Items, this, "Rat Warning Drop Sound");
            SaveGame.RequestSave();
            return true;
        }
    }
}
