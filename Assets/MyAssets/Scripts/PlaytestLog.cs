using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// A readable record of a playtest, written to playtest_log.txt in the save folder as the game is played. GameMaster adds
    /// it (turn it off with Write Playtest Log).
    ///   - every minute of play (paused time not counted): the player's stats and the house filth, then a count of the small
    ///     things done that minute (eating, cleaning, flushing...), listing only what happened
    ///   - as they happen: passing out, sleeping, sickness events, purchases, game development, with what they changed
    ///   - a summary at the end of each day, and when something was first done
    /// Other scripts report through the static methods, which do nothing without a log. A new game starts a new file and
    /// keeps the old one.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class PlaytestLog : MonoBehaviour
    {
        public const string FilePrefix = "playtest_log";
        private const string FileName = FilePrefix + ".txt";
        private const string SaveKey = "playtest";

        // how long developing can stop for and still count as the same go at it
        private const float WorkGap = 2.0f;

        private static PlaytestLog _instance;

        /// <summary>The stats at one moment, to tell what something changed.</summary>
        public struct Snapshot
        {
            public float[] Values;
        }

        private static readonly string[] Labels =
        {
            "Money", "EXP", "Health", "Rest", "Hunger", "Thirst", "Pee", "Poop", "Environment", "Sickness", "Inspiration", "Motivation",
        };

        [Serializable]
        private class SaveData
        {
            public float PlaySeconds;
            public int Day;
            public List<string> Firsts = new List<string>();

            // today so far
            public float Earned, Spent, ExpEarned, ExpSpent, ComputerSeconds, PhoneSeconds, DaySeconds;
            public List<string> GamesShipped = new List<string>();

            public float GameStartedAt = -1.0f;
        }

        private SaveData _data = new SaveData();
        private string _path;

        private PlayerStats _stats;
        private PlayerInteraction _player;
        private PlayerActions _actions;
        private PassOut _passOut;
        private GameDevApp _app;

        private Snapshot _last;
        private bool _hasLast;
        private float _sessionSeconds;
        private int _startFrame;

        // small things done since the last minute line, in the order they first happened
        private readonly List<string> _countKeys = new List<string>();
        private readonly Dictionary<string, float> _counts = new Dictionary<string, float>();
        private readonly Dictionary<string, float> _blockedAt = new Dictionary<string, float>();

        // the go at developing that's still going
        private string _work;
        private float _workFrom, _workTo, _workAt;
        private Snapshot _workBefore;

        private Snapshot _passOutBefore, _sickBefore;
        private bool _sick;

        private bool _paused;
        private float _pausedAt;
        private List<string> _settingsBefore;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _instance = null; }

        private void Awake()
        {
            _instance = this;
            _startFrame = Time.frameCount;
            _path = GameMaster.GetSavePath(FileName);

            if (SaveGame.HasSave) _data = SaveGame.Read<SaveData>(SaveKey) ?? new SaveData();
            else PutAwayOldLog();

            SaveGame.Register(SaveKey, () => _data);
        }

        private void Start()
        {
            _stats = FindFirstObjectByType<PlayerStats>();
            _player = FindFirstObjectByType<PlayerInteraction>();
            _actions = FindFirstObjectByType<PlayerActions>();
            _passOut = FindFirstObjectByType<PassOut>();
            _app = FindFirstObjectByType<GameDevApp>(FindObjectsInactive.Include);

            if (_passOut != null)
            {
                _passOut.OnPassedOut += PassedOut;
                _passOut.OnWokeUp += WokeUp;
                _passOut.OnSlept += Slept;
            }

            Write("");
            Write("=== Session started " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ", version " + Application.version +
                  ", " + Minutes(_data.PlaySeconds) + " played before this ===");
        }

        private void OnDestroy()
        {
            if (_passOut != null)
            {
                _passOut.OnPassedOut -= PassedOut;
                _passOut.OnWokeUp -= WokeUp;
                _passOut.OnSlept -= Slept;
            }

            if (_instance == this) _instance = null;
        }

        private void OnApplicationQuit()
        {
            EndWork();
            WriteCounts();
            // unless the minute's line has only just been written
            if (_hasLast && _data.PlaySeconds % 60.0f >= 1.0f) Line(StatLine(Now()));
            Write("=== Session ended " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + " after " + Minutes(_sessionSeconds) +
                  " (" + Minutes(_data.PlaySeconds) + " in total) ===");
        }

        private void LateUpdate()
        {
            if (_stats == null) return;

            WatchPause();
            if (_paused) return;

            float seconds = Mathf.Min(Time.unscaledDeltaTime, 0.5f);
            float before = _data.PlaySeconds;
            _data.PlaySeconds += seconds;
            _data.DaySeconds += seconds;
            _sessionSeconds += seconds;

            CheckDay();

            Snapshot now = Now();
            if (_hasLast)
            {
                Tally(now.Values[0] - _last.Values[0], ref _data.Earned, ref _data.Spent);
                Tally(now.Values[1] - _last.Values[1], ref _data.ExpEarned, ref _data.ExpSpent);
            }
            _last = now;
            _hasLast = true;

            ComputerTerminal terminal = _player != null ? _player.UsingComputer : null;
            if (terminal != null)
            {
                if (terminal.name.Contains("Phone")) _data.PhoneSeconds += seconds;
                else _data.ComputerSeconds += seconds;
            }

            if (_work != null && Time.unscaledTime - _workAt > WorkGap) EndWork();

            if (_sick && _actions != null && !_actions.IsInSicknessEvent)
            {
                _sick = false;
                Line("Sickness event over" + Changes(_sickBefore));
            }

            if (Mathf.FloorToInt(before / 60.0f) != Mathf.FloorToInt(_data.PlaySeconds / 60.0f))
            {
                Line(StatLine(now));
                WriteCounts();
            }
        }

        // ---------- for other scripts ----------

        /// <summary>Writes something that just happened.</summary>
        public static void Event(string text)
        {
            if (_instance == null) return;
            _instance.CheckDay();
            _instance.EndWork();
            _instance.Line(text);
        }

        /// <summary>Writes something that just happened, with what it changed since 'before'.</summary>
        public static void Event(string text, Snapshot before)
        {
            if (_instance != null) Event(text + _instance.Changes(before));
        }

        /// <summary>The stats right now, to hand to Event once something has changed them.</summary>
        public static Snapshot Now()
        {
            PlaytestLog log = _instance;
            if (log == null || log._stats == null) return default;

            PlayerStats s = log._stats;
            return new Snapshot
            {
                Values = new[]
                {
                    s.Money, log._app != null ? log._app.GameDevExp : 0, s.Health, s.Rest, s.Hunger, s.Thirst, s.PeeNeed, s.PoopNeed,
                    s.Environment, s.Sickness, s.Inspiration, s.Motivation,
                },
            };
        }

        /// <summary>Adds to this minute's count of a small thing, like "Flushed the toilet".</summary>
        public static void Count(string what, float amount = 1.0f)
        {
            if (_instance == null || amount <= 0.0f) return;

            if (!_instance._counts.ContainsKey(what))
            {
                _instance._countKeys.Add(what);
                _instance._counts[what] = 0.0f;
            }
            _instance._counts[what] += amount;
        }

        /// <summary>Something the player tried that the game said no to. Holding or mashing it only counts once.</summary>
        public static void Blocked(string why)
        {
            if (_instance == null) return;

            bool again = _instance._blockedAt.TryGetValue(why, out float at) && Time.unscaledTime - at < 1.0f;
            _instance._blockedAt[why] = Time.unscaledTime;
            if (!again) Count("Blocked: " + why);
        }

        /// <summary>Writes how long it took to first do this. Only ever once per game.</summary>
        public static void First(string what)
        {
            if (_instance == null || _instance._data.Firsts.Contains(what)) return;

            _instance._data.Firsts.Add(what);
            _instance.Line("First " + what + ", " + Minutes(_instance._data.PlaySeconds) + " in");
        }

        /// <summary>Called every frame Develop or Polish is doing something. Each go at it is written as one line.</summary>
        public static void Work(string what, float fromPercent, float toPercent, Snapshot before)
        {
            PlaytestLog log = _instance;
            if (log == null) return;

            if (log._work != what)
            {
                log.EndWork();
                log._work = what;
                log._workFrom = fromPercent;
                log._workBefore = before;
            }
            log._workTo = toPercent;
            log._workAt = Time.unscaledTime;
        }

        public static void GameStarted(string title, int complexity)
        {
            if (_instance == null) return;
            _instance._data.GameStartedAt = _instance._data.PlaySeconds;
            Event("Started a new game: \"" + title + "\" (complexity " + complexity + ")");
        }

        public static void GameShipped(string title, string details, Snapshot before)
        {
            if (_instance == null) return;

            SaveData data = _instance._data;
            string took = data.GameStartedAt >= 0.0f ? ", made in " + Minutes(data.PlaySeconds - data.GameStartedAt) + " of play" : "";
            data.GameStartedAt = -1.0f;
            data.GamesShipped.Add(title);
            Event("SHIPPED \"" + title + "\": " + details + took, before);
            First("game shipped");
        }

        public static void SicknessEvent(string kind, Snapshot before)
        {
            if (_instance == null) return;
            Event("SICKNESS EVENT: " + kind);
            _instance._sick = true;
            _instance._sickBefore = before;
        }

        // ---------- what's watched from here ----------

        private void PassedOut()
        {
            string cause = _stats.Health <= 0.0f ? "health ran out" : _stats.Rest <= 0.0f ? "exhaustion" : "other";
            _passOutBefore = Now();
            Event("PASSED OUT (" + cause + ")");
            Line("  " + StatLine(_passOutBefore));
        }

        private void WokeUp() => Event("Woke up after passing out", _passOutBefore);

        // the night has already changed the stats, and _last is still from before it
        private void Slept() => Event("SLEPT", _last);

        private void CheckDay()
        {
            // a continued game moves on to a fresh morning a frame after it starts, so the day isn't read until then
            if (DayCycle.Instance == null || Time.frameCount < _startFrame + 3) return;

            // shown as Days Passed on the wall calendar, so the first day is day 1
            int day = DayCycle.Instance.DaysPassed + 1;
            if (day == _data.Day) return;

            if (_data.Day > 0)
            {
                EndWork();
                WriteCounts();
                WriteDaySummary();
            }
            _data.Day = day;
            Write("");
            Write("---------- day " + day + " ----------");
        }

        private void WriteDaySummary()
        {
            float other = Mathf.Max(0.0f, _data.DaySeconds - _data.ComputerSeconds - _data.PhoneSeconds);
            Line("Day " + _data.Day + " summary: money earned $" + Number(_data.Earned) + ", spent $" + Number(_data.Spent) +
                 "; EXP earned " + Number(_data.ExpEarned) + ", spent " + Number(_data.ExpSpent) +
                 "; computer " + Minutes(_data.ComputerSeconds) + ", phone " + Minutes(_data.PhoneSeconds) + ", everything else " + Minutes(other) +
                 "; games shipped " + _data.GamesShipped.Count +
                 (_data.GamesShipped.Count > 0 ? " (" + string.Join(", ", _data.GamesShipped) + ")" : ""));

            _data.Earned = _data.Spent = _data.ExpEarned = _data.ExpSpent = 0.0f;
            _data.ComputerSeconds = _data.PhoneSeconds = _data.DaySeconds = 0.0f;
            _data.GamesShipped.Clear();
        }

        private void WatchPause()
        {
            if (PauseMenu.IsPaused == _paused) return;
            _paused = PauseMenu.IsPaused;

            if (_paused)
            {
                _pausedAt = Time.realtimeSinceStartup;
                _settingsBefore = Settings();
                return;
            }

            Count("Paused (seconds)", Time.realtimeSinceStartup - _pausedAt);

            List<string> after = Settings();
            for (int i = 0; _settingsBefore != null && i < after.Count; i++)
            {
                if (after[i] != _settingsBefore[i]) Event("Changed a setting: " + _settingsBefore[i] + " -> " + after[i]);
            }
        }

        private static List<string> Settings() => new List<string>
        {
            "Master volume " + GameSettings.MasterVolume.ToString("0.00"),
            "Music volume " + GameSettings.MusicVolume.ToString("0.00"),
            "Effects volume " + GameSettings.EffectsVolume.ToString("0.00"),
            "Ambience volume " + GameSettings.AmbienceVolume.ToString("0.00"),
            "Mouse sensitivity " + GameSettings.MouseSensitivity.ToString("0.00"),
            "Invert Y " + GameSettings.InvertY,
            "Field of view " + GameSettings.FieldOfView.ToString("0"),
            "Display mode " + GameSettings.DisplayMode,
            "Resolution " + GameSettings.ResolutionWidth + "x" + GameSettings.ResolutionHeight,
            "VSync " + GameSettings.VSync,
            "Frame cap " + GameSettings.FrameCap,
            "Render scale " + GameSettings.RenderScale.ToString("0.00"),
            "Shadows " + GameSettings.Shadows,
            "Anti-aliasing " + GameSettings.AntiAliasing,
            "Ambient occlusion " + GameSettings.AmbientOcclusion,
            "FPS counter " + GameSettings.ShowFps,
        };

        // ---------- writing ----------

        private void EndWork()
        {
            if (_work == null) return;

            string what = _work;
            _work = null;
            Line(what + ": " + _workFrom.ToString("0") + "% -> " + _workTo.ToString("0") + "%" + Changes(_workBefore));
        }

        private void WriteCounts()
        {
            if (_countKeys.Count == 0) return;

            var text = new StringBuilder("  Since last: ");
            for (int i = 0; i < _countKeys.Count; i++)
            {
                if (i > 0) text.Append(", ");
                text.Append(_countKeys[i]).Append(" x").Append(_counts[_countKeys[i]].ToString("0.#"));
            }
            _countKeys.Clear();
            _counts.Clear();
            Write(text.ToString());
        }

        private static string StatLine(Snapshot snapshot)
        {
            if (snapshot.Values == null) return "";

            var text = new StringBuilder();
            for (int i = 0; i < Labels.Length; i++) text.Append(Labels[i]).Append(' ').Append(Number(snapshot.Values[i])).Append(", ");
            return text.Append("House filth ").Append(Number(EnvironmentChecker.TotalDirt)).ToString();
        }

        // " | Money +120, Motivation -20", or nothing if nothing moved
        private string Changes(Snapshot before)
        {
            Snapshot now = Now();
            if (before.Values == null || now.Values == null) return "";

            var text = new StringBuilder();
            for (int i = 0; i < Labels.Length; i++)
            {
                float change = now.Values[i] - before.Values[i];
                if (Mathf.Abs(change) < 0.5f) continue;
                text.Append(text.Length == 0 ? " | " : ", ").Append(Labels[i]).Append(change > 0.0f ? " +" : " ").Append(Number(change))
                    .Append(" (now ").Append(Number(now.Values[i])).Append(')');
            }
            return text.ToString();
        }

        private static void Tally(float change, ref float gained, ref float lost)
        {
            if (change > 0.0f) gained += change;
            else lost -= change;
        }

        private static string Number(float value) => value.ToString("0");

        private static string Minutes(float seconds) => seconds < 60.0f ? Number(seconds) + " sec" : (seconds / 60.0f).ToString("0.#") + " min";

        // a line stamped with the total time played
        private void Line(string text)
        {
            int total = Mathf.FloorToInt(_data.PlaySeconds);
            Write("[" + total / 3600 + ":" + (total / 60 % 60).ToString("00") + ":" + (total % 60).ToString("00") + "] " + text);
        }

        // appended straight away, so a crash loses nothing
        private void Write(string line)
        {
            try
            {
                File.AppendAllText(_path, line + Environment.NewLine);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PlaytestLog] Couldn't write to " + _path + ": " + e.Message);
            }
        }

        // a new game: the last game's log is kept under its own name
        private void PutAwayOldLog()
        {
            try
            {
                if (!File.Exists(_path)) return;
                File.Move(_path, GameMaster.GetSavePath(FilePrefix + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".txt"));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PlaytestLog] Couldn't keep the old log: " + e.Message);
            }
        }
    }
}
