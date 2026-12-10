using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Every word the player has come up with (game ideas, titles, inspiration letters), filed by the Review Database bank it
    /// belongs to. The Review Database mixes them in with its own words (see Player Word Cap on it).
    /// Kept in its own file, beside the save folder rather than in it, so it isn't part of progress: erasing the save data
    /// leaves it alone. GameMaster has a separate button to erase it.
    /// </summary>
    public static class PlayerWords
    {
        public const string FileName = "player_words.json";

        [Serializable]
        private class BankWords
        {
            public string Bank;
            public List<string> Words = new List<string>();
        }

        [Serializable]
        private class SaveData
        {
            public List<BankWords> Banks = new List<BankWords>();
        }

        private static SaveData _data;
        private static readonly List<string> Empty = new List<string>();

        /// <summary>Where the file lives: beside the save folder, so erasing saves doesn't touch it.</summary>
        public static string FilePath => System.IO.Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>Fires when a word is added, with the bank and the word.</summary>
        public static event Action<string, string> OnAdded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _data = null; OnAdded = null; }

        /// <summary>The player's words in this bank, as written. Empty if there are none.</summary>
        public static List<string> WordsIn(string bank)
        {
            BankWords found = Find(bank, false);
            return found != null ? found.Words : Empty;
        }

        /// <summary>How many words the player has given, across every bank.</summary>
        public static int Count
        {
            get
            {
                int n = 0;
                foreach (BankWords bank in Data.Banks) n += bank.Words.Count;
                return n;
            }
        }

        /// <summary>
        /// Files a word under a bank. Blank words, blank banks and words already in that bank (ignoring capitals and a
        /// pronoun tag like (she)) are skipped. Returns true if it was added. Use ReviewDatabase.KeepWord to also skip words
        /// the database already has.
        /// </summary>
        public static bool Add(string bank, string word)
        {
            word = (word ?? "").Trim();
            if (string.IsNullOrWhiteSpace(bank) || word.Length == 0) return false;

            BankWords words = Find(bank, true);
            foreach (string existing in words.Words)
            {
                if (SameWord(existing, word)) return false;
            }

            words.Words.Add(word);
            Save();
            OnAdded?.Invoke(words.Bank, word);
            return true;
        }

        /// <summary>Whether two words are the same, ignoring capitals and a pronoun tag like (she).</summary>
        public static bool SameWord(string a, string b)
        {
            return string.Equals(ReviewDatabase.SplitPronoun(a, out _), ReviewDatabase.SplitPronoun(b, out _), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Removes every word that matches (given its bank and the word) and writes the file. Used by the Review Database's
        /// clean up button, so it also works outside play mode. Returns how many were removed.
        /// </summary>
        public static int RemoveWhere(Func<string, string, bool> match)
        {
            int removed = 0;
            foreach (BankWords bank in Data.Banks)
            {
                string name = bank.Bank;
                removed += bank.Words.RemoveAll(word => match(name, word));
            }

            Data.Banks.RemoveAll(bank => bank.Words.Count == 0);
            if (removed > 0) WriteFile();
            return removed;
        }

        /// <summary>Deletes every word the player has given, and the file.</summary>
        public static void EraseAll()
        {
            _data = new SaveData();
            try
            {
                if (System.IO.File.Exists(FilePath)) System.IO.File.Delete(FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PlayerWords] Couldn't delete " + FilePath + ": " + e.Message);
            }

            Debug.Log("[PlayerWords] Erased the player's words.");
        }

        // -------------------------------------

        private static SaveData Data
        {
            get
            {
                if (_data == null) Load();
                return _data;
            }
        }

        private static BankWords Find(string bank, bool create)
        {
            string key = ReviewDatabase.Normalize(bank);
            foreach (BankWords words in Data.Banks)
            {
                if (ReviewDatabase.Normalize(words.Bank) == key) return words;
            }

            if (!create) return null;
            BankWords made = new BankWords { Bank = (bank ?? "").Trim() };
            Data.Banks.Add(made);
            return made;
        }

        private static void Load()
        {
            _data = new SaveData();
            if (!System.IO.File.Exists(FilePath)) return;

            try
            {
                SaveData loaded = JsonUtility.FromJson<SaveData>(System.IO.File.ReadAllText(FilePath));
                if (loaded != null && loaded.Banks != null) _data = loaded;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PlayerWords] Couldn't read " + FilePath + ": " + e.Message);
            }
        }

        // the words are written straight away, so they're kept even if the game is quit without saving progress. a test run
        // with saving turned off on the Master keeps them in memory only
        private static void Save()
        {
            if (!GameMaster.SavingEnabled || !Application.isPlaying) return;
            WriteFile();
        }

        private static void WriteFile()
        {
            try
            {
                System.IO.File.WriteAllText(FilePath, JsonUtility.ToJson(_data, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PlayerWords] Couldn't save to " + FilePath + ": " + e.Message);
            }
        }
    }
}
