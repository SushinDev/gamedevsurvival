using System.IO;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// One per scene, on the "Master" object. Holds the settings that belong to the whole game rather than to one thing in it:
    /// saving, debug mode, game speed, cheats, and the debug tools (buttons in its Inspector).
    /// Other scripts read it through the static helpers (GameMaster.SavingEnabled, GameMaster.Debugging, GameMaster.GetSavePath),
    /// which still work with sensible defaults if there is no Master in the scene.
    /// It runs before every other script, so it can wipe the save data before anything loads it.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    public class GameMaster : MonoBehaviour
    {
        public static GameMaster Instance { get; private set; }

        [Header("Saving")]
        [Tooltip("Off, nothing is saved or loaded, so every run starts fresh and leaves the save files alone")]
        public bool UseSaveFiles = true;
        [Tooltip("Editor only: deletes all save data every time you press Play, so each test starts fresh. Never happens in a build")]
        public bool EraseSaveDataOnPlay = false;
        [Tooltip("Folder inside Application.persistentDataPath that every save file goes in")]
        public string SaveFolder = "Saves";
        [Tooltip("Saves the game by itself every this many minutes of play (as well as at the start of each day and when the game " +
                 "closes). 0 turns the timed saves off")]
        [Min(0.0f)] public float AutosaveMinutes = 2.0f;
        [Tooltip("Writes a readable record of the game as it's played to playtest_log.txt in the save folder. Erasing the save keeps it")]
        public bool WritePlaytestLog = true;

        [Header("Debug")]
        [Tooltip("Turns on the debug info around the game: the Game Dev App's live panel, extra review lines and Console logs")]
        public bool DebugMode = false;
        [Tooltip("Speeds up or slows down the whole game. 1 is normal. Handy for testing things that take a while, like stats running down")]
        [Range(0.1f, 10.0f)] public float GameSpeed = 1.0f;

        [Header("Cheats")]
        [Tooltip("The master switch. None of the cheats below do anything unless this is on")]
        public bool CheatMode = false;
        [Tooltip("Pee whenever you like, for as long as you like, at full strength. Pee Need doesn't go down")]
        public bool InfinitePee = false;
        [Tooltip("Every press of the poop key makes a poop, however empty you are. Poop Need doesn't go down")]
        public bool InfinitePoop = false;
        [Tooltip("Health never goes down, from anything")]
        public bool Invincible = false;
        [Tooltip("Sickness stays at 0, so no throwing up or sick pooping")]
        public bool NeverSick = false;
        [Tooltip("Hunger and Thirst stay full. Food and drink still turn into poop and pee")]
        public bool NeverHungryOrThirsty = false;
        [Tooltip("Rest stays full")]
        public bool NeverTired = false;
        [Tooltip("Motivation stays full")]
        public bool InfiniteMotivation = false;
        [Tooltip("Inspiration stays full")]
        public bool InfiniteInspiration = false;
        [Tooltip("Each part of a game is developed the moment it's locked in, and the game is polished the moment you reach " +
                 "Ship It. No overwork bonus")]
        public bool InstantGameDevelopment = false;
        [Tooltip("Every new idea rolls the best quality. Reused ideas still drop as usual")]
        public bool BestIdeaQuality = false;

        [Header("Effects")]
        [Tooltip("Played where a stain is cleaned away (paper towel, cleaning cloth, toilet) and where a dirty item is washed clean. Leave empty for none")]
        public GameObject CleanEffect;
        [Tooltip("Most drip trails (liquid running down walls from stains) at once. Past this, the oldest fade away. 0 for no limit")]
        [Min(0)] public int MaxDripTrails = 30;

        private float _appliedSpeed = -1.0f;
        private PlayerStats _stats;

        // ---------- static helpers for other scripts ----------

        /// <summary>False when the Master says not to save. True if there is no Master.</summary>
        public static bool SavingEnabled => Instance == null || Instance.UseSaveFiles;

        /// <summary>True when the Master's Debug Mode is on.</summary>
        public static bool Debugging => Instance != null && Instance.DebugMode;

        // each cheat is only on while Cheat Mode is on too
        private static bool Cheat(bool on) => Instance != null && Instance.CheatMode && on;
        public static bool CheatInfinitePee => Instance != null && Cheat(Instance.InfinitePee);
        public static bool CheatInfinitePoop => Instance != null && Cheat(Instance.InfinitePoop);
        public static bool CheatInvincible => Instance != null && Cheat(Instance.Invincible);
        public static bool CheatNeverSick => Instance != null && Cheat(Instance.NeverSick);
        public static bool CheatInstantGameDevelopment => Instance != null && Cheat(Instance.InstantGameDevelopment);
        public static bool CheatBestIdeaQuality => Instance != null && Cheat(Instance.BestIdeaQuality);

        /// <summary>The folder all save files go in.</summary>
        public static string SaveFolderPath
        {
            get
            {
                string folder = Instance != null ? Instance.SaveFolder : FindSaveFolderSetting();
                return string.IsNullOrWhiteSpace(folder) ? Application.persistentDataPath : Path.Combine(Application.persistentDataPath, folder);
            }
        }

        /// <summary>Where a save file with this name lives. Makes the save folder if it isn't there yet.</summary>
        public static string GetSavePath(string fileName)
        {
            string folder = SaveFolderPath;
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
            return Path.Combine(folder, fileName);
        }

        /// <summary>Deletes every save file. Things already loaded keep what they have until play mode restarts.</summary>
        public static void EraseSaveData()
        {
            string folder = SaveFolderPath;

            // never wipe persistentDataPath itself, Unity keeps its own files there too
            if (folder == Application.persistentDataPath)
            {
                // the player's words aren't progress, and have their own erase button
                foreach (string file in Directory.GetFiles(folder, "*.json"))
                {
                    if (Path.GetFileName(file) != PlayerWords.FileName) File.Delete(file);
                }
            }
            else if (Directory.Exists(folder))
            {
                // playtest logs are a record, not progress, so they stay
                foreach (string file in Directory.GetFiles(folder))
                {
                    if (!Path.GetFileName(file).StartsWith(PlaytestLog.FilePrefix)) File.Delete(file);
                }
                foreach (string inner in Directory.GetDirectories(folder)) Directory.Delete(inner, true);
            }

            PlaytestLog.Event("Save data erased");
            SaveGame.Forget();
            Debug.Log("[GameMaster] Erased save data in " + folder);
        }

        // ---------- lifetime ----------

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[GameMaster] There's more than one Master in the scene. Only the first one is used.", this);
                return;
            }

            Instance = this;
            MoveOldSaveFiles();

