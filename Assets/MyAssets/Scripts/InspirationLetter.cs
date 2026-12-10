using TMPro;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// An inspiration exercise: a letter asking the player for a word, like "something you can _____ in my game".
    /// Put it next to Item on the letter. Using it while held opens the writing prompt (LetterWriter); the word written shows
    /// on the paper and can be changed until it's mailed. Mailing it (a Mailbox) files the word with the player's words and
    /// gives Inspiration. Made by InspirationLetters each day, which picks the sentence from the Review Database.
    /// </summary>
    [RequireComponent(typeof(Item))]
    public class InspirationLetter : MonoBehaviour, IUsable, IUseCanMiss, ISaveState
    {
        [Tooltip("The paper's text. Found in the letter's children if left empty")]
        public TMP_Text Text;
        [Tooltip("The paper's text. {letter} is the sentence with the blank or the word written in, {bank} is the kind of word it wants")]
        [TextArea(3, 8)] public string Format = "<b>INSPIRATION EXERCISE</b>\n\n{letter}\n\n<size=70%>Write in your own {bank}, then mail it.</size>";
        [Tooltip("Shown in the sentence until a word is written in")]
        public string Blank = "_______";
        [Tooltip("Wrapped around the player's word on the paper. {word} is the word")]
        public string AnswerStyle = "<u>{word}</u>";

        /// <summary>The Review Database the letter came from, which files the player's word when it's mailed.</summary>
        public ReviewDatabase Reviews { get; private set; }

        /// <summary>The bank the player's word goes into, like Verb.</summary>
        public string Bank { get; private set; }

        /// <summary>The word the player wrote in. Empty until they have.</summary>
        public string Answer { get; private set; } = "";

        /// <summary>Whether a word has been written in, so it can be mailed.</summary>
        public bool IsFilled => !string.IsNullOrWhiteSpace(Answer);

        /// <summary>Whether the letter was set up with a sentence that has a blank.</summary>
        public bool IsReady => !string.IsNullOrEmpty(Bank);

        public bool LastUseWorked { get; private set; }
        public bool CanUseNow => IsReady && !LetterWriter.IsOpen;

        private string _before = "";
        private string _after = "";
        private bool _article;

        private void Awake()
        {
            if (Text == null) Text = GetComponentInChildren<TMP_Text>(true);
        }

        /// <summary>
        /// Fills the letter from one of the Review Database's inspiration letters. Every token but the blank is filled in
        /// straight away, so the sentence stays the same while the player thinks. Returns false if it has no blank.
        /// </summary>
        public bool Setup(ReviewDatabase reviews, string letter)
        {
            if (reviews == null || !reviews.SplitLetter(letter, out string before, out string after, out string bank, out bool article))
            {
                Debug.LogWarning("InspirationLetter: the letter has no bank token for the player to fill in:\n" + letter, this);
                return false;
            }

            // the blank is swapped for a marker so the rest is written as one sentence (capitals, pronouns, the same word twice)
            const char marker = '\u0001';
            string written = reviews.Write(before + marker + after, null);
            int split = written.IndexOf(marker);
            _before = split >= 0 ? written.Substring(0, split) : written;
            _after = split >= 0 ? written.Substring(split + 1) : "";

            Reviews = reviews;
            Bank = bank;
            _article = article;
            Answer = "";
            Refresh();
            return true;
        }

        /// <summary>Writes the player's word in, or rubs it out with an empty one.</summary>
        public void SetAnswer(string word)
        {
            Answer = (word ?? "").Trim();
            Refresh();
        }

        /// <summary>The sentence as it reads now, blank or filled in, without the paper's heading.</summary>
        public string Sentence => Preview(Answer);

        /// <summary>The sentence with this word in the blank, like the writing prompt shows while typing. Blank if the word is empty.</summary>
        public string Preview(string word)
        {
            word = (word ?? "").Trim();
            bool filled = word.Length > 0;

            string article = "";
            if (_article) article = filled ? (ReviewDatabase.StartsWithVowel(word) ? "an " : "a ") : "a(n) ";

            // a word at the start of the sentence gets a capital, like the database does for its own words
            if (_before.Trim().Length == 0)
            {
                if (article.Length > 0) article = char.ToUpperInvariant(article[0]) + article.Substring(1);
                else if (filled) word = char.ToUpperInvariant(word[0]) + word.Substring(1);
            }

            return _before + article + (filled ? AnswerStyle.Replace("{word}", "<noparse>" + word + "</noparse>") : Blank) + _after;
        }

        public void OnUse(PlayerStats user)
        {
            LastUseWorked = false;
            if (!CanUseNow || user == null) return;

            PassOut player = user.GetComponent<PassOut>();
            LastUseWorked = LetterWriter.Open(this, player);
        }

        // ---------- saving ----------

        [System.Serializable]
        private class LetterState
        {
            public string Before;
            public string After;
            public string Bank;
            public bool Article;
            public string Answer;
        }

        string ISaveState.SaveState()
        {
            if (!IsReady) return "";
            return JsonUtility.ToJson(new LetterState { Before = _before, After = _after, Bank = Bank, Article = _article, Answer = Answer });
        }

        void ISaveState.LoadState(string state)
        {
            LetterState saved = JsonUtility.FromJson<LetterState>(state);
            if (saved == null || string.IsNullOrEmpty(saved.Bank)) return;

            _before = saved.Before ?? "";
            _after = saved.After ?? "";
            Bank = saved.Bank;
            _article = saved.Article;
            Answer = saved.Answer ?? "";

            // the database that files the word when it's mailed
            InspirationLetters sender = FindFirstObjectByType<InspirationLetters>();
            if (sender != null) Reviews = sender.Reviews;
            Refresh();
        }

        private void Refresh()
        {
            if (Text == null) return;
            Text.text = Format.Replace("{letter}", Sentence).Replace("{bank}", (Bank ?? "word").ToLowerInvariant());
        }
    }
}
