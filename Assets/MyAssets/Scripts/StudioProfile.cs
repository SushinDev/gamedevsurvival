using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>What a studio rank needs, besides enough games.</summary>
    public enum StudioRankCondition
    {
        Always,         // nothing else. put these last, as the fallback
        CultFollowing,  // at least Share of the games are Very Good, and at least Share are Very Bad (and at least one of each)
        MostlyGood,     // more than Share of the games got a Good review (Very Good counts)
        MostlyBad,      // more than Share of the games got a Bad review (Very Bad counts)
    }

    /// <summary>One status the player's studio can have, shown at the bottom of the computer's home screen.</summary>
    [Serializable]
    public class StudioRank
    {
        public string Name = "Known";
        [Tooltip("Fewest games shipped to get this status")]
        [Min(0)] public int MinGames = 5;
        [Tooltip("Always: just enough games. Cult Following: at least Share of the games Very Good and at least Share Very Bad. " +
                 "Mostly Good / Mostly Bad: more than Share of the games Good (Very Good counts) or Bad (Very Bad counts)")]
        public StudioRankCondition Condition = StudioRankCondition.Always;
        [Tooltip("0 to 1. What the condition compares against, like 0.5 for 'more than half'")]
        [Range(0.0f, 1.0f)] public float Share = 0.5f;
        public Color Color = Color.white;
        [Tooltip("Shown under the status. Written like a review: *Studio Name* is the studio's name, and bank tokens like " +
                 "*Positive Adjective* work. Picked once when the status changes, so it doesn't change every visit. Blank shows nothing")]
        [TextArea(1, 4)] public string Blurb = "";

        public StudioRank() { }

        public StudioRank(string name, int minGames, StudioRankCondition condition, float share, Color color, string blurb)
        {
            Name = name; MinGames = minGames; Condition = condition; Share = share; Color = color; Blurb = blurb;
        }
    }

    /// <summary>What the studio part of the save file holds.</summary>
    [Serializable]
    public class StudioSaveData
    {
        public string StudioName = "";
        public string Rank = "";
        public string Blurb = "";
        [Tooltip("The name the blurb was written with, so renaming writes a new one")]
        public string BlurbName = "";
    }

    /// <summary>
    /// The player's studio: its name, which they can click and change on the computer's home screen, and its status,
    /// worked out from every game they've shipped and shown at the bottom of the home screen. Also writes how many games
    /// of each rating they've made on the Reviews screen. Put it next to the GameDevApp.
    /// </summary>
    public class StudioProfile : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Found on this object if left empty")]
        public GameDevApp App;
        [Tooltip("The studio name at the top of the home screen. Click it to type a new name")]
        public ComputerTextField NameField;
        [Tooltip("A button by the studio name (like a pencil). Clicking it starts typing a new name, same as clicking the name")]
        public Button EditButton;
        [Tooltip("Shown behind the studio name only while a new name is being typed, so it looks like a box to type in. " +
                 "Put it just before the name in the hierarchy so it draws behind the text")]
        public GameObject NameEditBox;
        [Tooltip("The status and its blurb, at the bottom of the home screen")]
        public TMP_Text StatusText;
        [Tooltip("How many games of each rating, on the Reviews screen")]
        public TMP_Text TotalsText;

        [Header("Studio Name")]
        [Tooltip("The name before the player changes it")]
        public string DefaultStudioName = "My Computer";
        [Tooltip("The studio's name. Loaded from the save file while playing")]
        public string StudioName = "";

        [Header("Very Good and Very Bad")]
        [Tooltip("A Good game scoring at least this (0 to 1) counts as Very Good")]
        [Range(0.0f, 1.0f)] public float VeryGoodScore = 0.8f;
        [Tooltip("A Bad game scoring under this (0 to 1) counts as Very Bad")]
        [Range(0.0f, 1.0f)] public float VeryBadScore = 0.15f;

        [Header("Status")]
        [Tooltip("Written before the status name")]
        public string StatusLabel = "Status: ";
        [Tooltip("Checked from the top. The first one the player has enough games for, whose condition is met, is their status. " +
                 "Add ranks for more games above the ones for fewer")]
        public List<StudioRank> Ranks = new List<StudioRank>
        {
            new StudioRank("Cult Following", 5, StudioRankCondition.CultFollowing, 0.05f, new Color(0.75f, 0.45f, 1.0f),
                           "*Studio Name* makes the *positive adjective* and *negative adjective* games around, but when they hit, they hit."),
            new StudioRank("Respected", 5, StudioRankCondition.MostlyGood, 0.5f, new Color(0.37f, 0.83f, 0.37f),
                           "*Studio Name* has a great track record for making *positive adjective* games!"),
            new StudioRank("Disrespected", 5, StudioRankCondition.MostlyBad, 0.5f, new Color(0.88f, 0.31f, 0.31f),
                           "I am terrified at the prospect of *Studio Name* releasing another game."),
            new StudioRank("Known", 5, StudioRankCondition.Always, 0.5f, Color.white,
                           "*Studio Name* is a new game developer!"),
            new StudioRank("Unknown", 0, StudioRankCondition.Always, 0.5f, new Color(0.62f, 0.62f, 0.62f), ""),
        };

        [Header("Rating Colors (Reviews screen totals)")]
        public Color VeryGoodColor = new Color(0.25f, 0.95f, 0.55f);
        public Color GoodColor = new Color32(0x5F, 0xD3, 0x5F, 0xFF);
        public Color AverageColor = new Color32(0xE0, 0xC0, 0x40, 0xFF);
        public Color BadColor = new Color32(0xE0, 0x50, 0x50, 0xFF);
        public Color VeryBadColor = new Color(0.62f, 0.18f, 0.18f);

        private const string SaveKey = "studio";

        private string _rank = "";
        private string _blurb = "";
        private string _blurbName = "";
        private int _shownGames = -1;
        private string _shownName;
        private bool _homeWasOpen, _libraryWasOpen;
        private bool _editing;

        /// <summary>The studio's name, or the default if it hasn't been named.</summary>
        public string CurrentName => string.IsNullOrWhiteSpace(StudioName) ? DefaultStudioName : StudioName;

        private void Awake()
        {
            if (App == null) App = GetComponent<GameDevApp>();

            SaveGame.Register(SaveKey, Capture);
            StudioSaveData data = SaveGame.Read<StudioSaveData>(SaveKey);
            if (data != null)
            {
                StudioName = data.StudioName ?? "";
                _rank = data.Rank ?? "";
                _blurb = data.Blurb ?? "";
                _blurbName = data.BlurbName ?? "";
            }

            if (NameField != null)
            {
                NameField.Placeholder = DefaultStudioName;
                NameField.Value = CurrentName;
                NameField.OnSubmitted += _ => ComputerTextField.Unfocus();
                if (EditButton != null) EditButton.onClick.AddListener(NameField.Focus);
            }
        }

        private void OnDestroy() => SaveGame.Unregister(SaveKey, Capture);

        private StudioSaveData Capture() => new StudioSaveData { StudioName = StudioName, Rank = _rank, Blurb = _blurb, BlurbName = _blurbName };

        private void Update()
        {
            UpdateNameField();

            bool homeOpen = App != null && App.HomePanel != null && App.HomePanel.activeInHierarchy;
            bool libraryOpen = App != null && App.LibraryPanel != null && App.LibraryPanel.activeInHierarchy;
            int games = App != null ? App.Games.Count : 0;
            bool changed = games != _shownGames || CurrentName != _shownName;

            if (homeOpen && (!_homeWasOpen || changed)) RefreshStatus();
            if (libraryOpen && (!_libraryWasOpen || changed)) RefreshTotals();
            if ((homeOpen || libraryOpen) && changed) { _shownGames = games; _shownName = CurrentName; }

            _homeWasOpen = homeOpen;
            _libraryWasOpen = libraryOpen;
        }

        // the new name is kept once the player stops typing (Enter, or clicking anywhere else). left empty, the old one comes back
        private void UpdateNameField()
        {
            if (NameField == null) return;

            bool focused = ComputerTextField.Focused == NameField;
            if (NameEditBox != null && NameEditBox.activeSelf != focused) NameEditBox.SetActive(focused);
            if (focused) { _editing = true; return; }
            if (!_editing) return;
            _editing = false;

            string typed = Clean(NameField.Value);
            if (typed.Length > 0 && typed != CurrentName)
            {
                StudioName = typed;
                SaveGame.RequestSave();
            }

            NameField.Value = CurrentName;
        }

        private static string Clean(string name)
        {
            // stars would be read as tokens in the blurb
            return (name ?? "").Replace("*", "").Trim();
        }

        // -------------------------------------
        // Status

        /// <summary>The rank the studio has right now, from every game shipped.</summary>
        public StudioRank CurrentRank()
        {
            Tally tally = Count();

            foreach (StudioRank rank in Ranks)
            {
                if (rank == null || tally.Total < rank.MinGames) continue;
                if (Meets(rank, tally)) return rank;
            }

            return null;
        }

        private static bool Meets(StudioRank rank, Tally tally)
        {
            float total = Mathf.Max(1, tally.Total);

            switch (rank.Condition)
            {
                case StudioRankCondition.CultFollowing:
                    return tally.VeryGood > 0 && tally.VeryBad > 0 && tally.VeryGood / total >= rank.Share && tally.VeryBad / total >= rank.Share;
                case StudioRankCondition.MostlyGood:
                    return (tally.VeryGood + tally.Good) / total > rank.Share;
                case StudioRankCondition.MostlyBad:
                    return (tally.VeryBad + tally.Bad) / total > rank.Share;
                default:
                    return true;
            }
        }

        private void RefreshStatus()
        {
            if (StatusText == null) return;

            StudioRank rank = CurrentRank();
            if (rank == null)
            {
                StatusText.text = "";
                return;
            }

            // a new blurb only when the status or the name changes, so it reads the same every time the computer is opened
            string name = CurrentName;
            if (rank.Name != _rank || name != _blurbName)
            {
                _rank = rank.Name;
                _blurbName = name;
                _blurb = WriteBlurb(rank.Blurb, name);
                SaveGame.RequestSave();
            }

            string text = StatusLabel + "<color=#" + ColorUtility.ToHtmlStringRGB(rank.Color) + ">" + rank.Name + "</color>";
            if (_blurb.Length > 0) text += "\n<size=70%><i>\"" + _blurb + "\"</i></size>";
            StatusText.text = text;
        }

        private string WriteBlurb(string template, string name)
        {
            if (string.IsNullOrWhiteSpace(template)) return "";

            // the name goes in first, so the rest is filled in by the review database like any review
            string text = ReplaceToken(template, "studio name", Escape(name));
            ReviewDatabase words = App != null ? App.Reviews : null;
            return words != null ? words.Write(text, null) : text;
        }

        // swaps every *token* that matches (capitals and spaces don't matter) for the replacement
        private static string ReplaceToken(string text, string token, string replacement)
        {
            StringBuilder output = new StringBuilder();
            int i = 0;

            while (i < text.Length)
            {
                int open = text.IndexOf('*', i);
                int close = open >= 0 ? text.IndexOf('*', open + 1) : -1;
                if (open < 0 || close < 0) { output.Append(text, i, text.Length - i); break; }

                output.Append(text, i, open - i);
                string inside = text.Substring(open + 1, close - open - 1);
                if (ReviewDatabase.Normalize(inside) == token) output.Append(replacement);
                else output.Append(text, open, close - open + 1);
                i = close + 1;
            }

            return output.ToString();
        }

        private static string Escape(string text) => (text ?? "").Replace("<", "<noparse><</noparse>");

        // -------------------------------------
        // Reviews screen totals

        private struct Tally
        {
            public int VeryGood, Good, Average, Bad, VeryBad;
            public int Total => VeryGood + Good + Average + Bad + VeryBad;
        }

        private Tally Count()
        {
            Tally tally = new Tally();
            if (App == null) return tally;

            foreach (FinishedGame game in App.Games)
            {
                if (game == null) continue;

                if (game.Rating == "Good")
                {
                    if (game.Score >= VeryGoodScore) tally.VeryGood++;
                    else tally.Good++;
                }
                else if (game.Rating == "Bad")
                {
                    if (game.Score < VeryBadScore) tally.VeryBad++;
                    else tally.Bad++;
                }
                else tally.Average++;
            }

            return tally;
        }

        private void RefreshTotals()
        {
            if (TotalsText == null) return;

            Tally tally = Count();
            if (tally.Total == 0)
            {
                TotalsText.text = "";
                return;
            }

            TotalsText.text = "<b>" + tally.Total + (tally.Total == 1 ? " game" : " games") + " shipped</b>\n" +
                              Part("Very Good", tally.VeryGood, VeryGoodColor) + "   " +
                              Part("Good", tally.Good, GoodColor) + "   " +
                              Part("Average", tally.Average, AverageColor) + "   " +
                              Part("Bad", tally.Bad, BadColor) + "   " +
                              Part("Very Bad", tally.VeryBad, VeryBadColor);
        }

        private static string Part(string label, int count, Color color)
        {
            return "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + label + " " + count + "</color>";
        }
    }
}