#if UNITY_EDITOR
            if (EraseSaveDataOnPlay) EraseSaveData();
#endif

            // writes the save file and puts the room back on load
            if (GetComponent<SaveRunner>() == null) gameObject.AddComponent<SaveRunner>();
            if (WritePlaytestLog && GetComponent<PlaytestLog>() == null) gameObject.AddComponent<PlaytestLog>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1.0f;
        }

        private void Update()
        {
            // not while paused, which includes the title menu the game opens on
            if (!PauseMenu.IsPaused && !Mathf.Approximately(GameSpeed, _appliedSpeed))
            {
                Time.timeScale = GameSpeed;
                _appliedSpeed = GameSpeed;
            }

            ApplyStatCheats();
        }

        // the stats that are simply held where they are. runs before everything else each frame
        private void ApplyStatCheats()
        {
            if (!CheatMode) return;
            if (_stats == null) _stats = FindFirstObjectByType<PlayerStats>();
            if (_stats == null) return;

            if (Invincible && _stats.Health < PlayerStats.MaxValue) _stats.Health = PlayerStats.MaxValue;
            if (NeverSick && _stats.Sickness > PlayerStats.MinValue) _stats.Sickness = PlayerStats.MinValue;
            if (NeverHungryOrThirsty && _stats.Hunger < PlayerStats.MaxValue) _stats.Hunger = PlayerStats.MaxValue;
            if (NeverHungryOrThirsty && _stats.Thirst < PlayerStats.MaxValue) _stats.Thirst = PlayerStats.MaxValue;
            if (NeverTired && _stats.Rest < PlayerStats.MaxValue) _stats.Rest = PlayerStats.MaxValue;
            if (InfiniteMotivation && _stats.Motivation < PlayerStats.MaxValue) _stats.Motivation = PlayerStats.MaxValue;
            if (InfiniteInspiration && _stats.Inspiration < PlayerStats.MaxValue) _stats.Inspiration = PlayerStats.MaxValue;
        }

        // save files used to sit straight in persistentDataPath. move any there into the save folder so they aren't lost
        private void MoveOldSaveFiles()
        {
            string folder = SaveFolderPath;
            if (folder == Application.persistentDataPath) return;

            foreach (string oldFile in Directory.GetFiles(Application.persistentDataPath, "*.json"))
            {
                // the player's words live here on purpose, outside the save folder
                if (Path.GetFileName(oldFile) == PlayerWords.FileName) continue;
                string newFile = GetSavePath(Path.GetFileName(oldFile));
                if (!File.Exists(newFile)) File.Move(oldFile, newFile);
            }
        }

        // used by the editor buttons outside play mode, when Instance isn't set
        private static string FindSaveFolderSetting()
        {
            GameMaster master = FindFirstObjectByType<GameMaster>(FindObjectsInactive.Include);
            return master != null ? master.SaveFolder : "Saves";
        }

        // ---------- debug tools (buttons in the Inspector) ----------

        /// <summary>Writes the save file right now.</summary>
        public void SaveNow() => SaveGame.SaveNow();

        /// <summary>Puts every player stat at its best and clears the needs.</summary>
        public void FillPlayerStats()
        {
            PlayerStats stats = FindFirstObjectByType<PlayerStats>();
            if (stats == null) return;

            stats.Health = PlayerStats.MaxValue;
            stats.Rest = PlayerStats.MaxValue;
            stats.Hunger = PlayerStats.MaxValue;
            stats.Thirst = PlayerStats.MaxValue;
            stats.Inspiration = PlayerStats.MaxValue;
            stats.Motivation = PlayerStats.MaxValue;
            stats.PeeNeed = PlayerStats.MinValue;
            stats.PoopNeed = PlayerStats.MinValue;
            stats.Sickness = PlayerStats.MinValue;
        }

        public void AddMoney(float amount)
        {
            PlayerStats stats = FindFirstObjectByType<PlayerStats>();
            if (stats != null) stats.AddMoney(amount);
        }
    }
}
