using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// The one save file. Every script that keeps something between sessions puts it in here under its own key (a
    /// "section"), and the whole lot is written to save.json in one go, so it can never be half saved.
    ///
    /// For a script that saves something:
    ///   - On start, read what was saved: SaveGame.Read&lt;MyData&gt;("my key") (null if nothing was).
    ///   - Register what to save: SaveGame.Register("my key", () =&gt; new MyData { ... }). It's asked for it at every save.
    ///   - When something important changes, call SaveGame.RequestSave() (it's written once at the end of the frame).
    /// The game also saves by itself every few minutes, at the start of each day and when the game closes (Autosave on
    /// the Game Master), and the room (items, poop, stains) is saved along with everything else by SaveRunner.
    /// </summary>
    public static class SaveGame
    {
        public const string FileName = "save.json";
        public const int Version = 1;

        [Serializable]
        private class Section
        {
            public string Key;
            public string Json;
        }

        [Serializable]
        private class SaveFile
        {
            public int Version = SaveGame.Version;
            public string SavedAt;
            public List<Section> Sections = new List<Section>();
        }

        // the separate files each script used to write, and the section each one became
        private static readonly (string File, string Key)[] OldFiles =
        {
            ("days.json", "days"),
            ("player.json", "player"),
            ("store.json", "store"),
            ("inspiration_letters.json", "letters"),
            ("GameDevSave.json", "gamedev"),
        };

        private static Dictionary<string, string> _sections;
        private static readonly Dictionary<string, Func<object>> _writers = new Dictionary<string, Func<object>>();
        private static bool _hasSave;
        private static bool _fromOldFiles;
        private static bool _saveRequested;
        private static bool _stopped;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _sections = null;
            _writers.Clear();
            _hasSave = false;
            _fromOldFiles = false;
            _saveRequested = false;
            _stopped = false;
        }

        /// <summary>Where the save file is.</summary>
        public static string FilePath => GameMaster.GetSavePath(FileName);

        /// <summary>True when there's a saved game to carry on from (false on a brand new game, or with saving off).</summary>
        public static bool HasSave
        {
            get
            {
                EnsureLoaded();
                return _hasSave;
            }
        }

        /// <summary>Whether a save is waiting to be written at the end of this frame.</summary>
        public static bool SaveRequested => _saveRequested;

        /// <summary>What was saved under this key, or null if nothing was (or saving is off).</summary>
        public static T Read<T>(string key) where T : class
        {
            EnsureLoaded();
            if (!_sections.TryGetValue(key, out string json) || string.IsNullOrEmpty(json)) return null;

            try
            {
                return JsonUtility.FromJson<T>(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveGame] Couldn't read the '" + key + "' part of the save: " + e.Message);
                return null;
            }
        }

        /// <summary>Asks for this key's data at every save. The latest registration for a key wins.</summary>
        public static void Register(string key, Func<object> writer)
        {
            if (string.IsNullOrEmpty(key) || writer == null) return;
            _writers[key] = writer;
        }

        /// <summary>Stops asking for this key's data. What was last saved under it is kept in the file.</summary>
        public static void Unregister(string key, Func<object> writer = null)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (writer == null || (_writers.TryGetValue(key, out Func<object> current) && current == writer)) _writers.Remove(key);
        }

        /// <summary>Saves at the end of this frame. Calling it many times in one frame still only saves once.</summary>
        public static void RequestSave()
        {
            if (!GameMaster.SavingEnabled || !Application.isPlaying) return;

            // without a Master to run it, there's nothing to wait for the end of the frame, so it's written straight away
            if (SaveRunner.Instance == null) SaveNow();
            else _saveRequested = true;
        }

        /// <summary>Writes the save file now, with everything every registered script has.</summary>
        public static void SaveNow()
        {
            _saveRequested = false;
            if (_stopped || !GameMaster.SavingEnabled || !Application.isPlaying) return;

            EnsureLoaded();

            // start from what was loaded, so anything not in the scene right now isn't lost
            foreach (KeyValuePair<string, Func<object>> writer in new List<KeyValuePair<string, Func<object>>>(_writers))
            {
                try
                {
                    object data = writer.Value();
                    if (data != null) _sections[writer.Key] = JsonUtility.ToJson(data);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[SaveGame] Couldn't collect the '" + writer.Key + "' part of the save, so the last saved one is kept: " + e);
                }
            }

            SaveFile file = new SaveFile { SavedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") };
            foreach (KeyValuePair<string, string> section in _sections) file.Sections.Add(new Section { Key = section.Key, Json = section.Value });

            string path = FilePath;
            string temp = path + ".tmp";

            try
            {
                // written next to it first, then swapped in, so a crash mid-write can't leave a broken save
                File.WriteAllText(temp, JsonUtility.ToJson(file, true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
                _hasSave = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveGame] Couldn't save to " + path + ": " + e.Message);
                return;
            }

            if (_fromOldFiles) PutAwayOldFiles();
            if (GameMaster.Debugging) Debug.Log("[SaveGame] Saved " + file.Sections.Count + " parts to " + path);
        }

        /// <summary>
        /// Forgets what was loaded, so the next read loads the file again. Used after the save is erased. Erased during play,
        /// nothing more is saved until play starts again, or the game would just save it all back.
        /// </summary>
        public static void Forget()
        {
            if (Application.isPlaying && _sections != null) _stopped = true;
            _sections = null;
            _hasSave = false;
            _fromOldFiles = false;
            _saveRequested = false;
        }

        // -------------------------------------

        private static void EnsureLoaded()
        {
            if (_sections != null) return;

            _sections = new Dictionary<string, string>();
            _hasSave = false;
            _fromOldFiles = false;
            if (!GameMaster.SavingEnabled) return;

            string path = FilePath;
            if (File.Exists(path))
            {
                try
                {
                    SaveFile file = JsonUtility.FromJson<SaveFile>(File.ReadAllText(path));
                    if (file != null && file.Sections != null)
                    {
                        foreach (Section section in file.Sections)
                        {
                            if (section != null && !string.IsNullOrEmpty(section.Key)) _sections[section.Key] = section.Json;
                        }
                    }
                    _hasSave = true;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[SaveGame] Couldn't read the save file " + path + ", so the game starts fresh: " + e.Message);
                }
                return;
            }

            // no save yet, but there may be the separate files from before there was one save file
            foreach ((string oldFile, string key) in OldFiles)
            {
                string oldPath = GameMaster.GetSavePath(oldFile);
                if (!File.Exists(oldPath)) continue;

                try
                {
                    _sections[key] = File.ReadAllText(oldPath);
                    _hasSave = true;
                    _fromOldFiles = true;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[SaveGame] Couldn't read the old save file " + oldPath + ": " + e.Message);
                }
            }

            if (_fromOldFiles) Debug.Log("[SaveGame] Brought the old separate save files into " + FileName + ".");
        }

        // once their data is safely in the new file, the old files are moved aside (not deleted) so they aren't read again
        private static void PutAwayOldFiles()
        {
            _fromOldFiles = false;
            string folder = Path.Combine(GameMaster.SaveFolderPath, "Old Save Files");

            foreach ((string oldFile, string _) in OldFiles)
            {
                string oldPath = GameMaster.GetSavePath(oldFile);
                if (!File.Exists(oldPath)) continue;

                try
                {
                    Directory.CreateDirectory(folder);
                    string moved = Path.Combine(folder, oldFile);
                    if (File.Exists(moved)) File.Delete(moved);
                    File.Move(oldPath, moved);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[SaveGame] Couldn't move the old save file " + oldPath + " aside: " + e.Message);
                }
            }
        }
    }
}
