using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace StarterAssets
{
    public enum ReviewPreviewKind { Review, Title, Letter }

    /// <summary>On a list of reviews, titles or letters: each entry gets a Preview button under it that fills it with random words.</summary>
    public class ReviewPreviewAttribute : PropertyAttribute
    {
        public readonly ReviewPreviewKind Kind;
        public readonly int Complexity;
        public readonly int MinLines, MaxLines;

        /// <summary>A review in this complexity's list.</summary>
        public ReviewPreviewAttribute(int complexity) { Kind = ReviewPreviewKind.Review; Complexity = complexity; MinLines = 2; MaxLines = 6; }
        public ReviewPreviewAttribute(ReviewPreviewKind kind, int minLines, int maxLines) { Kind = kind; Complexity = 3; MinLines = minLines; MaxLines = maxLines; }
    }

    /// <summary>A named list of words that reviews can pull from at random, like Person or Place.</summary>
    [Serializable]
    public class WordBank
    {
        [Tooltip("What reviews write between stars to use this bank. 'Body Part' is used as *Body Part*")]
        public string Name = "New Bank";
        [Tooltip("One entry per line. A person can end in (he), (she), (they) or (it) so *they* / *them* / *their* in the review match them")]
        [TextArea(4, 20)] public string Words = "";
        [Tooltip("Other banks whose words also belong in this one, one bank name per line. e.g. a Noun bank including " +
                 "Thing, Person, Food and Place. Their words are added to this bank's own Words, and follow any changes to them")]
        [TextArea(1, 8)] public string Includes = "";

        /// <summary>The Includes box as bank names, blank lines skipped.</summary>
        public List<string> IncludedNames
        {
            get
            {
                List<string> names = new List<string>();
                foreach (string line in (Includes ?? "").Split('\n'))
                {
                    string name = line.Trim();
                    if (name.Length > 0) names.Add(name);
                }
                return names;
            }
        }

        // the Words box split into lines, cached until it changes. only this bank's own words; see ReviewDatabase.EntriesOf
        [NonSerialized] private string _parsedFrom;
        [NonSerialized] private List<string> _entries;

        public List<string> Entries
        {
            get
            {
                if (_entries == null || _parsedFrom != Words)
                {
                    _parsedFrom = Words;
                    _entries = new List<string>();

                    foreach (string line in (Words ?? "").Split('\n'))
                    {
                        string entry = line.Trim();
                        if (entry.Length > 0) _entries.Add(entry);
                    }
                }

                return _entries;
            }
        }

        public WordBank() { }
        public WordBank(string name, params string[] words) { Name = name; Words = string.Join("\n", words); }
    }

    /// <summary>Where a word the player came up with comes from.</summary>
    public enum PlayerWordSource
    {
        GameTitle, MechanicVerb, MechanicGerund, Subject, SubjectPlural, Location, Character, Style, Goal,
    }

    /// <summary>Which bank one kind of the player's words is filed under.</summary>
    [Serializable]
    public class PlayerWordBank
    {
        public PlayerWordSource Source;
        [Tooltip("The bank the words go into. Leave blank to not keep this kind of word")]
        public string Bank = "";

        public PlayerWordBank() { }
        public PlayerWordBank(PlayerWordSource source, string bank) { Source = source; Bank = bank; }
    }

    /// <summary>
    /// Every review the game can give, plus the word banks they pull random words from. Make one with
    /// Create > Game Dev > Review Database and drop it on the computer's GameDevApp. The rules for writing reviews are in
    /// <see cref="Guide"/>, which is also shown at the top of the asset's Inspector.
    /// </summary>
    [CreateAssetMenu(fileName = "ReviewDatabase", menuName = "Game Dev/Review Database")]
    public class ReviewDatabase : ScriptableObject
    {
        public const string Guide =
            "HOW TO WRITE A REVIEW\n" +
            "Write the review as normal text. Put a word between stars where the game should fill one in, like *Game Title*. " +
            "Capitals don't matter inside the stars, and the first word of a sentence is capitalized for you.\n\n" +
            "THE PLAYER'S GAME (always start with 'Game')\n" +
            "  Every game (complexity 1 and up):\n" +
            "  *Game Title*        the game's name\n" +
            "  *Game Verb*         the core mechanic, e.g. fight\n" +
            "  *Game Gerund*       its -ing form, e.g. fighting\n" +
            "  *Game Noun*         the core subject, e.g. rat\n" +
            "  *Game Plural Noun*  its plural, e.g. rats\n" +
            "  *a Game Noun*       the noun with 'a' or 'an' in front (a rat, an owl)\n" +
            "  Complexity 2 and up:\n" +
            "  *Game Location*     where it happens, as the player typed it: hell, a haunted mall, Ohio. Reads right after 'in'\n" +
            "  *the Game Location* the same, with 'a' / 'an' swapped for 'the': the haunted mall\n" +
            "  *Game Character*    who you play as, as typed: a store clerk, John Something\n" +
            "  *the Game Character* the same, with 'a' / 'an' swapped for 'the': the store clerk. Names stay as they are\n" +
            "  The character also sets *they* / *them* / *their* to its pronoun.\n" +
            "  Complexity 3:\n" +
            "  *Game Style*        the core style, an adjective: gorey. *a Game Style* gives 'a gorey' / 'an eerie'\n" +
            "  *Game Goal*         the main goal, a verb and noun: kill god. Reads right after 'to'\n" +
            "  Reviews in a complexity's lists can use that complexity's tokens and any lower ones. When a game's own list is " +
            "empty, a lower complexity's list is used instead.\n\n" +
            "RANDOM WORDS (any bank name below)\n" +
            "  *Person*      a random entry from the Person bank\n" +
            "  *a Person*    the same, with 'a' or 'an' in front (a chef, an uncle)\n" +
            "  *Person 2*    a different person. The same token twice gives the same word both times, " +
            "so 'my *Person* ... my *Person*' is one person, and *Person 2* is someone else\n\n" +
            "PRONOUNS\n" +
            "  *they*  *them*  *their*  *theirs*  *themself*\n" +
            "  These match the last word picked that has a pronoun, so 'my *Person* ... *they* cried' becomes " +
            "'my mom ... she cried'. Bank entries get a pronoun by ending in (he), (she), (they) or (it). " +
            "With no such word before them they stay 'they'. Write past tense after a pronoun ('*they* started', not " +
            "'*they* starts') so it reads right for he, she and they.\n\n" +
            "GAME TITLES\n" +
            "  Written just like reviews, with the same bank tokens, e.g. 'Attack of the *Adjective* *Animals*'. They can't use " +
            "*Game ...* tokens because the game doesn't exist yet. Every word is capitalized for you, apart from small words " +
            "like 'of' and 'the'. The Random button never gives a title that has been used before.\n\n" +
            "RANDOM MECHANICS AND SUBJECTS\n" +
            "  One per line, both forms with a slash between: 'fight / fighting', 'rat / rats'. The Random button never picks one " +
            "the player has already made.\n" +
            "  Random Locations, Styles and Goals are one per line. Random Characters end in their pronoun, like a bank entry: " +
            "'a store clerk (she)', 'John Something (he)'.\n\n" +
            "BANKS\n" +
            "  One entry per line. Write entries in lowercase unless they are names (Ohio, Gary). " +
            "Keep singular and plural in separate banks (Thing / Things). Add a new bank to make a new token.\n" +
            "  A bank's Includes box lists other banks, one name per line, whose words also count as its own. A Noun bank " +
            "including Thing, Person, Food and Place picks from all of them plus its own Words, without copying anything. " +
            "Every word has the same chance, so a big included bank comes up more often than a small one.\n\n" +
            "PLAYER WORDS\n" +
            "  Every idea the player locks in, every game title, and every word written on an inspiration letter is kept and " +
            "added to a bank (Player Word Banks below says which). Banks then mix the player's words in with their own: " +
            "each word has the same chance, but the player's words together are never picked more than Player Word Cap of " +
            "the time. Includes work for them too.\n\n" +
            "INSPIRATION LETTERS\n" +
            "  One letter a day asks the player for a word. Write it like a review. Mark the word the player fills in with a ? " +
            "inside the stars: 'something you can *?Verb* in my game'. Any other tokens are filled in at random as usual. " +
            "Without a ?, the first bank token is the one the player fills in.\n\n" +
            "OTHER\n" +
            "  ** writes a real star.\n" +
            "  Press Check below to find typos in tokens, badly written pairs, and reviews that leave out one of the game's " +
            "ideas (every review should use each idea its complexity has: title, mechanic and subject, then location and " +
            "character, then style and goal).";

        /// <summary>The tokens that are filled with the player's game. Keys are lowercase.</summary>
        public static readonly string[] GameTokens =
        {
            "game title", "game verb", "game gerund", "game noun", "game plural noun",
            "game location", "the game location", "game character", "the game character",
            "game style", "game goal",
        };

        /// <summary>The lowest complexity of game that has this token's word.</summary>
        public static int TokenComplexity(string key)
        {
            switch (key)
            {
                case "game location": case "the game location": case "game character": case "the game character": return 2;
                case "game style": case "game goal": return 3;
                default: return 1;
            }
        }

        private static readonly string[] PronounTokens = { "they", "them", "their", "theirs", "themself" };

        [Header("Complexity 1 Reviews")]
        [Tooltip("Shown when a complexity 1 game scores well")]
        [ReviewPreview(1)] public List<string> GoodReviews = new List<string>();
        [Tooltip("Shown when a complexity 1 game scores in the middle")]
        [ReviewPreview(1)] public List<string> AverageReviews = new List<string>();
        [Tooltip("Shown when a complexity 1 game scores badly")]
        [ReviewPreview(1)] public List<string> BadReviews = new List<string>();

        [Header("Complexity 2 Reviews (can also use *Game Location* and *Game Character*)")]
        [Tooltip("Shown when a complexity 2 game scores well. If empty, the complexity 1 list is used")]
        [ReviewPreview(2)] public List<string> GoodReviews2 = new List<string>();
        [ReviewPreview(2)] public List<string> AverageReviews2 = new List<string>();
        [ReviewPreview(2)] public List<string> BadReviews2 = new List<string>();

        [Header("Complexity 3 Reviews (can also use *Game Style* and *Game Goal*)")]
        [Tooltip("Shown when a complexity 3 game scores well. If empty, the complexity 2 list is used, then complexity 1")]
        [ReviewPreview(3)] public List<string> GoodReviews3 = new List<string>();
        [ReviewPreview(3)] public List<string> AverageReviews3 = new List<string>();
        [ReviewPreview(3)] public List<string> BadReviews3 = new List<string>();

        /// <summary>The review list for this complexity (1 to 3) and rating ("Good", "Average" or "Bad").</summary>
        public List<string> ReviewList(int complexity, string rating)
        {
            switch (Mathf.Clamp(complexity, 1, 3))
            {
                case 3: return rating == "Good" ? GoodReviews3 : rating == "Bad" ? BadReviews3 : AverageReviews3;
                case 2: return rating == "Good" ? GoodReviews2 : rating == "Bad" ? BadReviews2 : AverageReviews2;
                default: return rating == "Good" ? GoodReviews : rating == "Bad" ? BadReviews : AverageReviews;
            }
        }

        /// <summary>The list a game of this complexity picks its review from: its own, or the next lower one that isn't empty.</summary>
        public List<string> ReviewPool(int complexity, string rating)
        {
            for (int level = Mathf.Clamp(complexity, 1, 3); level >= 1; level--)
            {
                List<string> list = ReviewList(level, rating);
                if (list != null && list.Count > 0) return list;
            }

            return null;
        }

        [Header("Random Game Ideas (the Random buttons while making a game)")]
        [Tooltip("Written just like reviews, using the word banks and *Game ...* tokens. A title is only offered if the player's game has every *Game ...* word it asks for, and ones using more of them come up more. Each word is capitalized for you")]
        [ReviewPreview(ReviewPreviewKind.Title, 1, 3)] public List<string> GameTitles = new List<string>();
        [Tooltip("One core mechanic per line, written 'verb / gerund', like 'fight / fighting'")]
        [TextArea(4, 20)] public string RandomMechanics = "";
        [Tooltip("One core subject per line, written 'noun / plural', like 'rat / rats'")]
        [TextArea(4, 20)] public string RandomSubjects = "";
        [Tooltip("Complexity 2. One location per line, as it reads after 'in': hell, a haunted mall, Ohio")]
        [TextArea(4, 20)] public string RandomLocations = "hell\na haunted mall\nthe sewers\nOhio\nspace\na retirement home\nthe ocean\na cursed IKEA";
        [Tooltip("Complexity 2. One main character per line, ending in their pronoun: 'a store clerk (she)', 'John Something (he)'")]
        [TextArea(4, 20)] public string RandomCharacters = "a store clerk (she)\nJohn Something (he)\na sentient toaster (it)\na retired wizard (he)\na nervous intern (they)\nGrandma Pearl (she)";
        [Tooltip("Complexity 3. One core style per line, an adjective: gorey, cozy")]
        [TextArea(4, 20)] public string RandomStyles = "gorey\ncozy\nretro\nhorrifying\nwholesome\nedgy\nunhinged\neerie";
        [Tooltip("Complexity 3. One main goal per line, a verb and noun as it reads after 'to': kill god, win the lottery")]
        [TextArea(4, 20)] public string RandomGoals = "kill god\nwin the lottery\nescape the island\nsave the princess\npay rent\nbecome mayor\nfind the remote";

        /// <summary>
        /// The Random button's options for a part, each as {first box, second box}. Core mechanics and subjects are pairs,
        /// characters are {name, pronoun}, and the rest have an empty second box.
        /// </summary>
        public List<string[]> RandomOptions(WordKind kind)
        {
            switch (kind)
            {
                case WordKind.CoreMechanic: return ParsePairs(RandomMechanics);
                case WordKind.CoreSubject: return ParsePairs(RandomSubjects);
                case WordKind.MainCharacter:
                    List<string[]> characters = new List<string[]>();
                    foreach (string line in ParseLines(RandomCharacters))
                    {
                        string name = SplitPronoun(line, out string pronoun);
                        characters.Add(new[] { name, pronoun ?? "they" });
                    }
                    return characters;
                default:
                    List<string[]> singles = new List<string[]>();
                    string text = kind == WordKind.Location ? RandomLocations : kind == WordKind.CoreStyle ? RandomStyles : RandomGoals;
                    foreach (string line in ParseLines(text)) singles.Add(new[] { line, "" });
                    return singles;
            }
        }

        /// <summary>The non-empty lines of a box, trimmed.</summary>
        public static List<string> ParseLines(string text)
        {
            List<string> lines = new List<string>();
            foreach (string line in (text ?? "").Split('\n'))
            {
                string trimmed = line.Trim();
                if (trimmed.Length > 0) lines.Add(trimmed);
            }
            return lines;
        }

        [Header("Word Banks")]
        [Tooltip("Random words reviews and titles can use. The bank's name between stars picks one of its entries")]
        public List<WordBank> Banks = new List<WordBank>();

        [Header("Player Words")]
        [Tooltip("The most often the player's own words are picked from a bank, 0 to 1. Each word has the same chance, so a few " +
                 "player words in a big bank come up rarely, but however many the player adds, together they never come up more often than this")]
        [Range(0.0f, 1.0f)] public float PlayerWordCap = 0.25f;
        [Tooltip("Which bank each kind of word the player comes up with is kept in. A blank bank keeps nothing for that kind")]
        public List<PlayerWordBank> PlayerWordBanks = new List<PlayerWordBank>
        {
            new PlayerWordBank(PlayerWordSource.GameTitle, "Media"),
            new PlayerWordBank(PlayerWordSource.MechanicVerb, "Verb"),
            new PlayerWordBank(PlayerWordSource.MechanicGerund, "Gerund"),
            new PlayerWordBank(PlayerWordSource.Subject, "Thing"),
            new PlayerWordBank(PlayerWordSource.SubjectPlural, "Things"),
            new PlayerWordBank(PlayerWordSource.Location, "Place"),
            new PlayerWordBank(PlayerWordSource.Character, "Person"),
            new PlayerWordBank(PlayerWordSource.Style, "Adjective"),
            new PlayerWordBank(PlayerWordSource.Goal, "Goal"),
        };

        [Header("Inspiration Letters")]
        [Tooltip("The daily letter asking the player for a word. Mark the blank with a ? in its stars: 'something you can *?Verb* in my game'")]
        [ReviewPreview(ReviewPreviewKind.Letter, 2, 6)] public List<string> InspirationLetters = new List<string>
        {
            "I've been trying hard to think of something you can *?Verb* in my game. Can anyone help?",
        };

        /// <summary>The bank a kind of the player's words is kept in, or null to not keep it.</summary>
        public string BankFor(PlayerWordSource source)
        {
            foreach (PlayerWordBank entry in PlayerWordBanks)
            {
                if (entry != null && entry.Source == source) return string.IsNullOrWhiteSpace(entry.Bank) ? null : entry.Bank.Trim();
            }
            return null;
        }

        /// <summary>Files a word the player came up with under the bank set for its kind. Does nothing if that kind isn't kept.</summary>
        public void KeepPlayerWord(PlayerWordSource source, string word)
        {
            KeepWord(BankFor(source), word);
        }

        /// <summary>
        /// Files a word the player came up with under a bank, unless the bank already has it (its own words or an included
        /// bank's, ignoring capitals and a pronoun tag like (she)) or the player gave it before. Returns true if it was kept.
        /// </summary>
        public bool KeepWord(string bank, string word)
        {
            if (string.IsNullOrWhiteSpace(bank) || IsBuiltInWord(bank, word)) return false;
            return PlayerWords.Add(bank, word);
        }

        /// <summary>Whether a bank already has this word among its own (or its included banks') words.</summary>
        public bool IsBuiltInWord(string bankName, string word)
        {
            WordBank bank = FindBank(bankName);
            if (bank == null) return false;

            foreach (string entry in EntriesOf(bank))
            {
                if (PlayerWords.SameWord(entry, word)) return true;
            }
            return false;
        }

        /// <summary>Takes the player's words that their bank already has out of the player's words file. Returns how many.</summary>
        public int RemoveBuiltInPlayerWords() => PlayerWords.RemoveWhere(IsBuiltInWord);

        /// <summary>The player's words a bank can give: its own, and those of the banks it includes. Ones already in the bank are left out.</summary>
        public List<string> PlayerEntriesOf(WordBank bank, List<string> builtIn = null)
        {
            List<string> entries = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (builtIn != null) foreach (string word in builtIn) seen.Add(word);
            AddPlayerEntries(bank, entries, seen, new HashSet<WordBank>());
            return entries;
        }

        private void AddPlayerEntries(WordBank bank, List<string> entries, HashSet<string> seen, HashSet<WordBank> visited)
        {
            if (bank == null || !visited.Add(bank)) return;

            foreach (string word in PlayerWords.WordsIn(bank.Name))
            {
                if (seen.Add(word)) entries.Add(word);
            }

            foreach (string name in bank.IncludedNames) AddPlayerEntries(FindBank(name), entries, seen, visited);
        }

        // a bank's own words or the player's: each word has the same chance, but the player's together never more than the cap
        private string PickWord(List<string> builtIn, List<string> player, Dictionary<string, string> chosen)
        {
            if (player.Count == 0) return PickUnused(builtIn, chosen);
            if (builtIn.Count == 0) return PickUnused(player, chosen);

            float share = (float)player.Count / (player.Count + builtIn.Count);
            return UnityEngine.Random.value < Mathf.Min(share, PlayerWordCap) ? PickUnused(player, chosen) : PickUnused(builtIn, chosen);
        }

        /// <summary>
        /// Splits an inspiration letter into the part the player fills in and the rest. The blank is the token marked with a ?,
        /// or the first bank token if none is. Returns false if the letter has no bank token to fill in.
        /// before / after are the letter's text either side of the blank (tokens still in them), bank is the blank's bank,
        /// and article is true when the blank wants 'a' or 'an' in front of the player's word.
        /// </summary>
        public bool SplitLetter(string letter, out string before, out string after, out string bank, out bool article)
        {
            before = after = bank = null;
            article = false;
            string text = letter ?? "";
            int firstOpen = -1, firstClose = -1;
            string firstKey = null;
            int i = 0;

            while (i < text.Length)
            {
                int open = text.IndexOf('*', i);
                if (open < 0) break;
                int close = text.IndexOf('*', open + 1);
                if (close < 0) break;
                i = close + 1;

                string token = text.Substring(open + 1, close - open - 1).Trim();
                if (token.Length == 0) continue;

                bool marked = token.StartsWith("?");
                string key = Normalize(marked ? token.Substring(1) : token);
                bool hasArticle = false;
                if (key.StartsWith("a ")) { hasArticle = true; key = key.Substring(2); }
                else if (key.StartsWith("an ")) { hasArticle = true; key = key.Substring(3); }

                // only banks can be blanks, not pronouns or the player's game
                if (FindBank(key) == null) continue;

                if (marked)
                {
                    before = text.Substring(0, open); after = text.Substring(close + 1);
                    bank = FindBank(key).Name; article = hasArticle;
                    return true;
                }

                if (firstKey == null) { firstKey = key; firstOpen = open; firstClose = close; article = hasArticle; }
            }

            if (firstKey == null) return false;
            before = text.Substring(0, firstOpen); after = text.Substring(firstClose + 1);
            bank = FindBank(firstKey).Name;
            return true;
        }

        /// <summary>Problems with the inspiration letters and the player word banks.</summary>
        public List<string> CheckPlayerWords()
        {
            List<string> problems = new List<string>();

            for (int i = 0; i < InspirationLetters.Count; i++)
            {
                string letter = InspirationLetters[i];
                if (string.IsNullOrWhiteSpace(letter)) continue;

                if (!SplitLetter(letter, out string before, out string after, out _, out _))
                {
                    problems.Add("inspiration letter " + (i + 1) + " has no bank token for the player to fill in");
                    continue;
                }

                foreach (string problem in Check(before + after)) problems.Add("inspiration letter " + (i + 1) + ": " + problem);
                if (letter.Contains("*?") && letter.IndexOf("*?") != letter.LastIndexOf("*?"))
                    problems.Add("inspiration letter " + (i + 1) + " marks more than one blank with ?. Only the first is used");
            }

            foreach (PlayerWordBank entry in PlayerWordBanks)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.Bank)) continue;
                if (FindBank(entry.Bank) == null) problems.Add("player " + entry.Source + " words go into '" + entry.Bank + "', which isn't a bank");
            }

            return problems;
        }

        // which of the game's words a bank's placeholder can turn into in a random title
        private static string GameTokenFor(string bank)
        {
            switch (bank)
            {
                case "noun": case "thing": return "game noun";
                case "plural noun": case "things": return "game plural noun";
                case "verb": case "positive verb": case "negative verb": return "game verb";
                case "gerund": case "activity": return "game gerund";
                case "place": case "proper place": return "game location";
                case "person": case "name": case "living thing": return "game character";
                case "adjective": case "positive adjective": case "negative adjective": return "game style";
                case "goal": return "game goal";
                default: return null;
            }
        }

        /// <summary>
        /// A random title from Game Titles, built from the player's game. Titles asking for a word the game doesn't have
        /// are passed over, as are titles with none of its words, and the more of its words one uses the likelier it is.
        /// Placeholders like *Noun* or *Adjective* also have this chance of being swapped for the game's word. gameWord is
        /// given a game token's key (like "game noun") and returns the word, or nothing if there's none. Empty if there
        /// are no titles.
        /// </summary>
        public string WriteTitle(Func<string, string> gameWord, float chance, List<string> picks = null)
        {
            List<string> templates = new List<string>();
            List<int> weights = new List<int>();
            List<string> wordless = new List<string>();
            int total = 0;

            foreach (string title in GameTitles)
            {
                if (string.IsNullOrWhiteSpace(title)) continue;

                string template = UseGameWords(title, gameWord, chance);
                int words = CountGameWords(template, gameWord);
                if (words == 0) wordless.Add(template);
                if (words <= 0) continue;

                templates.Add(template);
                weights.Add(words);
                total += words;
            }

            string picked = null;
            int roll = total > 0 ? UnityEngine.Random.Range(0, total) : 0;
            for (int i = 0; i < templates.Count && picked == null; i++)
            {
                roll -= weights[i];
                if (roll < 0) picked = templates[i];
            }

            if (picked == null) picked = PickFrom(wordless);
            return picked == null ? "" : TitleCase(Write(picked, (key, capital) => gameWord(key), picks));
        }

        // how many of the game's words a title uses. -1 if it asks for one the game doesn't have
        private static int CountGameWords(string template, Func<string, string> gameWord)
        {
            int count = 0;
            string[] pieces = template.Split('*');

            // every other piece is between a pair of stars
            for (int i = 1; i < pieces.Length; i += 2)
            {
                string key = Normalize(pieces[i]);
                if (key.StartsWith("a ")) key = key.Substring(2);
                else if (key.StartsWith("an ")) key = key.Substring(3);

                if (Array.IndexOf(GameTokens, key) < 0) continue;
                if (string.IsNullOrEmpty(gameWord(key))) return -1;
                count++;
            }

            return count;
        }

        private static string UseGameWords(string template, Func<string, string> gameWord, float chance)
        {
            if (gameWord == null) return template;

            StringBuilder output = new StringBuilder();
            int i = 0;

            while (i < template.Length)
            {
                int open = template.IndexOf('*', i);
                if (open < 0) { output.Append(template, i, template.Length - i); break; }

                output.Append(template, i, open - i);

                int close = template.IndexOf('*', open + 1);
                if (close < 0) { output.Append(template, open, template.Length - open); break; }

                i = close + 1;
                string token = template.Substring(open + 1, close - open - 1);
                string key = Normalize(token);

                string article = "";
                if (key.StartsWith("a ")) { article = "a "; key = key.Substring(2); }
                else if (key.StartsWith("an ")) { article = "a "; key = key.Substring(3); }

                string replacement = token.Length == 0 ? null : GameTokenFor(key);
                if (replacement != null && UnityEngine.Random.value < chance && !string.IsNullOrEmpty(gameWord(replacement)))
                    output.Append('*').Append(article).Append(replacement).Append('*');
                else
                    output.Append(template, open, close - open + 1);
            }

            return output.ToString();
        }

        /// <summary>Each line of a Random Mechanics or Random Subjects box as {base form, other form}. Bad lines are skipped.</summary>
        public static List<string[]> ParsePairs(string text)
        {
            List<string[]> pairs = new List<string[]>();

            foreach (string line in (text ?? "").Split('\n'))
            {
                string[] parts = line.Split('/');
                if (parts.Length != 2) continue;

                string first = parts[0].Trim(), second = parts[1].Trim();
                if (first.Length > 0 && second.Length > 0) pairs.Add(new[] { first, second });
            }

            return pairs;
        }

        private static readonly string[] SmallTitleWords = { "a", "an", "the", "of", "at", "in", "on", "to", "and", "or", "for", "from", "vs.", "vs", "with" };

        /// <summary>"attack of the soggy geese" -> "Attack of the Soggy Geese". Words already in capitals are left alone.</summary>
        public static string TitleCase(string text)
        {
            string[] words = (text ?? "").Split(' ');

            for (int i = 0; i < words.Length; i++)
            {
                string word = words[i];
                if (word.Length == 0) continue;
                if (i > 0 && Array.IndexOf(SmallTitleWords, word.ToLowerInvariant()) >= 0) continue;

                // kick-flipping -> Kick-Flipping
                char[] chars = word.ToCharArray();
                for (int c = 0; c < chars.Length; c++)
                {
                    if (c == 0 || chars[c - 1] == '-') chars[c] = char.ToUpperInvariant(chars[c]);
                }
                words[i] = new string(chars);
            }

            return string.Join(" ", words);
        }

        /// <summary>Problems with a game title: the same checks as a review.</summary>
        public List<string> CheckTitle(string template) => Check(template);

        /// <summary>Problems with the Random Mechanics or Random Subjects box.</summary>
        public static List<string> CheckPairs(string text, bool mechanics)
        {
            List<string> problems = new List<string>();

            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;

                List<string[]> parsed = ParsePairs(line);
                if (parsed.Count == 0)
                {
                    problems.Add("'" + line + "' should be written '" + (mechanics ? "verb / gerund" : "noun / plural") + "'");
                }
                else if (mechanics && !GameDevApp.IsGerundOf(parsed[0][0], parsed[0][1]))
                {
                    problems.Add("'" + parsed[0][1] + "' isn't the -ing form of '" + parsed[0][0] + "', so the game would refuse it");
                }
            }

            return problems;
        }

        /// <summary>A random review from the list, or null if it's empty.</summary>
        public static string PickFrom(List<string> reviews)
        {
            if (reviews == null || reviews.Count == 0) return null;
            return reviews[UnityEngine.Random.Range(0, reviews.Count)];
        }

        public WordBank FindBank(string name)
        {
            string key = Normalize(name);

            for (int i = 0; i < Banks.Count; i++)
            {
                if (Banks[i] != null && Normalize(Banks[i].Name) == key) return Banks[i];
            }

            return null;
        }

        /// <summary>
        /// Every word a bank can give: its own Words plus everything in the banks it includes, and the banks they include.
        /// A word that turns up through two banks is only counted once.
        /// </summary>
        public List<string> EntriesOf(WordBank bank)
        {
            List<string> entries = new List<string>();
            HashSet<string> seen = new HashSet<string>();
            AddEntries(bank, entries, seen, new HashSet<WordBank>());
            return entries;
        }

        private void AddEntries(WordBank bank, List<string> entries, HashSet<string> seen, HashSet<WordBank> visited)
        {
            if (bank == null || !visited.Add(bank)) return;   // already added, or banks including each other

            foreach (string entry in bank.Entries)
            {
                if (seen.Add(entry)) entries.Add(entry);
            }

            foreach (string name in bank.IncludedNames)
            {
                AddEntries(FindBank(name), entries, seen, visited);
            }
        }

        /// <summary>Problems with banks' Includes boxes: names that aren't banks, and banks that include themselves.</summary>
        public List<string> CheckBanks()
        {
            List<string> problems = new List<string>();

            foreach (WordBank bank in Banks)
            {
                if (bank == null) continue;

                foreach (string name in bank.IncludedNames)
                {
                    WordBank included = FindBank(name);
                    if (included == null) problems.Add("the " + bank.Name + " bank includes '" + name + "', which isn't a bank");
                    else if (included == bank || Includes(included, bank, new HashSet<WordBank>()))
                        problems.Add("the " + bank.Name + " bank includes " + included.Name + ", which leads back round to " + bank.Name + ". It still works, but it's probably a mistake");
                }

                if (EntriesOf(bank).Count == 0) problems.Add("the " + bank.Name + " bank has no words, its own or included");
            }

            return problems;
        }

        // true if from includes target, directly or through other banks
        private bool Includes(WordBank from, WordBank target, HashSet<WordBank> visited)
        {
            if (from == null || !visited.Add(from)) return false;

            foreach (string name in from.IncludedNames)
            {
                WordBank next = FindBank(name);
                if (next == target || Includes(next, target, visited)) return true;
            }

            return false;
        }

        /// <summary>
        /// Fills in every token in template. gameWord is given a game token's key (like "game noun") and whether it starts a
        /// sentence, and returns the finished text for it. picks, if given, gets a line for each random word chosen.
        /// characterPronoun (he, she, they or it) is what *they* / *them* turn into after *Game Character*.
        /// </summary>
        public string Write(string template, Func<string, bool, string> gameWord, List<string> picks = null, string characterPronoun = null)
        {
            StringBuilder output = new StringBuilder();
            Dictionary<string, string> chosen = new Dictionary<string, string>();   // token (without 'a') -> entry
            string pronoun = "they";
            string text = template ?? "";
            int i = 0;

            while (i < text.Length)
            {
                int open = text.IndexOf('*', i);
                if (open < 0) { output.Append(text, i, text.Length - i); break; }

                output.Append(text, i, open - i);

                int close = text.IndexOf('*', open + 1);
                if (close < 0) { output.Append(text, open, text.Length - open); break; }

                i = close + 1;
                string token = text.Substring(open + 1, close - open - 1);

                if (token.Length == 0) { output.Append('*'); continue; }  // ** is a real star

                bool capital = StartsSentence(output);
                string key = Normalize(token);

                // they / them / their, matching the last word with a pronoun
                int pronounIndex = Array.IndexOf(PronounTokens, key);
                if (pronounIndex >= 0)
                {
                    output.Append(Capitalize(PronounForm(pronoun, pronounIndex), capital));
                    continue;
                }

                // a / an in front
                bool article = false;
                if (key.StartsWith("a ")) { article = true; key = key.Substring(2); }
                else if (key.StartsWith("an ")) { article = true; key = key.Substring(3); }

                // the player's game
                if (Array.IndexOf(GameTokens, key) >= 0)
                {
                    string filled = gameWord != null ? gameWord(key, capital && !article) : key;
                    if (article) output.Append(Capitalize(StartsWithVowel(StripTags(filled)) ? "an " : "a ", capital));
                    output.Append(filled);

                    // the main character is a 'he', 'she' and so on, like a bank entry with a pronoun
                    if (key == "game character" || key == "the game character") pronoun = string.IsNullOrEmpty(characterPronoun) ? "they" : characterPronoun;
                    continue;
                }

                // Person 2 is a second pick from the Person bank
                string bankName = key;
                int space = key.LastIndexOf(' ');
                if (space > 0 && int.TryParse(key.Substring(space + 1), out _)) bankName = key.Substring(0, space);

                WordBank bank = FindBank(bankName);
                List<string> bankEntries = EntriesOf(bank);
                List<string> playerEntries = bank != null ? PlayerEntriesOf(bank, bankEntries) : new List<string>();
                if (bank == null || bankEntries.Count + playerEntries.Count == 0)
                {
                    output.Append("[" + token + "?]");
                    if (picks != null) picks.Add("*" + token + "* - no bank called '" + bankName + "'" + (bank != null ? " has any entries" : ""));
                    continue;
                }

                if (!chosen.TryGetValue(key, out string entry))
                {
                    entry = PickWord(bankEntries, playerEntries, chosen);
                    chosen[key] = entry;
                    if (picks != null) picks.Add("*" + token + "* -> " + entry);
                }

                string word = SplitPronoun(entry, out string entryPronoun);
                if (entryPronoun != null) pronoun = entryPronoun;

                if (article) word = (StartsWithVowel(word) ? "an " : "a ") + word;
                output.Append(Capitalize(word, capital));
            }

            return output.ToString();
        }

        /// <summary>
        /// Problems with one review: unknown tokens, a missing closing star and so on. Empty if it's fine. complexity is the
        /// list the review is in, so a complexity 1 review using *Game Location* is caught.
        /// </summary>
        public List<string> Check(string template, int complexity = 3)
        {
            List<string> problems = new List<string>();
            string text = template ?? "";
            bool seenPronounWord = false;
            int i = 0;

            while (i < text.Length)
            {
                int open = text.IndexOf('*', i);
                if (open < 0) break;

                int close = text.IndexOf('*', open + 1);
                if (close < 0) { problems.Add("a * with no closing * after it"); break; }

                i = close + 1;
                string token = text.Substring(open + 1, close - open - 1);
                if (token.Length == 0) continue;

                // a literal "a" or "an" before a token can't know what word is coming. *a Token* does it for you
                string before = text.Substring(0, open).TrimEnd(' ');
                if (!token.StartsWith("?") && (before.Equals("a", StringComparison.OrdinalIgnoreCase) || before.Equals("an", StringComparison.OrdinalIgnoreCase)
                    || before.EndsWith(" a", StringComparison.OrdinalIgnoreCase) || before.EndsWith(" an", StringComparison.OrdinalIgnoreCase))
                    && text[open - 1] == ' ')
                    problems.Add("'" + before.Substring(before.LastIndexOf(' ') + 1) + "' is written right before *" + token + "*. Write *a " + token + "* so it picks a or an");

                string key = Normalize(token);

                if (Array.IndexOf(PronounTokens, key) >= 0)
                {
                    if (!seenPronounWord) problems.Add("*" + token + "* comes before any word with a pronoun, so it will always say 'they'");
                    continue;
                }

                if (key.StartsWith("a ")) key = key.Substring(2);
                else if (key.StartsWith("an ")) key = key.Substring(3);

                if (Array.IndexOf(GameTokens, key) >= 0)
                {
                    if (TokenComplexity(key) > complexity)
                        problems.Add("*" + token + "* is only in complexity " + TokenComplexity(key) + "+ games, but this is a complexity " + complexity + " review");
                    if (key == "game character" || key == "the game character") seenPronounWord = true;
                    continue;
                }

                int space = key.LastIndexOf(' ');
                if (space > 0 && int.TryParse(key.Substring(space + 1), out _)) key = key.Substring(0, space);

                WordBank bank = FindBank(key);
                if (bank == null)
                {
                    problems.Add("*" + token + "* isn't a game token or a bank name");
                }
                else if (EntriesOf(bank).Count == 0)
                {
                    problems.Add("the " + bank.Name + " bank used by *" + token + "* is empty");
                }
                else
                {
                    foreach (string entry in EntriesOf(bank))
                    {
                        SplitPronoun(entry, out string p);
                        if (p != null) { seenPronounWord = true; break; }
                    }
                }
            }

            return problems;
        }

        // each idea the player picks for a game, the complexity it starts at, and the tokens that count as using it
        private static readonly (string Idea, int Complexity, string[] Tokens)[] GameIdeas =
        {
            ("the title (*Game Title*)", 1, new[] { "game title" }),
            ("the mechanic (*Game Verb* or *Game Gerund*)", 1, new[] { "game verb", "game gerund" }),
            ("the subject (*Game Noun* or *Game Plural Noun*)", 1, new[] { "game noun", "game plural noun" }),
            ("the location (*Game Location*)", 2, new[] { "game location", "the game location" }),
            ("the character (*Game Character*)", 2, new[] { "game character", "the game character" }),
            ("the style (*Game Style*)", 3, new[] { "game style" }),
            ("the goal (*Game Goal*)", 3, new[] { "game goal" }),
        };

        /// <summary>
        /// The player's ideas a review of this complexity never mentions, e.g. a complexity 1 review with no *Game Title*.
        /// Every review should use each of its complexity's ideas at least once. Empty if it uses them all.
        /// </summary>
        public List<string> MissingIdeas(string template, int complexity)
        {
            HashSet<string> used = new HashSet<string>();
            string text = template ?? "";
            int i = 0;

            while (i < text.Length)
            {
                int open = text.IndexOf('*', i);
                if (open < 0) break;
                int close = text.IndexOf('*', open + 1);
                if (close < 0) break;
                i = close + 1;

                string key = Normalize(text.Substring(open + 1, close - open - 1));
                if (key.StartsWith("a ")) key = key.Substring(2);
                else if (key.StartsWith("an ")) key = key.Substring(3);
                used.Add(key);
            }

            List<string> missing = new List<string>();

            foreach (var idea in GameIdeas)
            {
                if (idea.Complexity > complexity) continue;

                bool found = false;
                foreach (string token in idea.Tokens)
                {
                    if (used.Contains(token)) { found = true; break; }
                }

                if (!found) missing.Add("doesn't use " + idea.Idea);
            }

            return missing;
        }

        // -------------------------------------
        // Helpers

        /// <summary>Lowercase with single spaces, so "Game  Plural noun" and "game plural noun" match.</summary>
        public static string Normalize(string token)
        {
            string[] words = (token ?? "").Trim().ToLowerInvariant().Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            return string.Join(" ", words);
        }

        private static string PickUnused(List<string> entries, Dictionary<string, string> chosen)
        {
            List<string> fresh = new List<string>();

            foreach (string entry in entries)
            {
                if (!chosen.ContainsValue(entry)) fresh.Add(entry);
            }

            List<string> pool = fresh.Count > 0 ? fresh : entries;
            return pool[UnityEngine.Random.Range(0, pool.Count)];
        }

        /// <summary>"mom (she)" -> "mom" with pronoun "she". Entries without one give a null pronoun.</summary>
        public static string SplitPronoun(string entry, out string pronoun)
        {
            pronoun = null;
            string text = (entry ?? "").Trim();

            if (text.EndsWith(")"))
            {
                int open = text.LastIndexOf('(');
                if (open >= 0)
                {
                    string tag = text.Substring(open + 1, text.Length - open - 2).Trim().ToLowerInvariant();
                    if (tag == "he" || tag == "she" || tag == "they" || tag == "it")
                    {
                        pronoun = tag;
                        return text.Substring(0, open).Trim();
                    }
                }
            }

            return text;
        }

        // form: 0 they, 1 them, 2 their, 3 theirs, 4 themself
        private static string PronounForm(string pronoun, int form)
        {
            switch (pronoun)
            {
                case "he": return new[] { "he", "him", "his", "his", "himself" }[form];
                case "she": return new[] { "she", "her", "her", "hers", "herself" }[form];
                case "it": return new[] { "it", "it", "its", "its", "itself" }[form];
                default: return PronounTokens[form];
            }
        }

        private static string StripTags(string text)
        {
            StringBuilder plain = new StringBuilder();
            bool inTag = false;

            foreach (char c in text ?? "")
            {
                if (c == '<') inTag = true;
                else if (c == '>') inTag = false;
                else if (!inTag) plain.Append(c);
            }

            return plain.ToString();
        }

        public static bool StartsWithVowel(string word)
        {
            if (word.Length == 0) return false;

            string lower = word.ToLowerInvariant();
            foreach (string start in AnExceptions) if (lower.StartsWith(start, StringComparison.Ordinal)) return true;
            foreach (string start in AExceptions) if (lower.StartsWith(start, StringComparison.Ordinal)) return false;

            return "aeiouAEIOU".IndexOf(word[0]) >= 0;
        }

        // sounds like a vowel though it doesn't start with one: an hour, an 80's
        private static readonly string[] AnExceptions = { "hour", "honest", "honor", "honour", "heir", "8" };
        // starts with a vowel but sounds like a consonant: a used car, a unicorn, a one-hit wonder
        private static readonly string[] AExceptions = { "uni", "use", "used", "user", "usual", "eu", "one", "once", "ukulele", "uk " };

        private static string Capitalize(string word, bool capital)
        {
            if (!capital || string.IsNullOrEmpty(word)) return word;
            return char.ToUpperInvariant(word[0]) + word.Substring(1);
        }

        /// <summary>True if the next word written would start a sentence: at the very start, or after . ! ? or a new line.</summary>
        public static bool StartsSentence(StringBuilder written)
        {
            for (int i = written.Length - 1; i >= 0; i--)
            {
                char c = written[i];

                // skip spaces, quotes and rich text tags like </b>
                if (c == ' ' || c == '"' || c == '\'' || c == '(') continue;
                if (c == '>')
                {
                    int tagStart = i;
                    while (tagStart >= 0 && written[tagStart] != '<') tagStart--;
                    if (tagStart >= 0) { i = tagStart; continue; }
                }

                return c == '.' || c == '!' || c == '?' || c == '\n';
            }

            return true;
        }
    }
}
