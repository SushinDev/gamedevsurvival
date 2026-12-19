using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>
    /// What a locked in word is for. Core Mechanic and Core Subject (complexity 1) are typed in two forms (fight / fighting,
    /// rat / rats). Location and Main Character come in at complexity 2, Core Style and Main Goal at complexity 3. The Main
    /// Character's second form is its pronoun (he, she, they or it). The others only have one form.
    /// New kinds go on the end, because save files store them as numbers.
    /// </summary>
    public enum WordKind { CoreMechanic, CoreSubject, Location, MainCharacter, CoreStyle, MainGoal }

    /// <summary>The screen for one part of the game: type it in, lock it in, then hold Develop.</summary>
    [Serializable]
    public class PartScreen
    {
        public GameObject Panel;
        [Tooltip("The box the part is typed into")]
        public ComputerTextField Field;
        [Tooltip("Main Character only: the box for its pronoun (he, she, they or it). Leave empty on one-box screens")]
        public ComputerTextField SecondField;
        public Button RandomButton;
        [Tooltip("Opens the list of this part's past ideas to pick one from")]
        public Button PastIdeasButton;
        public Button LockButton;
        public ComputerHoldButton DevelopButton;
        public TMP_Text DevelopLabel;
        public RectTransform BarBack;
        public RectTransform BarFill;
        [Tooltip("Optional. Next to the bar: the extra chance of success overworking this part is adding")]
        public TMP_Text BonusText;
        [Tooltip("Optional. The % chance that locking in a new idea right now makes a good one")]
        public TMP_Text ChanceText;
        public Button NextButton;
        [Tooltip("Optional. Sums up the game so far, updating as the player types")]
        public TMP_Text PitchText;
        // old home of the pitch line, now edited in GameDevApp's Pitch section. Kept so older scenes can be moved over
        [HideInInspector] public string Pitch = "";
    }

    /// <summary>One quality level a word can roll. The list on GameDevApp goes from best to worst.</summary>
    [Serializable]
    public class QualityTier
    {
        public string Name = "Average";
        public Color Color = Color.green;
        [Tooltip("Chance of this quality at 0 Inspiration. The chances don't have to add up to 100, they are shared out by size")]
        [Min(0.0f)] public float ChanceAtNoInspiration = 20.0f;
        [Tooltip("Chance of this quality at 100 Inspiration")]
        [Min(0.0f)] public float ChanceAtFullInspiration = 50.0f;
        [Tooltip("How good this quality is, from 0 (worst) to 1 (best). The game's overall score is the average of its words' scores")]
        [Range(0.0f, 1.0f)] public float Score = 0.5f;

        public QualityTier() { }

        public QualityTier(string name, Color color, float none, float full, float score)
        {
            Name = name; Color = color; ChanceAtNoInspiration = none; ChanceAtFullInspiration = full; Score = score;
        }
    }

    /// <summary>A word the player has locked in before, with its other form. Its quality is rolled once and kept.</summary>
    [Serializable]
    public class CreatedWord
    {
        [Tooltip("The base form: the verb, or the singular noun. Reuse is matched on this")]
        public string Word;
        [Tooltip("The other form: the gerund, or the plural noun")]
        public string AltForm;
        public WordKind Kind;
        [Tooltip("Index into Quality Tiers. 0 is the best")]
        public int QualityIndex;
        [Tooltip("How many games have used it. Each use after the first makes it worse")]
        public int TimesUsed;

        [Tooltip("Debug: Inspiration (0-100) when its quality was rolled")]
        public float InspirationAtRoll;
        [Tooltip("Debug: the % chance of each quality tier (best first) when it was rolled")]
        public float[] ChancePercents;

        [Tooltip("True once a game using it has shipped, so its quality has been seen in a review. Until then the Ideas list shows ???")]
        public bool Revealed;
    }

    /// <summary>A game the player shipped, kept for the Reviews library.</summary>
    [Serializable]
    public class FinishedGame
    {
        public string Title;
        [Tooltip("1, 2 or 3. Games from before complexity existed load as 1")]
        public int Complexity = 1;
        public PickedWord Mechanic;
        public PickedWord Subject;
        [Tooltip("Complexity 2 and up")]
        public PickedWord Location = new PickedWord();
        [Tooltip("Complexity 2 and up. Its other form is its pronoun")]
        public PickedWord Character = new PickedWord();
        [Tooltip("Complexity 3")]
        public PickedWord Style = new PickedWord();
        [Tooltip("Complexity 3")]
        public PickedWord Goal = new PickedWord();
        [Tooltip("Overall score from 0 to 1")]
        public float Score;
        public float Pay;
        [Tooltip("Good, Average or Bad")]
        public string Rating;
        [Tooltip("The review sentence exactly as it was written, random words and all")]
        [TextArea(2, 6)] public string Review;
    }

    /// <summary>Everything written to the save file.</summary>
    [Serializable]
    public class GameDevSaveData
    {
        public List<string> UsedTitles = new List<string>();
        public List<CreatedWord> CreatedWords = new List<CreatedWord>();
        public List<FinishedGame> Games = new List<FinishedGame>();
        public List<string> SeenReviews = new List<string>();
        [Tooltip("Ids of every upgrade bought with Game Dev EXP")]
        public List<string> Upgrades = new List<string>();

        // the game being made, if any
        public string CurrentTitle = "";
        [Tooltip("True once a complexity has been picked. The title comes last now, so a game can be under way without one")]
        public bool GameStarted;
        public int Complexity = 1;
        public PickedWord Mechanic = new PickedWord();
        public PickedWord Subject = new PickedWord();
        public PickedWord Location = new PickedWord();
        public PickedWord Character = new PickedWord();
        public PickedWord Style = new PickedWord();
        public PickedWord Goal = new PickedWord();
        public float MechanicDevelopTime;
        public float SubjectDevelopTime;
        public float LocationDevelopTime;
        public float CharacterDevelopTime;
        public float StyleDevelopTime;
        public float GoalDevelopTime;
        public float PolishTime;
        [Tooltip("Pay for a shipped game whose review hasn't been accepted yet")]
        public float PendingPay;
        [Tooltip("True once that pay has gone into the player's money (it's paid as the review opens). False in older saves, " +
                 "where it was paid on Accept")]
        public bool PendingPayPaid;
        public float SpentMotivation;
        public float SpentInspiration;

        public int GameDevExp;
        [Tooltip("EXP already given for each part of the game being made, in PartOrder, so developing it more only adds the difference")]
        public int[] DevelopExpGiven = new int[0];
    }

    /// <summary>A word in the game being made, both its forms, with the quality it has in this game.</summary>
    [Serializable]
    public class PickedWord
    {
        [Tooltip("The verb, or the singular noun")]
        public string Word = "";
        [Tooltip("The gerund, or the plural noun")]
        public string AltForm = "";
        public int QualityIndex;
        public bool Reused;

        [Tooltip("Debug: the quality it was first rolled at, before any reuse drop")]
        public int BaseQualityIndex;
        [Tooltip("Debug: how many games had used it before this one")]
        public int TimesUsedBefore;
        [Tooltip("Debug: Inspiration (0-100) when its quality was first rolled")]
        public float InspirationAtRoll;
        [Tooltip("Debug: the % chance of each quality tier (best first) when it was first rolled")]
        public float[] ChancePercents;

        public bool IsSet => !string.IsNullOrEmpty(Word);
    }

    /// <summary>What an upgrade does once bought.</summary>
    public enum UpgradeEffect
    {
        UnlockComplexity,   // Value is the complexity it unlocks
        DevelopSeconds,     // Value is how many seconds Develop takes to reach 100%
        InspirationCost,    // Value multiplies the Inspiration used locking ideas in and working, like 0.75 for 25% less
        MotivationCost,     // Value multiplies the Motivation used working, like 0.75 for 25% less
        PeeCapacity,        // Value multiplies how much pee can be held, like 2 for twice as much
        PoopCapacity,       // Value multiplies how much poop can be held
        EatSpeed,           // Value is how many times faster food is eaten
        DrinkSpeed,         // Value is how many times faster drinks and water are drunk
        RestCost,           // what Rest used up by developing and polishing is multiplied by
        Nourishment,        // Value is how many times more filling food is, like 1.5
    }

    /// <summary>Something the player can buy with Game Dev EXP on the Upgrades screen.</summary>
    [Serializable]
    public class GameDevUpgrade
    {
        [Tooltip("Kept in the save file to remember it was bought. Don't change it once players have bought it")]
        public string Id = "";
        public string Name = "";
        [TextArea(1, 3)] public string Description = "";
        [Tooltip("Game Dev EXP it costs")]
        [Min(0)] public int Cost = 10;
        [Tooltip("Id of the upgrade that has to be bought first. Blank for none")]
        public string Requires = "";
        [Tooltip("Id of a second upgrade that also has to be bought first. Blank for none")]
        public string AlsoRequires = "";
        public UpgradeEffect Effect;
        [Tooltip("Unlock Complexity: the complexity it unlocks. Develop Seconds: how many seconds Develop takes to reach 100%. " +
                 "Inspiration Cost / Motivation Cost: what that stat's cost is multiplied by, like 0.75 for 25% less. " +
                 "Pee / Poop Capacity and Eat / Drink Speed: how many times bigger or faster than normal, like 2. " +
                 "When several of the same kind are owned, the best one counts")]
        public float Value;

        public GameDevUpgrade() { }

        public GameDevUpgrade(string id, string name, string description, int cost, string requires, UpgradeEffect effect, float value,
                              string alsoRequires = "")
        {
            Id = id; Name = name; Description = description; Cost = cost; Requires = requires; Effect = effect; Value = value;
            AlsoRequires = alsoRequires;
        }
    }

    /// <summary>Stats used up per second while holding a work button.</summary>
    [Serializable]
    public class WorkDrain
    {
        public float Motivation = 2.0f;
        public float Rest = 0.5f;
        public float Hunger = 0.3f;
        public float Thirst = 0.3f;
        public float Inspiration = 0.0f;

        /// <summary>Uses up the stats for this many seconds of work. The scales come from cost upgrades, 1 being full cost.</summary>
        public void Apply(PlayerStats stats, float seconds, float motivationScale = 1.0f, float inspirationScale = 1.0f, float restScale = 1.0f)
        {
            stats.AddMotivation(-Motivation * motivationScale * seconds);
            stats.AddRest(-Rest * restScale * seconds);
            // working burns through food and drink, which turn into poop and pee need like any other
            stats.DigestHunger(Hunger * seconds);
            stats.DigestThirst(Thirst * seconds);
            stats.AddInspiration(-Inspiration * inspirationScale * seconds);
        }
    }

    /// <summary>
    /// The game making app on the computer. Home -> Complexity -> Title -> one screen per part of the game (type it,
    /// lock it in, hold Develop) -> Ship It (Polish, Ship It!) -> Review, where the player is paid and goes back Home.
    ///   Complexity 1: Core Mechanic (verb + gerund), Core Subject (noun + plural)
    ///   Complexity 2: adds Location and Main Character (name + pronoun)
    ///   Complexity 3: adds Core Style (adjective) and Main Goal (verb + noun, like 'kill god')
    /// Each part's quality is rolled when it is locked in, based on Inspiration, and kept hidden until the review.
    /// Typing something that was used before reuses it, at a lower quality each time.
    /// </summary>
    public class GameDevApp : MonoBehaviour, IControllerScreen
    {
        private enum Screen { Home, Complexity, Title, Part, ShipIt, Review, Ideas, Library, Upgrades }

        /// <summary>Every part in the order the screens come, each with the complexity it first appears at.</summary>
        public static readonly WordKind[] PartOrder =
        {
            WordKind.CoreMechanic, WordKind.CoreSubject, WordKind.Location, WordKind.MainCharacter, WordKind.CoreStyle, WordKind.MainGoal,
        };

        public static int ComplexityOf(WordKind kind) => kind <= WordKind.CoreSubject ? 1 : kind <= WordKind.MainCharacter ? 2 : 3;

        public const int MaxComplexity = 3;

        [Header("References")]
        public ComputerTerminal Terminal;
        [Tooltip("Every number that tunes how it plays: quality, rules, develop and polish times, overwork, pay, reviews, EXP and upgrades. " +
                 "Found on this object if left empty")]
        public GameDevBalance Balance;
        public GameObject HomePanel;
        public GameObject TitlePanel;
        public GameObject CoreMechanicPanel;
        [FormerlySerializedAs("MainSubjectPanel")] public GameObject CoreSubjectPanel;
        public GameObject ShipItPanel;
        public GameObject ReviewPanel;
        [Tooltip("Lists every core mechanic and core subject the player has made")]
        [FormerlySerializedAs("MechanicsPanel")] public GameObject IdeasPanel;
        [Tooltip("Lists every game the player has shipped. Click one to read its review")]
        public GameObject LibraryPanel;
        [Tooltip("Text at the top of the screen showing the title of the game being made, on every screen after the title is picked")]
        public TMP_Text GameTitleLabel;

        [Header("Home")]
        public Button MakeGameButton;
        public TMP_Text MakeGameLabel;
        [FormerlySerializedAs("GameMechanicsButton")] public Button IdeasButton;
        public Button ReviewsButton;
        public Button UpgradesButton;

        [Header("Title Screen")]
        public ComputerTextField TitleField;
        public Button TitleSubmitButton;
        public Button TitleRandomButton;

        [Header("Core Mechanic Screen")]
        public ComputerTextField VerbField;
        public ComputerTextField GerundField;
        public Button MechanicRandomButton;
        public Button MechanicLockButton;
        public ComputerHoldButton MechanicDevelopButton;
        public TMP_Text MechanicDevelopLabel;
        public RectTransform MechanicBarBack;
        public RectTransform MechanicBarFill;
        [Tooltip("Optional. Next to the bar: the extra chance of success overworking it is adding")]
        public TMP_Text MechanicBonusText;
        [Tooltip("Optional. The % chance that locking in a new mechanic right now makes a good one")]
        public TMP_Text MechanicChanceText;
        public Button MechanicNextButton;
        [Tooltip("Optional. Sums up the game so far, updating as the player types")]
        public TMP_Text MechanicPitchText;

        [Header("Core Subject Screen")]
        public ComputerTextField NounField;
        public ComputerTextField PluralNounField;
        public Button SubjectRandomButton;
        public Button SubjectLockButton;
        public ComputerHoldButton SubjectDevelopButton;
        public TMP_Text SubjectDevelopLabel;
        public RectTransform SubjectBarBack;
        public RectTransform SubjectBarFill;
        [Tooltip("Optional. Next to the bar: the extra chance of success overworking it is adding")]
        public TMP_Text SubjectBonusText;
        [Tooltip("Optional. The % chance that locking in a new subject right now makes a good one")]
        public TMP_Text SubjectChanceText;
        public Button SubjectNextButton;
        [Tooltip("Optional. Sums up the game so far, updating as the player types")]
        public TMP_Text SubjectPitchText;

        [Header("Complexity 2 Screens")]
        public PartScreen LocationScreen = new PartScreen
        {
            Pitch = "*a Game Gerund* game where you *Game Verb* *Game Plural Noun* in *Game Location*.",
        };
        public PartScreen CharacterScreen = new PartScreen
        {
            Pitch = "*a Game Gerund* game where you play as *Game Character* and *Game Verb* *Game Plural Noun* in *Game Location*.",
        };

        [Header("Complexity 3 Screens")]
        public PartScreen StyleScreen = new PartScreen
        {
            Pitch = "*a Game Style* *Game Gerund* game where you play as *Game Character* and *Game Verb* *Game Plural Noun* in *Game Location*.",
        };
        public PartScreen GoalScreen = new PartScreen
        {
            Pitch = "*a Game Style* *Game Gerund* game where you play as *Game Character*. The goal is to *Game Goal*.",
        };

        [Header("Screen Text")]
        [Tooltip("Title screen: the line explaining what to do")]
        [TextArea(1, 3)] public string TitleScreenHint = "Every game needs a new title.";
        [Tooltip("Title screen: the chance, for each word in a random title that matches one of the game's words (a noun, a place, a verb and so on), that it's swapped for the game's own word")]
        [Range(0.0f, 1.0f)] public float TitleGameWordChance = 1.0f;
        [Tooltip("Upgrades screen: how solid an upgrade that can't be bought right now looks. 1 is the same as one that can")]
        [Range(0.1f, 1.0f)] public float UnbuyableShade = 0.4f;
        [Tooltip("Title screen: grey text in the empty title box")]
        public string TitleBoxText = "Title";
        [Tooltip("Core Mechanic screen: the line explaining what to do")]
        [TextArea(1, 3)] public string MechanicScreenHint = "What players do: a verb and its -ing form.";
        [Tooltip("Core Mechanic screen: grey text in the empty verb box")]
        public string VerbBoxText = "Verb, e.g. fight";
        [Tooltip("Core Mechanic screen: grey text in the empty -ing box")]
        public string GerundBoxText = "Gerund, e.g. fighting";
        [Tooltip("Core Subject screen: the line explaining what to do")]
        [TextArea(1, 3)] public string SubjectScreenHint = "What the game is about: a noun and its plural.";
        [Tooltip("Core Subject screen: grey text in the empty noun box")]
        public string NounBoxText = "Noun, e.g. robot";
        [Tooltip("Core Subject screen: grey text in the empty plural box")]
        public string PluralNounBoxText = "Plural noun, e.g. robots";
        [Tooltip("Location screen: the line explaining what to do")]
        [TextArea(1, 3)] public string LocationScreenHint = "Where the game takes place.";
        [Tooltip("Location screen: grey text in the empty box")]
        public string LocationBoxText = "Location, e.g. hell";
        [Tooltip("Main Character screen: the line explaining what to do")]
        [TextArea(1, 3)] public string CharacterScreenHint = "Who you play as, with 'a' if they need it, and their pronoun.";
        [Tooltip("Main Character screen: grey text in the empty character box")]
        public string CharacterBoxText = "Who, e.g. a store clerk";
        [Tooltip("Main Character screen: grey text in the empty pronoun box")]
        public string PronounBoxText = "Pronoun: he, she, they or it";
        [Tooltip("Core Style screen: the line explaining what to do")]
        [TextArea(1, 3)] public string StyleScreenHint = "How the game feels, in one adjective.";
        [Tooltip("Core Style screen: grey text in the empty box")]
        public string StyleBoxText = "Style, e.g. gorey";
        [Tooltip("Main Goal screen: the line explaining what to do")]
        [TextArea(1, 3)] public string GoalScreenHint = "What the player is trying to do. Write it as it reads after 'to'.";
        [Tooltip("Main Goal screen: grey text in the empty box")]
        public string GoalBoxText = "Goal, e.g. kill god";
        [Tooltip("Ship It screen: the line explaining what to do")]
        [TextArea(1, 3)] public string ShipItScreenHint = "Polish your game until it shines, then ship it.";

        [Header("Error Messages")]
        [Tooltip("Shown when Next is pressed on the title screen with nothing typed")]
        public string TitleEmptyHint = "Type a title first.";
        [Tooltip("Shown when the title was used before. {0} is the title")]
        public string TitleUsedHint = "You've already made a game called '{0}'.";
        [Tooltip("Core Mechanic: shown when Lock is pressed with no verb")]
        public string VerbEmptyHint = "Type a verb first, like 'fight'.";
        [Tooltip("Core Mechanic: shown when the -ing box is empty. {0} is the verb")]
        public string GerundEmptyHint = "Type the -ing form of '{0}' too.";
        [Tooltip("Core Mechanic: shown when the -ing form doesn't end in 'ing' (if the balance settings ask for that)")]
        public string GerundNotIngHint = "The gerund has to end in 'ing', like 'fighting'.";
        [Tooltip("Core Mechanic: shown when the -ing form doesn't match the verb (if the balance settings ask for that). {0} is the verb, {1} the -ing form")]
        public string GerundMismatchHint = "'{1}' isn't the -ing form of '{0}'.";
        [Tooltip("Core Subject: shown when Lock is pressed with no noun")]
        public string NounEmptyHint = "Type a noun first, like 'rat'.";
        [Tooltip("Core Subject: shown when the plural box is empty. {0} is the noun")]
        public string PluralEmptyHint = "Type the plural of '{0}' too.";
        [Tooltip("Location: shown when Lock is pressed with nothing typed")]
        public string LocationEmptyHint = "Type where it happens, like 'hell', 'a haunted mall' or 'Ohio'.";
        [Tooltip("Main Character: shown when Lock is pressed with nothing typed")]
        public string CharacterEmptyHint = "Type who you play as, like 'a store clerk' or 'John Something'.";
        [Tooltip("Main Character: shown when the pronoun isn't he, she, they or it. {0} is the character")]
        public string PronounHint = "Type he, she, they or it for {0}'s pronoun.";
        [Tooltip("Core Style: shown when Lock is pressed with nothing typed")]
        public string StyleEmptyHint = "Type a style, like 'gorey' or 'cozy'.";
        [Tooltip("Main Goal: shown when Lock is pressed with nothing typed")]
        public string GoalEmptyHint = "Type the goal, like 'kill god' or 'win the lottery'.";

        [Header("Complexity Screen")]
        [Tooltip("Shown after Develop Game, to pick how complex the new game is")]
        public GameObject ComplexityPanel;
        [Tooltip("One button per complexity, 1 to 3. Locked ones are greyed out")]
        public Button[] ComplexityButtons = new Button[MaxComplexity];

        [Header("Ship It Screen")]
        [Tooltip("Optional. Sums up the game about to ship")]
        public TMP_Text ShipSummaryText;
        [Tooltip("Name your game screen: the whole game described, the same as on the polish screen")]
        public TMP_Text TitleSummaryText;
        public ComputerHoldButton PolishButton;
        public TMP_Text PolishLabel;
        public RectTransform PolishBarBack;
        public RectTransform PolishBarFill;
        [Tooltip("Optional. Next to the bar: the extra chance of success overworking the polish is adding")]
        public TMP_Text PolishBonusText;
        [FormerlySerializedAs("DistributeButton")] public Button ShipButton;

        [Header("Pitch")]
        [Tooltip("The line on the Core Mechanic screen that sums up the game as it's typed. Uses the same tokens as reviews, " +
                 "like *Game Verb*, *a Game Gerund* or *Game Plural Noun*, and word banks too. See the Review Database's guide")]
        [TextArea(2, 4)] public string MechanicPitch = "*a Game Gerund* game where you *Game Verb* something.";
        [Tooltip("The same, on the Core Subject screen")]
        [TextArea(2, 4)] public string SubjectPitch = "*a Game Gerund* game where you *Game Verb* *Game Plural Noun*.";
        [Tooltip("The same, on the Location screen")]
        [TextArea(2, 4)] public string LocationPitch = "*a Game Gerund* game where you *Game Verb* *Game Plural Noun* in *Game Location*.";
        [Tooltip("The same, on the Main Character screen")]
        [TextArea(2, 4)] public string CharacterPitch = "*a Game Gerund* game where you play as *Game Character* and *Game Verb* *Game Plural Noun* in *Game Location*.";
        [Tooltip("The same, on the Core Style screen")]
        [TextArea(2, 4)] public string StylePitch = "*a Game Style* *Game Gerund* game where you play as *Game Character* and *Game Verb* *Game Plural Noun* in *Game Location*.";
        [Tooltip("The same, on the Main Goal screen")]
        [TextArea(2, 4)] public string GoalPitch = "*a Game Style* *Game Gerund* game where you play as *Game Character*. The goal is to *Game Goal*.";
        [Tooltip("The same, on the Ship It screen, for a complexity 1 game")]
        [TextArea(2, 4)] public string ShipPitch = "*a Game Gerund* game where you *Game Verb* *Game Plural Noun*.";
        [Tooltip("The Ship It screen's line for a complexity 2 game")]
        [TextArea(2, 4)] public string ShipPitch2 = "*a Game Gerund* game where you play as *Game Character* and *Game Verb* *Game Plural Noun* in *Game Location*.";
        [Tooltip("The Ship It screen's line for a complexity 3 game")]
        [TextArea(2, 4)] public string ShipPitch3 = "*a Game Style* *Game Gerund* game where you play as *Game Character* and *Game Verb* *Game Plural Noun* in *Game Location*. The goal is to *Game Goal*.";
        [Tooltip("How a typed word looks. {0} is the word")]
        public string PitchWordStyle = "<b>{0}</b>";
        [Tooltip("How a word not typed yet looks. {0} is its name, like 'verb'")]
        public string PitchPlaceholderStyle = "<color=#888888><i>{0}</i></color>";

        [Header("Review Screen")]
        [Tooltip("The big overall score at the top, shown the moment the review screen opens")]
        public TMP_Text ScoreText;
        [Tooltip("What the score says. {0} is the percent, {1} the rating (Good, Average, Bad), {2} the complexity")]
        [TextArea(1, 3)] public string ScoreFormat = "{0}% positive!\n<size=45%>{1} review - Complexity {2}</size>";
        [Tooltip("The review itself")]
        public TMP_Text ReviewText;
        [Tooltip("One row of the breakdown: an Image called Icon and a text called Text. It's copied once for each part of the game " +
                 "and stays hidden itself")]
        public RectTransform BreakdownRowTemplate;
        [Tooltip("How far apart the breakdown rows are")]
        public float BreakdownRowSpacing = 23.0f;
        public TMP_Text PayText;
        public Button AcceptButton;
        [Tooltip("Says Accept for a new review, Back for an old one from the library")]
        public TMP_Text AcceptLabel;

        [Header("Past Ideas Picker")]
        [Tooltip("The Core Mechanic screen's Past Ideas button. The other part screens have theirs in their own section")]
        public Button MechanicPastIdeasButton;
        [Tooltip("The Core Subject screen's Past Ideas button")]
        public Button SubjectPastIdeasButton;
        [Tooltip("The list that pops up over a part screen")]
        public GameObject IdeaPickerPanel;
        public TMP_Text IdeaPickerTitle;
        [Tooltip("One button per idea on a page. Their labels show the idea")]
        public Button[] IdeaPickerRows = new Button[0];
        public Button IdeaPickerPrevButton;
        public Button IdeaPickerNextButton;
        public TMP_Text IdeaPickerPageText;
        [Tooltip("Closes the list. Can be a big see-through button behind the list, so clicking anywhere else closes it")]
        public Button IdeaPickerCloseButton;

        [Header("Scrap Game")]
        [Tooltip("Shown while a game is being made. Throws the game away and goes back to the home screen. " +
                 "Needs clicking twice, so it can't happen by accident")]
        public Button ScrapButton;
        public TMP_Text ScrapLabel;
        [Tooltip("The button's normal words. Taken from the Scrap Label's own text when it has some, so edit it there")]
        public string ScrapText = "Scrap";
        public string ScrapConfirmText = "Click again to scrap!";
        [Tooltip("The same, while a controller is being used")]
        public string ControllerScrapConfirmText = "Press A again to scrap!";
        public string TouchScrapConfirmText = "Tap again to scrap!";
        [Tooltip("How long the second click has before the button calms down again")]
        [Min(0.5f)] public float ScrapConfirmSeconds = 3.0f;
        [Tooltip("Plays when a game is scrapped")]
        public SoundEvent ScrapSound = new SoundEvent();
        [Tooltip("Plays on the first click, asking to click again")]
        public SoundEvent ScrapWarnSound = new SoundEvent();

        [Header("Review Reveal")]
        [Tooltip("Seconds after the score before the review comes in")]
        [Min(0.0f)] public float ReviewDelay = 1.0f;
        [Tooltip("Seconds the review takes to fade and slide in")]
        [Min(0.01f)] public float ReviewFadeTime = 0.35f;
        [Tooltip("Seconds between each breakdown row popping in")]
        [Min(0.0f)] public float RowInterval = 0.35f;
        [Tooltip("Seconds after the last row before the pay shows")]
        [Min(0.0f)] public float PayDelay = 0.5f;
        [Tooltip("Seconds after the pay before the Accept button shows")]
        [Min(0.0f)] public float AcceptDelay = 0.3f;
        [Tooltip("How big things start when they pop in, shrinking back to normal")]
        [Min(1.0f)] public float PopScale = 1.35f;
        [Tooltip("How big the score starts when it pops in")]
        [Min(1.0f)] public float ScorePopScale = 1.7f;
        [Tooltip("Seconds a pop takes to settle")]
        [Min(0.01f)] public float PopTime = 0.25f;
        [Tooltip("Old reviews opened from the library play the reveal too. Off, they show all at once")]
        public bool AnimateOldReviews = false;

        [Header("Review Sounds")]
        [Tooltip("Plays with the score, for a good review")]
        public SoundEvent ScoreGoodSound = new SoundEvent();
        [Tooltip("Plays with the score, for an average review")]
        public SoundEvent ScoreAverageSound = new SoundEvent();
        [Tooltip("Plays with the score, for a bad review")]
        public SoundEvent ScoreBadSound = new SoundEvent();
        [Tooltip("Plays as the review comes in")]
        public SoundEvent ReviewRevealSound = new SoundEvent();
        [Tooltip("Plays as each breakdown row pops in")]
        public SoundEvent PartRevealSound = new SoundEvent();
        [Tooltip("Plays as the pay pops in")]
        public SoundEvent PayRevealSound = new SoundEvent();
        [Tooltip("Plays as the Accept button shows")]
        public SoundEvent AcceptRevealSound = new SoundEvent();

        [Header("Ideas Screen")]
        [Tooltip("One line per mechanic or subject, a page at a time")]
        [FormerlySerializedAs("MechanicsListText")] public TMP_Text IdeasListText;
        [Tooltip("Ideas per page. 0 fits as many as the list's space holds at its biggest font size, so resizing the list just works")]
        [FormerlySerializedAs("MechanicsPerPage")]
        [Min(0)] public int IdeasPerPage = 0;
        [FormerlySerializedAs("MechanicsPageText")] public TMP_Text IdeasPageText;
        [FormerlySerializedAs("MechanicsPrevButton")] public Button IdeasPrevButton;
        [FormerlySerializedAs("MechanicsNextButton")] public Button IdeasNextButton;

        [Header("Stripes")]
        [Tooltip("Background behind every other idea on the Ideas page, so the list is easier to read")]
        public Color StripeColor = new Color(1.0f, 1.0f, 1.0f, 0.07f);
        [Tooltip("How much darker every other row of the Reuse Idea list is, 0 to 1")]
        [Range(0.0f, 1.0f)] public float PickerStripeDarken = 0.2f;

        [Header("Reviews Screen")]
        [Tooltip("One button per game on a page. Its first TMP text child shows the game")]
        public Button[] LibraryRows = new Button[0];
        [Tooltip("Shown when there are no games yet")]
        public TMP_Text LibraryEmptyText;
        public TMP_Text LibraryPageText;
        public Button LibraryPrevButton;
        public Button LibraryNextButton;

        [Header("Develop")]
        [Tooltip("What the Develop button says until the idea is locked in. After that it shows Develop and its percent")]
        public string LockToDevelopText = "Lock Idea to Develop";

        [Header("Good Idea Chance")]
        [Tooltip("{0} is the % chance of an idea good enough for a good review (Balance's Good Review Score), at the player's " +
                 "Inspiration right now. Once it's locked in, the chance it had")]
        public string ChanceFormat = "Good idea: {0}%";
        [Tooltip("Shown instead for an idea used before, as it isn't rolled again")]
        public string UsedChanceText = "Used before";

        [Header("Overwork")]
        [Tooltip("The text next to a bar once it's past 100%. {0} is the extra chance of success, like 2.5")]
        public string BonusFormat = "+{0}%\n<size=70%>success</size>";
        [Tooltip("The same, once overworking it is maxed out")]
        public string BonusMaxedFormat = "<color=#FFC226>+{0}%\n<size=70%>MAXED</size></color>";
        [Tooltip("Plays once when overworking is maxed out (and again on pressing it once it is). The hold loop stops then too")]
        public SoundEvent OverworkMaxedSound = new SoundEvent();

        [Header("Used Idea Warning")]
        [Tooltip("Pops up when Lock is pressed on an idea used before, showing how good it will be. Lock It In locks it anyway")]
        public GameObject ReuseWarningPanel;
        public TMP_Text ReuseWarningText;
        public Button ReuseWarningConfirmButton;
        [Tooltip("Closes the pop up without locking. Can also be a big see-through button behind it")]
        public Button ReuseWarningCancelButton;
        [Tooltip("{0} is the idea, {1} how many games used it, {2} its quality if reused")]
        [TextArea(2, 5)] public string ReuseWarningFormat = "You've used <b>{0}</b> before ({1}x).\n\nIf reused it will be: <b>{2}</b>\n<size=75%>Each reuse makes an idea worse.</size>";

        [Header("Reviews")]
        [Tooltip("All the review sentences and the random word banks they use. Open the asset to see the writing guide")]
        public ReviewDatabase Reviews;

        [Header("Game Dev EXP")]
        [Tooltip("Shows the player's EXP on the home screen")]
        public TMP_Text ExpText;
        [Tooltip("{0} is the EXP")]
        public string ExpFormat = "Game Dev EXP: {0}";
        [Tooltip("EXP the player has to spend. Loaded from the save file while playing")]
        public int GameDevExp;

        [Header("Upgrades")]
        [Tooltip("The screen opened by the Upgrades button on the home screen")]
        public GameObject UpgradesPanel;
        [Tooltip("One button per upgrade on the page. Click one to buy it")]
        public Button[] UpgradeRows = new Button[0];
        [Tooltip("Optional. Shown on the home screen while there's an upgrade the player has the EXP to buy")]
        public GameObject UpgradeBadge;
        [Tooltip("Shows the EXP to spend at the top of the Upgrades screen. Uses EXP Format")]
        public TMP_Text UpgradesExpText;
        public TMP_Text UpgradesPageText;
        public Button UpgradesPrevButton;
        public Button UpgradesNextButton;
        [Tooltip("Plays when an upgrade is bought")]
        public SoundEvent UpgradeBoughtSound = new SoundEvent();
        [Tooltip("Ids of the upgrades bought. Loaded from the save file while playing")]
        public List<string> OwnedUpgrades = new List<string>();

        [Header("Debug")]
        [Tooltip("Text size of the live debug panel. The panel shows when Debug Mode is on in the Master object's Game Master")]
        [Range(8, 30)] public int DebugFontSize = 14;

        // debug info shows how everything is worked out: a live panel on the right of the game view, extra lines on the
        // review screen, and Console logs. switched on with Debug Mode on the Game Master
        private static bool DebugMode => GameMaster.Debugging;

        [Header("Records (filled in while playing, loaded from the save file)")]
        [Tooltip("Every title used so far. Titles can't be used twice")]
        public List<string> UsedTitles = new List<string>();
        [Tooltip("Every core mechanic and core subject locked in so far, with its hidden quality")]
        public List<CreatedWord> CreatedWords = new List<CreatedWord>();
        [Tooltip("Every game shipped, oldest first, with its review")]
        public List<FinishedGame> Games = new List<FinishedGame>();
        [Tooltip("Review templates the player has been given, seen longest ago first. Reviews are dealt like a deck: " +
                 "unseen ones first, and each one dealt goes to the bottom")]
        public List<string> SeenReviews = new List<string>();

        [Header("Game Being Made")]
        public string CurrentTitle = "";
        [Tooltip("Motivation used up on the game being made so far. Given back if it's scrapped")]
        public float SpentMotivation;
        [Tooltip("Inspiration used up on the game being made so far (locking ideas in, and working). Given back if it's scrapped")]
        public float SpentInspiration;
        [Tooltip("1, 2 or 3")]
        [Range(1, MaxComplexity)] public int Complexity = 1;
        [Tooltip("The verb and its gerund")]
        public PickedWord Mechanic = new PickedWord();
        [Tooltip("The noun and its plural")]
        public PickedWord Subject = new PickedWord();
        [Tooltip("Complexity 2 and up")]
        public PickedWord Location = new PickedWord();
        [Tooltip("Complexity 2 and up. The other form is its pronoun")]
        public PickedWord Character = new PickedWord();
        [Tooltip("Complexity 3")]
        public PickedWord Style = new PickedWord();
        [Tooltip("Complexity 3")]
        public PickedWord Goal = new PickedWord();
        public float MechanicDevelopTime;
        public float SubjectDevelopTime;
        public float LocationDevelopTime;
        public float CharacterDevelopTime;
        public float StyleDevelopTime;
        public float GoalDevelopTime;
        public float PolishTime;

        private Screen _screen = Screen.Home;
        private WordKind _part;
        private PartScreen _mechanicScreen, _subjectScreen;
        private float _pendingPay;
        private bool _pendingPayPaid;   // _pendingPay is already in the player's money, so Accept doesn't pay it again

        // the review on the Review screen, and whether it's an old one opened from the library
        private FinishedGame _shownGame;
        private bool _viewingOld;
        private int _ideasPage;
        // a game is under way from the moment its complexity is picked. the title is only asked for after the last part
        private bool _gameStarted;
        private int _libraryPage;

        // -------------------------------------
        // Screen text

        // puts the Screen Text section onto the screens. Each screen's line is its child called Hint
        private void ApplyScreenText()
        {
            SetHint(TitlePanel, TitleScreenHint);
            SetHint(CoreMechanicPanel, MechanicScreenHint);
            SetHint(CoreSubjectPanel, SubjectScreenHint);
            SetHint(LocationScreen?.Panel, LocationScreenHint);
            SetHint(CharacterScreen?.Panel, CharacterScreenHint);
            SetHint(StyleScreen?.Panel, StyleScreenHint);
            SetHint(GoalScreen?.Panel, GoalScreenHint);
            SetHint(ShipItPanel, ShipItScreenHint);

            SetBoxText(TitleField, TitleBoxText);
            SetBoxText(VerbField, VerbBoxText);
            SetBoxText(GerundField, GerundBoxText);
            SetBoxText(NounField, NounBoxText);
            SetBoxText(PluralNounField, PluralNounBoxText);
            SetBoxText(LocationScreen?.Field, LocationBoxText);
            SetBoxText(CharacterScreen?.Field, CharacterBoxText);
            SetBoxText(CharacterScreen?.SecondField, PronounBoxText);
            SetBoxText(StyleScreen?.Field, StyleBoxText);
            SetBoxText(GoalScreen?.Field, GoalBoxText);
        }

        private static void SetHint(GameObject panel, string text)
        {
            if (panel == null) return;

            Transform child = panel.transform.Find("Hint");
            TMP_Text hint = child != null ? child.GetComponent<TMP_Text>() : null;
            if (hint == null || hint.text == text) return;

            hint.text = text;
            MarkChanged(hint);
        }

        private static void SetBoxText(ComputerTextField field, string text)
        {
            if (field == null) return;

            if (field.Placeholder != text)
            {
                field.Placeholder = text;
                MarkChanged(field);
            }

            field.Value = field.Value;   // redraws the box
        }

        // so changes made while not playing are saved with the scene
        private static void MarkChanged(UnityEngine.Object thing)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.EditorUtility.SetDirty(thing);
#endif
        }

#if UNITY_EDITOR
        // shows edits on the screens straight away. Delayed, because text can't be changed during OnValidate
        private void OnValidate()
        {
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null) ApplyScreenText();
            };
        }
#endif

        private void Awake()
        {
            ApplyScreenText();

            if (Balance == null) Balance = GetComponent<GameDevBalance>();
            if (Terminal == null) Terminal = GetComponentInParent<ComputerTerminal>();
            if (Terminal != null) Terminal.OnExited += HandleExited;

            // the label's own words win, so renaming the button in the scene sticks
            if (ScrapLabel != null && !string.IsNullOrWhiteSpace(ScrapLabel.text)) ScrapText = ScrapLabel.text;
            // with the label switched off, the button shows its icon and only uses words to confirm
            _scrapShowsIcon = ScrapLabel != null && !ScrapLabel.gameObject.activeSelf;

            // the first two screens have their own Inspector sections from before complexity existed. wrap them up so all
            // six part screens work the same way
            _mechanicScreen = new PartScreen
            {
                Panel = CoreMechanicPanel, Field = VerbField, SecondField = GerundField, RandomButton = MechanicRandomButton, PastIdeasButton = MechanicPastIdeasButton,
                LockButton = MechanicLockButton, DevelopButton = MechanicDevelopButton, DevelopLabel = MechanicDevelopLabel,
                BarBack = MechanicBarBack, BarFill = MechanicBarFill, BonusText = MechanicBonusText, ChanceText = MechanicChanceText, NextButton = MechanicNextButton, PitchText = MechanicPitchText,
            };
            _subjectScreen = new PartScreen
            {
                Panel = CoreSubjectPanel, Field = NounField, SecondField = PluralNounField, RandomButton = SubjectRandomButton, PastIdeasButton = SubjectPastIdeasButton,
                LockButton = SubjectLockButton, DevelopButton = SubjectDevelopButton, DevelopLabel = SubjectDevelopLabel,
                BarBack = SubjectBarBack, BarFill = SubjectBarFill, BonusText = SubjectBonusText, ChanceText = SubjectChanceText, NextButton = SubjectNextButton, PitchText = SubjectPitchText,
            };

            Listen(MakeGameButton, OpenGameMaker);
            Listen(IdeasButton, OpenIdeas);
            Listen(ReviewsButton, OpenLibrary);
            Listen(UpgradesButton, OpenUpgrades);
            Listen(UpgradesPrevButton, () => { _upgradesPage--; RefreshUpgrades(); });
            Listen(UpgradesNextButton, () => { _upgradesPage++; RefreshUpgrades(); });

            for (int i = 0; i < UpgradeRows.Length; i++)
            {
                int row = i;
                Listen(UpgradeRows[i], () => BuyUpgrade(_upgradesPage * UpgradeRows.Length + row));
            }

            Listen(TitleSubmitButton, SubmitTitle);
            Listen(TitleRandomButton, RandomizeTitle);
            Listen(ShipButton, Ship);

            for (int i = 0; i < ComplexityButtons.Length; i++)
            {
                int level = i + 1;
                Listen(ComplexityButtons[i], () => PickComplexity(level));
            }

            foreach (WordKind kind in PartOrder)
            {
                WordKind part = kind;
                PartScreen screen = ScreenFor(part);
                Listen(screen.RandomButton, () => RandomizePart(part));
                Listen(screen.PastIdeasButton, () => OpenIdeaPicker(part));
                Listen(screen.LockButton, () => LockPart(part));
                Listen(screen.NextButton, () => SubmitPart(part));

                // Enter in the first box moves to the second, Enter in the second (or the only one) locks it in.
                // Tab goes back and forth between the two
                ComputerTextField second = screen.SecondField;
                if (screen.Field != null) screen.Field.OnSubmitted += _ => FocusOrLock(second, () => LockPart(part));
                if (second != null) second.OnSubmitted += _ => LockPart(part);
                if (screen.Field != null && second != null)
                {
                    screen.Field.NextField = second;
                    second.NextField = screen.Field;
                }
            }
            Listen(AcceptButton, Accept);
            Listen(IdeaPickerPrevButton, () => { _pickerPage--; RefreshIdeaPicker(); });
            Listen(IdeaPickerNextButton, () => { _pickerPage++; RefreshIdeaPicker(); });
            Listen(IdeaPickerCloseButton, CloseIdeaPicker);
            Listen(ScrapButton, PressScrap);
            Listen(ReuseWarningConfirmButton, ConfirmReuse);
            Listen(ReuseWarningCancelButton, CloseReuseWarning);
            if (ReuseWarningPanel != null) ReuseWarningPanel.SetActive(false);

            for (int i = 0; i < IdeaPickerRows.Length; i++)
            {
                int row = i;
                Listen(IdeaPickerRows[i], () => PickIdea(row));
            }

            if (IdeaPickerPanel != null) IdeaPickerPanel.SetActive(false);
            if (IdeaPickerPanel != null) IdeaPickerPanel.AddComponent<ModalPanel>();
            if (ReuseWarningPanel != null) ReuseWarningPanel.AddComponent<ModalPanel>();
            Listen(IdeasPrevButton, () => { _ideasPage--; RefreshIdeas(); });
            Listen(IdeasNextButton, () => { _ideasPage++; RefreshIdeas(); });
            Listen(LibraryPrevButton, () => { _libraryPage--; RefreshLibrary(); });
            Listen(LibraryNextButton, () => { _libraryPage++; RefreshLibrary(); });

            for (int i = 0; i < LibraryRows.Length; i++)
            {
                int row = i;
                Listen(LibraryRows[i], () => OpenOldReview(_libraryPage * LibraryRows.Length + row));
            }

            if (TitleField != null) TitleField.OnSubmitted += _ => SubmitTitle();

            Load();
            ApplyPlayerUpgrades();

            // a game shipped last time but its pay never accepted: show that review again so it can be
            if (_pendingPay > 0.0f && Games.Count > 0) ShowReview(Games[Games.Count - 1], false);
            else Show(Screen.Home);
        }

        private void OnDestroy()
        {
            SaveGame.Unregister(SaveKey, Capture);
            if (Terminal != null) Terminal.OnExited -= HandleExited;
        }

        // getting up goes back to the home screen, keeping the game being made. a new review stays up until it's
        // accepted, so it isn't missed
        private void HandleExited()
        {
            if (_screen == Screen.Review && !_viewingOld && _pendingPay > 0.0f) return;

            if (IdeaPickerPanel != null) IdeaPickerPanel.SetActive(false);
            CloseReuseWarning();
            GoHome();
        }

        // back (right click, or the controller's B): closes a pop up, or goes back towards the home screen
        public bool GoBack()
        {
            if (IdeaPickerPanel != null && IdeaPickerPanel.activeSelf)
            {
                CloseIdeaPicker();
                return true;
            }

            if (ReuseWarningPanel != null && ReuseWarningPanel.activeSelf)
            {
                CloseReuseWarning();
                return true;
            }

            if (_screen == Screen.Home || Terminal == null || Terminal.ScreenCanvas == null) return false;

            foreach (Button button in Terminal.ScreenCanvas.GetComponentsInChildren<Button>())
            {
                if (!button.IsInteractable()) continue;
                for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                {
                    if (button.onClick.GetPersistentMethodName(i) != nameof(GoHome)) continue;
                    button.onClick.Invoke();
                    return true;
                }
            }

            // a screen with no home button still backs out to home first. a new review waiting to be accepted doesn't
            if (_screen == Screen.Review && !_viewingOld && _pendingPay > 0.0f) return false;
            GoHome();
            return true;
        }

        public void ScrollTo(RectTransform item) { }   // nothing here scrolls
        public bool Skips(Selectable item) => false;
        public void Nudge(int direction) { }

        private static void Listen(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null) button.onClick.AddListener(action);
        }

        private static void FocusOrLock(ComputerTextField next, Action lockAction)
        {
            if (next != null && next.IsInteractable()) next.Focus();
            else lockAction();
        }

        private void Update()
        {
            UpdateUpgradeBadge();

            PlayerStats stats = GetStats();

            foreach (WordKind kind in PartOrder)
            {
                PartScreen screen = ScreenFor(kind);
                PickedWord picked = Part(kind);
                ref float developTime = ref DevelopTime(kind);

                // the Instant Game Development cheat: developed the moment it's locked in
                if (GameMaster.CheatInstantGameDevelopment && picked.IsSet && developTime < Balance.DevelopSeconds) developTime = Balance.DevelopSeconds;
                GiveDevelopExp(kind, developTime);

                // what can be pressed depends on what has been locked in
                SetInteractable(screen.Field, !picked.IsSet);
                SetInteractable(screen.SecondField, !picked.IsSet);
                SetInteractable(screen.RandomButton, !picked.IsSet);
                SetInteractable(screen.PastIdeasButton, !picked.IsSet && HasPastIdeas(kind));
                SetInteractable(screen.LockButton, !picked.IsSet);
                SetInteractable(screen.DevelopButton, picked.IsSet);
                SetInteractable(screen.NextButton, picked.IsSet && developTime >= Balance.DevelopSeconds);

                bool onScreen = _screen == Screen.Part && _part == kind;
                if (onScreen) DoWork(stats, screen.DevelopButton, ref developTime, Balance.DevelopSeconds, Balance.DevelopDrain, DevelopSpeed);
                ShowProgress(screen.DevelopLabel, "Develop", screen.BarBack, screen.BarFill, developTime / Balance.DevelopSeconds);
                ShowBonus(screen.BonusText, screen.DevelopButton, developTime, Balance.DevelopSeconds);
                if (!picked.IsSet && screen.DevelopLabel != null) screen.DevelopLabel.text = LockToDevelopText;

                // the pitch follows the boxes as they're typed in
                if (onScreen) ShowPitch(screen.PitchText, PitchTemplate(kind));
                if (onScreen) ShowChance(screen, picked, kind);
            }

            // the scrap button calms down if the second click doesn't come in time
            if (_scrapArmedUntil > 0.0f && Time.time > _scrapArmedUntil) DisarmScrap();

            if (GameMaster.CheatInstantGameDevelopment && _screen == Screen.ShipIt && PolishTime < Balance.PolishSeconds) PolishTime = Balance.PolishSeconds;
            SetInteractable(ShipButton, PolishTime >= Balance.PolishSeconds);
            if (_screen == Screen.ShipIt) DoWork(stats, PolishButton, ref PolishTime, Balance.PolishSeconds, Balance.PolishDrain, DevelopSpeed);
            ShowProgress(PolishLabel, "Polish", PolishBarBack, PolishBarFill, PolishTime / Balance.PolishSeconds);
            ShowBonus(PolishBonusText, PolishButton, PolishTime, Balance.PolishSeconds);
        }

        /// <summary>The % chance a new idea comes out good enough for a good review, at the given Inspiration (0-100).</summary>
        public float GoodIdeaPercent(float inspiration) => GoodPercent(GetChancePercents(inspiration));

        private float GoodPercent(float[] percents)
        {
            float good = 0.0f;
            for (int i = 0; i < percents.Length && i < Balance.QualityTiers.Length; i++)
            {
                if (Balance.QualityTiers[i].Score >= Balance.GoodReviewScore) good += percents[i];
            }
            return good;
        }

        private void ShowChance(PartScreen screen, PickedWord picked, WordKind kind)
        {
            if (screen.ChanceText == null) return;

            bool used;
            float percent = 0.0f;
            if (picked.IsSet)
            {
                used = picked.Reused;
                if (!used) percent = GoodPercent(picked.ChancePercents ?? GetChancePercents(picked.InspirationAtRoll));
            }
            else
            {
                string typed = Clean(screen.Field != null ? screen.Field.Value : "");
                used = typed.Length > 0 && CreatedWords.Exists(w => w.Kind == kind && string.Equals(w.Word, typed, StringComparison.OrdinalIgnoreCase));
                if (!used) percent = GoodIdeaPercent(CurrentInspiration());
            }

            string text = used ? UsedChanceText : string.Format(ChanceFormat, Mathf.RoundToInt(percent));
            if (screen.ChanceText.text != text) screen.ChanceText.text = text;
        }

        // only rewritten when a word or the template changes, so random bank words don't flicker every frame
        private void ShowPitch(TMP_Text label, string template)
        {
            if (label == null) return;

            string key = template + "|" + CurrentTitle;
            foreach (WordKind kind in PartOrder)
            {
                PartScreen screen = ScreenFor(kind);
                key += "|" + PitchValue(Part(kind), screen.Field, true) + "/" + PitchValue(Part(kind), screen.SecondField, false);
            }

            if (_pitchKeys.TryGetValue(label, out string last) && last == key) return;

            _pitchKeys[label] = key;
            label.text = Pitch(template);
        }

        // -------------------------------------
        // Parts

        private PartScreen ScreenFor(WordKind kind)
        {
            switch (kind)
            {
                case WordKind.CoreMechanic: return _mechanicScreen ?? new PartScreen();
                case WordKind.CoreSubject: return _subjectScreen ?? new PartScreen();
                case WordKind.Location: return LocationScreen ?? (LocationScreen = new PartScreen());
                case WordKind.MainCharacter: return CharacterScreen ?? (CharacterScreen = new PartScreen());
                case WordKind.CoreStyle: return StyleScreen ?? (StyleScreen = new PartScreen());
                default: return GoalScreen ?? (GoalScreen = new PartScreen());
            }
        }

        private string PitchTemplate(WordKind kind)
        {
            switch (kind)
            {
                case WordKind.CoreMechanic: return MechanicPitch;
                case WordKind.CoreSubject: return SubjectPitch;
                case WordKind.Location: return LocationPitch;
                case WordKind.MainCharacter: return CharacterPitch;
                case WordKind.CoreStyle: return StylePitch;
                default: return GoalPitch;
            }
        }

        private string ShipPitchFor(int complexity) => complexity >= 3 ? ShipPitch3 : complexity == 2 ? ShipPitch2 : ShipPitch;

        /// <summary>The game being made's word for a part. Not locked in yet if it isn't set.</summary>
        private ref PickedWord Part(WordKind kind)
        {
            switch (kind)
            {
                case WordKind.CoreMechanic: return ref Mechanic;
                case WordKind.CoreSubject: return ref Subject;
                case WordKind.Location: return ref Location;
                case WordKind.MainCharacter: return ref Character;
                case WordKind.CoreStyle: return ref Style;
                default: return ref Goal;
            }
        }

        private ref float DevelopTime(WordKind kind)
        {
            switch (kind)
            {
                case WordKind.CoreMechanic: return ref MechanicDevelopTime;
                case WordKind.CoreSubject: return ref SubjectDevelopTime;
                case WordKind.Location: return ref LocationDevelopTime;
                case WordKind.MainCharacter: return ref CharacterDevelopTime;
                case WordKind.CoreStyle: return ref StyleDevelopTime;
                default: return ref GoalDevelopTime;
            }
        }

        /// <summary>The parts a game of this complexity has, in screen order.</summary>
        public static List<WordKind> PartsOf(int complexity)
        {
            List<WordKind> parts = new List<WordKind>();
            foreach (WordKind kind in PartOrder)
            {
                if (ComplexityOf(kind) <= complexity) parts.Add(kind);
            }
            return parts;
        }

        public static string PartName(WordKind kind)
        {
            switch (kind)
            {
                case WordKind.CoreMechanic: return "Core mechanic";
                case WordKind.CoreSubject: return "Core subject";
                case WordKind.Location: return "Location";
                case WordKind.MainCharacter: return "Main character";
                case WordKind.CoreStyle: return "Core style";
                default: return "Main goal";
            }
        }

        // short name for the Ideas list's Type column
        private static string KindShortName(WordKind kind)
        {
            switch (kind)
            {
                case WordKind.CoreMechanic: return "Verb";
                case WordKind.CoreSubject: return "Noun";
                case WordKind.Location: return "Location";
                case WordKind.MainCharacter: return "Character";
                case WordKind.CoreStyle: return "Style";
                default: return "Goal";
            }
        }

        private static PickedWord PartOf(FinishedGame game, WordKind kind)
        {
            switch (kind)
            {
                case WordKind.CoreMechanic: return game.Mechanic;
                case WordKind.CoreSubject: return game.Subject;
                case WordKind.Location: return game.Location;
                case WordKind.MainCharacter: return game.Character;
                case WordKind.CoreStyle: return game.Style;
                default: return game.Goal;
            }
        }

        /// <summary>"a store clerk" -> "the store clerk". Names and words without 'a' or 'an' are left alone.</summary>
        public static string WithThe(string text)
        {
            text = text ?? "";
            if (text.StartsWith("a ", StringComparison.OrdinalIgnoreCase)) return "the " + text.Substring(2);
            if (text.StartsWith("an ", StringComparison.OrdinalIgnoreCase)) return "the " + text.Substring(3);
            return text;
        }

        private static readonly string[] Pronouns = { "he", "she", "they", "it" };

        /// <summary>he, she, they or it, or null if the text isn't one of them.</summary>
        public static string ParsePronoun(string text)
        {
            string key = Clean(text).ToLowerInvariant();
            return Array.IndexOf(Pronouns, key) >= 0 ? key : null;
        }

        private readonly System.Collections.Generic.Dictionary<TMP_Text, string> _pitchKeys = new System.Collections.Generic.Dictionary<TMP_Text, string>();
        private ReviewDatabase _emptyDatabase;

        // fills in a pitch template the same way reviews are written. Words not typed yet show as placeholders
        private string Pitch(string template)
        {
            ReviewDatabase database = Reviews;
            if (database == null)
            {
                if (_emptyDatabase == null) _emptyDatabase = ScriptableObject.CreateInstance<ReviewDatabase>();
                database = _emptyDatabase;
            }

            string pronoun = ParsePronoun(PitchValue(Character, CharacterScreen != null ? CharacterScreen.SecondField : null, false));
            return database.Write(template ?? "", PitchWord, null, pronoun) ?? "";
        }

        private string PitchWord(string key, bool capital)
        {
            switch (key)
            {
                case "game title": return PitchStyle(Clean(CurrentTitle), "title", false);
                case "game verb": return PitchStyle(PitchText(WordKind.CoreMechanic, true), "verb", capital);
                case "game gerund": return PitchStyle(PitchText(WordKind.CoreMechanic, false), "gerund", capital);
                case "game noun": return PitchStyle(PitchText(WordKind.CoreSubject, true), "noun", capital);
                case "game plural noun": return PitchStyle(PitchText(WordKind.CoreSubject, false), "plural noun", capital);
                case "game location": return PitchStyle(PitchText(WordKind.Location, true), "location", capital);
                case "the game location": return PitchStyle(WithThe(PitchText(WordKind.Location, true)), "the location", capital);
                case "game character": return PitchStyle(PitchText(WordKind.MainCharacter, true), "character", capital);
                case "the game character": return PitchStyle(WithThe(PitchText(WordKind.MainCharacter, true)), "the character", capital);
                case "game style": return PitchStyle(PitchText(WordKind.CoreStyle, true), "style", capital);
                case "game goal": return PitchStyle(PitchText(WordKind.MainGoal, true), "goal", capital);
                default: return key;
            }
        }

        private string PitchText(WordKind kind, bool main)
        {
            PartScreen screen = ScreenFor(kind);
            return PitchValue(Part(kind), main ? screen.Field : screen.SecondField, main);
        }

        // the locked in word, or whatever is in the box so far
        private static string PitchValue(PickedWord picked, ComputerTextField field, bool main)
        {
            if (picked.IsSet) return main ? picked.Word : picked.AltForm;
            return Clean(field != null ? field.Value : "");
        }

        private string PitchStyle(string word, string placeholder, bool capital)
        {
            if (word.Length == 0) return PitchPlaceholderStyle.Replace("{0}", Capital(placeholder, capital));
            return PitchWordStyle.Replace("{0}", Escape(Capital(word, capital)));
        }

        // -------------------------------------
        // Screens

        private void Show(Screen screen)
        {
            _screen = screen;
            ComputerTextField.Unfocus();

            if (HomePanel != null) HomePanel.SetActive(screen == Screen.Home);
            if (ComplexityPanel != null) ComplexityPanel.SetActive(screen == Screen.Complexity);
            if (TitlePanel != null) TitlePanel.SetActive(screen == Screen.Title);

            foreach (WordKind kind in PartOrder)
            {
                GameObject panel = ScreenFor(kind).Panel;
                if (panel != null) panel.SetActive(screen == Screen.Part && _part == kind);
            }

            if (ShipItPanel != null) ShipItPanel.SetActive(screen == Screen.ShipIt);
            if (ReviewPanel != null) ReviewPanel.SetActive(screen == Screen.Review);
            if (IdeasPanel != null) IdeasPanel.SetActive(screen == Screen.Ideas);
            if (LibraryPanel != null) LibraryPanel.SetActive(screen == Screen.Library);
            if (UpgradesPanel != null) UpgradesPanel.SetActive(screen == Screen.Upgrades);

            // the game's title stays at the top of the screen for reference. a review shows the title of its own game
            if (GameTitleLabel != null)
            {
                string title = null;
                if (screen == Screen.Review) title = _shownGame != null ? _shownGame.Title : null;
                else if (screen == Screen.Part || screen == Screen.ShipIt) title = HasTitle ? CurrentTitle : null;

                GameTitleLabel.gameObject.SetActive(title != null);
                if (title != null) GameTitleLabel.text = Escape(title);
            }

            if (screen == Screen.Ideas) RefreshIdeas();
            if (screen == Screen.Library) RefreshLibrary();
            if (screen == Screen.Complexity) RefreshComplexity();
            if (screen == Screen.Upgrades) RefreshUpgrades();

            if (ShipSummaryText != null && screen == Screen.ShipIt)
            {
                ShipSummaryText.text = Pitch(ShipPitchFor(Complexity));
            }
            if (TitleSummaryText != null && screen == Screen.Title) TitleSummaryText.text = Pitch(ShipPitchFor(Complexity));

            if (MakeGameLabel != null) MakeGameLabel.text = IsGameInProgress() ? "Continue Game" : "Make Game";
            if (screen == Screen.Home) RefreshExp();

            CloseIdeaPicker();
            DisarmScrap();
            if (ScrapButton != null) ScrapButton.gameObject.SetActive(screen == Screen.Title || screen == Screen.Part || screen == Screen.ShipIt);
        }

        // ---------- past ideas ----------

        private readonly List<CreatedWord> _pickerWords = new List<CreatedWord>();
        private WordKind _pickerKind;
        private int _pickerPage;

        private bool HasPastIdeas(WordKind kind) => CreatedWords.Exists(w => w.Kind == kind);

        /// <summary>Past Ideas button. Lists every idea made before for this part, newest first, to pick one from.</summary>
        public void OpenIdeaPicker(WordKind kind)
        {
            if (IdeaPickerPanel == null || Part(kind).IsSet) return;

            _pickerKind = kind;
            _pickerPage = 0;
            _pickerWords.Clear();
            for (int i = CreatedWords.Count - 1; i >= 0; i--)
            {
                if (CreatedWords[i].Kind == kind) _pickerWords.Add(CreatedWords[i]);
            }

            if (_pickerWords.Count == 0)
            {
                Message("You haven't come up with any " + PartName(kind).ToLowerInvariant() + "s yet.");
                return;
            }

            ComputerTextField.Unfocus();
            IdeaPickerPanel.SetActive(true);
            IdeaPickerPanel.transform.SetAsLastSibling();   // drawn, and clicked, on top of everything
            if (IdeaPickerTitle != null) IdeaPickerTitle.text = "Past " + PartName(kind).ToLowerInvariant() + "s";
            RefreshIdeaPicker();
        }

        private void RefreshIdeaPicker()
        {
            int perPage = Mathf.Max(1, IdeaPickerRows.Length);
            int pages = Mathf.Max(1, Mathf.CeilToInt(_pickerWords.Count / (float)perPage));
            _pickerPage = Mathf.Clamp(_pickerPage, 0, pages - 1);

            for (int i = 0; i < IdeaPickerRows.Length; i++)
            {
                if (IdeaPickerRows[i] == null) continue;

                int index = _pickerPage * perPage + i;
                bool used = index < _pickerWords.Count;
                IdeaPickerRows[i].gameObject.SetActive(used);
                if (!used) continue;

                CreatedWord word = _pickerWords[index];
                StripePickerRow(i);
                TMP_Text label = IdeaPickerRows[i].GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = Escape(Shorten(BothForms(word.Word, word.AltForm), 40)) + "\n<size=80%>" + QualityText(word) + "</size>";
            }

            if (IdeaPickerPageText != null) IdeaPickerPageText.text = (_pickerPage + 1) + " / " + pages;
            SetInteractable(IdeaPickerPrevButton, _pickerPage > 0);
            SetInteractable(IdeaPickerNextButton, _pickerPage < pages - 1);
        }

        private void PickIdea(int row)
        {
            PlaytestLog.Count("Picked a past idea");
            int index = _pickerPage * Mathf.Max(1, IdeaPickerRows.Length) + row;
            if (index < 0 || index >= _pickerWords.Count) return;

            CreatedWord word = _pickerWords[index];
            PartScreen screen = ScreenFor(_pickerKind);
            if (screen.Field != null) screen.Field.Value = word.Word;
            if (screen.SecondField != null) screen.SecondField.Value = word.AltForm;

            CloseIdeaPicker();
            Message("");
        }

        private void CloseIdeaPicker()
        {
            if (IdeaPickerPanel != null) IdeaPickerPanel.SetActive(false);
        }

        // ---------- used idea warning ----------

        private WordKind _reuseKind;

        private void OpenReuseWarning(WordKind kind, CreatedWord word)
        {
            _reuseKind = kind;
            ComputerTextField.Unfocus();
            ReuseWarningPanel.SetActive(true);
            ReuseWarningPanel.transform.SetAsLastSibling();   // drawn, and clicked, on top of everything
            if (ReuseWarningText != null)
            {
                ReuseWarningText.text = string.Format(ReuseWarningFormat, Escape(BothForms(word.Word, word.AltForm)), word.TimesUsed, ReuseQualityText(word));
            }
            Message("");
        }

        private void ConfirmReuse()
        {
            CloseReuseWarning();
            if (_screen == Screen.Part && _part == _reuseKind) LockPart(_reuseKind, true);
        }

        private void CloseReuseWarning()
        {
            if (ReuseWarningPanel != null) ReuseWarningPanel.SetActive(false);
        }

        // ---------- scrapping the game ----------

        private float _scrapArmedUntil;
        private bool _scrapShowsIcon;

        private void ShowScrapWords(bool words)
        {
            if (!_scrapShowsIcon || ScrapButton == null) return;
            ScrapLabel.gameObject.SetActive(words);
            foreach (Transform child in ScrapButton.transform)
            {
                if (child != ScrapLabel.transform) child.gameObject.SetActive(!words);
            }
        }

        private void PressScrap()
        {
            if (_scrapArmedUntil > 0.0f && Time.time <= _scrapArmedUntil)
            {
                ScrapGame();
                return;
            }

            _scrapArmedUntil = Time.time + ScrapConfirmSeconds;
            if (ScrapLabel != null) ScrapLabel.text = InputMode.IsTouch ? TouchScrapConfirmText
                : InputMode.IsController ? ControllerScrapConfirmText : ScrapConfirmText;
            ShowScrapWords(true);
            PlayAppSound(ScrapWarnSound, "Scrap Warn Sound");
        }

        private void DisarmScrap()
        {
            _scrapArmedUntil = 0.0f;
            if (ScrapLabel != null) ScrapLabel.text = ScrapText;
            ShowScrapWords(false);
        }

        /// <summary>Throws away the game being made and goes home. Its title is freed up again, and the ideas locked in
        /// for it stay in the past ideas.</summary>
        public void ScrapGame()
        {
            string scrapped = CurrentTitle;
            PlaytestLog.Snapshot unscrapped = PlaytestLog.Now();
            if (!string.IsNullOrEmpty(CurrentTitle)) UsedTitles.Remove(CurrentTitle);

            // the Motivation and Inspiration put into it come back
            PlayerStats stats = GetStats();
            float motivation = SpentMotivation, inspiration = SpentInspiration;
            if (stats != null)
            {
                float motivationBefore = stats.Motivation, inspirationBefore = stats.Inspiration;
                stats.AddMotivation(motivation);
                stats.AddInspiration(inspiration);
                StatChangePopup.ShowSince(stats, StatType.Motivation, motivationBefore);
                StatChangePopup.ShowSince(stats, StatType.Inspiration, inspirationBefore);
            }

            ResetGame();
            Save();
            PlayAppSound(ScrapSound, "Scrap Sound");
            PlaytestLog.Event("SCRAPPED \"" + scrapped + "\"", unscrapped);
            Show(Screen.Home);
            Message(stats != null && (motivation > 0.0f || inspiration > 0.0f)
                ? "Game scrapped. Got back " + motivation.ToString("0") + " Motivation and " + inspiration.ToString("0") + " Inspiration."
                : "Game scrapped.");
        }

        private bool IsGameInProgress() => _gameStarted || !string.IsNullOrEmpty(CurrentTitle);

        private bool HasTitle => !string.IsNullOrEmpty(CurrentTitle);

        /// <summary>Home screen button. Starts a new game, or goes back to the one being made.</summary>
        public void OpenGameMaker()
        {
            Message("");

            if (!IsGameInProgress())
            {
                ResetGame();
                Show(Screen.Complexity);
                return;
            }

            // back to the first part that isn't finished
            foreach (WordKind kind in PartsOf(Complexity))
            {
                if (!Part(kind).IsSet || DevelopTime(kind) < Balance.DevelopSeconds)
                {
                    ShowPart(kind);
                    return;
                }
            }

            Show(HasTitle ? Screen.ShipIt : Screen.Title);
        }

        private void ShowPart(WordKind kind)
        {
            _part = kind;
            Show(Screen.Part);
        }

        // the complexity buttons, with the locked ones greyed out
        private void RefreshComplexity()
        {
            for (int i = 0; i < ComplexityButtons.Length; i++)
            {
                if (ComplexityButtons[i] == null) continue;

                int level = i + 1;
                bool unlocked = level <= UnlockedComplexity;
                SetInteractable(ComplexityButtons[i], unlocked);

                TMP_Text label = ComplexityButtons[i].GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = "Complexity " + level + (unlocked ? "" : "  <size=70%>(Locked)</size>");
            }
        }

        /// <summary>Highest complexity the player can make: the starting one, or higher if it's been bought.</summary>
        public int UnlockedComplexity
        {
            get
            {
                int level = Balance.StartingComplexity;
                foreach (GameDevUpgrade upgrade in Balance.Upgrades)
                {
                    if (upgrade != null && upgrade.Effect == UpgradeEffect.UnlockComplexity && Owns(upgrade)) level = Mathf.Max(level, Mathf.RoundToInt(upgrade.Value));
                }
                return Mathf.Clamp(level, 1, MaxComplexity);
            }
        }

        // how much faster than normal Develop (and Polish) fills, from the best speed upgrade bought. 1 is normal. develop times are
        // kept in normal seconds, so percents, overwork, EXP and saves all work as before, it just gets there sooner
        private float DevelopSpeed
        {
            get
            {
                float seconds = Balance.DevelopSeconds;
                foreach (GameDevUpgrade upgrade in Balance.Upgrades)
                {
                    if (upgrade != null && upgrade.Effect == UpgradeEffect.DevelopSeconds && upgrade.Value > 0.0f && Owns(upgrade)) seconds = Mathf.Min(seconds, upgrade.Value);
                }
                return Balance.DevelopSeconds / Mathf.Max(0.01f, seconds);
            }
        }

        /// <summary>What Inspiration costs are multiplied by, from the best Inspiration Cost upgrade bought. 1 is full cost.</summary>
        public float InspirationCostScale => CostScale(UpgradeEffect.InspirationCost);

        /// <summary>What Motivation costs are multiplied by, from the best Motivation Cost upgrade bought. 1 is full cost.</summary>
        public float MotivationCostScale => CostScale(UpgradeEffect.MotivationCost);

        private float CostScale(UpgradeEffect effect)
        {
            float scale = 1.0f;
            foreach (GameDevUpgrade upgrade in Balance.Upgrades)
            {
                if (upgrade != null && upgrade.Effect == effect && Owns(upgrade)) scale = Mathf.Min(scale, Mathf.Max(0.0f, upgrade.Value));
            }
            return scale;
        }

        /// <summary>Complexity screen button. Sets how complex the new game is and starts on its first part. The title comes last.</summary>
        public void PickComplexity(int level)
        {
            if (level > UnlockedComplexity)
            {
                Message("Complexity " + level + " is locked.");
                PlaytestLog.Blocked("Complexity " + level + " is locked");
                return;
            }

            Complexity = Mathf.Clamp(level, 1, MaxComplexity);
            _gameStarted = true;
            Message("");
            PlaytestLog.GameStarted("(no title yet)", Complexity);
            Save();
            ShowPart(PartOrder[0]);
        }

        /// <summary>Goes back to the home screen. The game being made is kept.</summary>
        public void GoHome()
        {
            Message("");
            Show(Screen.Home);
        }

        // -------------------------------------
        // Game Dev EXP

        private readonly int[] _developExpGiven = new int[PartOrder.Length];

        // each idea is worth ExpPerFullDevelop for every 100% it's developed, overwork included, rounded up. it comes in as
        // the bar fills, and only the difference is given, so going back to an idea never pays for it twice
        private void GiveDevelopExp(WordKind kind, float developTime)
        {
            int index = Array.IndexOf(PartOrder, kind);
            if (index < 0 || Balance.DevelopSeconds <= 0.0f) return;

            // the tiny allowance stops 100% coming out as 100.0001% and rounding up to an extra point
            int earned = Mathf.Max(0, Mathf.CeilToInt(developTime / Balance.DevelopSeconds * Balance.ExpPerFullDevelop - 0.0001f));
            int owed = earned - _developExpGiven[index];
            if (owed <= 0) return;

            _developExpGiven[index] = earned;
            GameDevExp += owed;
            RefreshExp();
        }

        private void RefreshExp()
        {
            if (ExpText != null) ExpText.text = string.Format(ExpFormat, GameDevExp.ToString("N0"));
            if (UpgradesExpText != null) UpgradesExpText.text = string.Format(ExpFormat, GameDevExp.ToString("N0"));
        }

        // -------------------------------------
        // Upgrades

        private int _upgradesPage;

        /// <summary>True while there's an upgrade not owned yet that can be bought now: enough EXP, and anything it needs owned.</summary>
        public bool CanAffordUpgrade()
        {
            if (Balance == null) return false;

            foreach (GameDevUpgrade upgrade in Balance.Upgrades)
            {
                if (upgrade != null && !Owns(upgrade) && GameDevExp >= upgrade.Cost && MissingRequirements(upgrade).Length == 0) return true;
            }
            return false;
        }

        // only checked while the home screen it's on is showing
        private void UpdateUpgradeBadge()
        {
            if (UpgradeBadge == null || !UpgradeBadge.transform.parent.gameObject.activeInHierarchy) return;

            bool show = CanAffordUpgrade();
            if (UpgradeBadge.activeSelf != show) UpgradeBadge.SetActive(show);
        }

        /// <summary>Home screen button. Lists the upgrades that can be bought with Game Dev EXP.</summary>
        public void OpenUpgrades()
        {
            Message("");
            _upgradesPage = 0;
            Show(Screen.Upgrades);
        }

        // the best multiplier owned of a kind that's better the bigger it is. 1 is normal
        private float Boost(UpgradeEffect effect)
        {
            float boost = 1.0f;
            foreach (GameDevUpgrade upgrade in Balance.Upgrades)
            {
                if (upgrade != null && upgrade.Effect == effect && Owns(upgrade)) boost = Mathf.Max(boost, upgrade.Value);
            }
            return boost;
        }

        // hands the player what the upgrades for their body are worth
        private void ApplyPlayerUpgrades()
        {
            PlayerStats stats = GetStats();
            if (stats == null || Balance == null) return;

            stats.PeeCapacity = PlayerStats.MaxValue * Boost(UpgradeEffect.PeeCapacity);
            stats.PoopCapacity = PlayerStats.MaxValue * Boost(UpgradeEffect.PoopCapacity);
            stats.EatSpeed = Boost(UpgradeEffect.EatSpeed);
            stats.DrinkSpeed = Boost(UpgradeEffect.DrinkSpeed);
            stats.Nourishment = Boost(UpgradeEffect.Nourishment);
        }

        public bool Owns(GameDevUpgrade upgrade) => upgrade != null && OwnedUpgrades.Contains(upgrade.Id);

        public GameDevUpgrade FindUpgrade(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (GameDevUpgrade upgrade in Balance.Upgrades)
            {
                if (upgrade != null && upgrade.Id == id) return upgrade;
            }
            return null;
        }

        // the upgrades that have to be bought before this one and haven't been yet, as "A" or "A and B". empty when none
        private string MissingRequirements(GameDevUpgrade upgrade)
        {
            List<string> missing = new List<string>();
            foreach (string id in new[] { upgrade.Requires, upgrade.AlsoRequires })
            {
                GameDevUpgrade needed = FindUpgrade(id);
                if (needed != null && needed != upgrade && !Owns(needed) && !missing.Contains(needed.Name)) missing.Add(needed.Name);
            }
            return string.Join(" and ", missing);
        }

        /// <summary>Upgrades screen row. Buys the upgrade at this index in Upgrades, if the player can.</summary>
        public void BuyUpgrade(int index)
        {
            if (index < 0 || index >= Balance.Upgrades.Count || Balance.Upgrades[index] == null) return;

            GameDevUpgrade upgrade = Balance.Upgrades[index];
            string needed = MissingRequirements(upgrade);

            if (Owns(upgrade)) Message("You already have " + upgrade.Name + ".");
            else if (needed.Length > 0)
            {
                PlaytestLog.Blocked(upgrade.Name + " needs " + needed + " first");
                Message("Get " + needed + " first.");
            }
            else if (GameDevExp < upgrade.Cost)
            {
                PlaytestLog.Blocked("Not enough EXP for " + upgrade.Name);
                Message("Not enough EXP. You need " + (upgrade.Cost - GameDevExp).ToString("N0") + " more. Develop games to earn it.");
            }
            else
            {
                PlaytestLog.Snapshot unbought = PlaytestLog.Now();
                GameDevExp -= upgrade.Cost;
                OwnedUpgrades.Add(upgrade.Id);
                ApplyPlayerUpgrades();
                Save();
                PlayAppSound(UpgradeBoughtSound, "Upgrade Bought Sound");
                Message("Got " + upgrade.Name + "!");
                PlaytestLog.Event("BOUGHT UPGRADE " + upgrade.Name, unbought);
                PlaytestLog.First("upgrade");
            }

            RefreshUpgrades();
        }

        private void RefreshUpgrades()
        {
            RefreshExp();

            int perPage = Mathf.Max(1, UpgradeRows.Length);
            int pages = Mathf.Max(1, Mathf.CeilToInt(Balance.Upgrades.Count / (float)perPage));
            _upgradesPage = Mathf.Clamp(_upgradesPage, 0, pages - 1);

            for (int i = 0; i < UpgradeRows.Length; i++)
            {
                if (UpgradeRows[i] == null) continue;

                int index = _upgradesPage * perPage + i;
                GameDevUpgrade upgrade = index < Balance.Upgrades.Count ? Balance.Upgrades[index] : null;
                UpgradeRows[i].gameObject.SetActive(upgrade != null);
                if (upgrade == null) continue;

                bool owned = Owns(upgrade);
                string needed = MissingRequirements(upgrade);
                SetInteractable(UpgradeRows[i], !owned);
                // darkened while it can't be bought. it can still be clicked, to be told why
                bool buyable = !owned && needed.Length == 0 && GameDevExp >= upgrade.Cost;
                if (!UpgradeRows[i].TryGetComponent(out CanvasGroup shade)) shade = UpgradeRows[i].gameObject.AddComponent<CanvasGroup>();
                shade.alpha = buyable ? 1.0f : UnbuyableShade;

                // name and price on top, what it does underneath
                string price;
                if (owned) price = "<color=#5FD35F>Owned</color>";
                else if (needed.Length > 0) price = "<color=#9AA0A6>Locked</color>";
                else price = (GameDevExp >= upgrade.Cost ? "<color=#7FC8FF>" : "<color=#E05050>") + upgrade.Cost.ToString("N0") + " EXP</color>";

                string about = Escape(upgrade.Description) + (needed.Length > 0 && !owned ? " Needs " + Escape(needed) + " first." : "");

                TMP_Text label = UpgradeRows[i].GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = "<b>" + Escape(upgrade.Name) + "</b><pos=76%>" + price + "\n<size=72%><color=#9AA0A6>" + about + "</color></size>";
            }

            bool paged = pages > 1;
            if (UpgradesPageText != null)
            {
                UpgradesPageText.gameObject.SetActive(paged);
                UpgradesPageText.text = "Page " + (_upgradesPage + 1) + " / " + pages;
            }
            if (UpgradesPrevButton != null) UpgradesPrevButton.gameObject.SetActive(paged);
            if (UpgradesNextButton != null) UpgradesNextButton.gameObject.SetActive(paged);
            SetInteractable(UpgradesPrevButton, _upgradesPage > 0);
            SetInteractable(UpgradesNextButton, _upgradesPage < pages - 1);
        }

        private void ResetGame()
        {
            Array.Clear(_developExpGiven, 0, _developExpGiven.Length);
            CurrentTitle = "";
            _gameStarted = false;
            Complexity = 1;
            PolishTime = 0.0f;
            SpentMotivation = 0.0f;
            SpentInspiration = 0.0f;
            if (TitleField != null) TitleField.Value = "";

            foreach (WordKind kind in PartOrder)
            {
                Part(kind) = new PickedWord();
                DevelopTime(kind) = 0.0f;

                PartScreen screen = ScreenFor(kind);
                if (screen.Field != null) screen.Field.Value = "";
                if (screen.SecondField != null) screen.SecondField.Value = "";
            }
        }

        // -------------------------------------
        // Steps

        public void SubmitTitle()
        {
            string title = Clean(TitleField != null ? TitleField.Value : "");

            if (title.Length == 0) { Message(Fill(TitleEmptyHint)); return; }

            if (IsTitleUsed(title))
            {
                Message(Fill(TitleUsedHint, title));
                return;
            }

            CurrentTitle = title;
            UsedTitles.Add(title);
            if (Reviews != null) Reviews.KeepPlayerWord(PlayerWordSource.GameTitle, title);
            Save();
            Message("");
            PlaytestLog.Event("Titled the game \"" + title + "\"");
            Show(Screen.ShipIt);
        }

        // kept for anything still calling them from a button event
        public void LockMechanic() => LockPart(WordKind.CoreMechanic);
        public void LockSubject() => LockPart(WordKind.CoreSubject);
        public void SubmitMechanic() => SubmitPart(WordKind.CoreMechanic);
        public void SubmitSubject() => SubmitPart(WordKind.CoreSubject);

        /// <summary>Lock button. Checks what's typed, then locks the part in and rolls (or reuses) its quality.</summary>
        public void LockPart(WordKind kind) => LockPart(kind, false);

        // reuseConfirmed: the used idea warning was already answered with Lock It In
        private void LockPart(WordKind kind, bool reuseConfirmed)
        {
            if (Part(kind).IsSet) return;

            PartScreen screen = ScreenFor(kind);
            string first = Clean(screen.Field != null ? screen.Field.Value : "");
            string second = Clean(screen.SecondField != null ? screen.SecondField.Value : "");

            if (!CheckPart(kind, first, ref second)) return;

            CreatedWord used = FindCreated(first, kind);
            if (used != null && !reuseConfirmed && ReuseWarningPanel != null)
            {
                OpenReuseWarning(kind, used);
                return;
            }

            PlaytestLog.Snapshot unlocked = PlaytestLog.Now();
            Part(kind) = PickWord(first, second, kind);
            SpendLockInInspiration(Part(kind));
            PlaytestLog.Event("Locked in " + PartName(kind) + ": \"" + BothForms(Part(kind).Word, Part(kind).AltForm) + "\", quality " +
                              GetTier(Part(kind)).Name + (Part(kind).Reused ? " (reused idea)" : ""), unlocked);
            if (screen.Field != null) screen.Field.Value = Part(kind).Word;
            if (screen.SecondField != null) screen.SecondField.Value = Part(kind).AltForm;
            Save();
        }

        // a message from the Error Messages section, with {0} and {1} filled in
        private static string Fill(string hint, string first = "", string second = "")
        {
            return (hint ?? "").Replace("{0}", first).Replace("{1}", second);
        }

        // what has to be typed for each part. false (with a message) if it isn't right yet
        private bool CheckPart(WordKind kind, string first, ref string second)
        {
            switch (kind)
            {
                case WordKind.CoreMechanic:
                    if (first.Length == 0) { Message(Fill(VerbEmptyHint)); return false; }
                    if (second.Length == 0) { Message(Fill(GerundEmptyHint, first)); return false; }
                    if (Balance.GerundMustEndInIng && !second.EndsWith("ing", StringComparison.OrdinalIgnoreCase)) { Message(Fill(GerundNotIngHint, first, second)); return false; }
                    if (Balance.GerundMustMatchVerb && !IsGerundOf(first, second)) { Message(Fill(GerundMismatchHint, first, second)); return false; }
                    return true;

                case WordKind.CoreSubject:
                    if (first.Length == 0) { Message(Fill(NounEmptyHint)); return false; }
                    if (second.Length == 0) { Message(Fill(PluralEmptyHint, first)); return false; }
                    return true;

                case WordKind.Location:
                    if (first.Length == 0) { Message(Fill(LocationEmptyHint)); return false; }
                    second = "";
                    return true;

                case WordKind.MainCharacter:
                    if (first.Length == 0) { Message(Fill(CharacterEmptyHint)); return false; }
                    string pronoun = ParsePronoun(second);
                    if (pronoun == null) { Message(Fill(PronounHint, first)); return false; }
                    second = pronoun;
                    return true;

                case WordKind.CoreStyle:
                    if (first.Length == 0) { Message(Fill(StyleEmptyHint)); return false; }
                    second = "";
                    return true;

                default:
                    if (first.Length == 0) { Message(Fill(GoalEmptyHint)); return false; }
                    second = "";
                    return true;
            }
        }

        /// <summary>Next button. Moves on to the next part, or to Ship It after the last one.</summary>
        public void SubmitPart(WordKind kind)
        {
            if (!Part(kind).IsSet) { Message("Lock in the " + PartName(kind).ToLowerInvariant() + " first."); return; }
            if (DevelopTime(kind) < Balance.DevelopSeconds) { Message("Finish developing it first."); return; }

            Message("");
            List<WordKind> parts = PartsOf(Complexity);
            int index = parts.IndexOf(kind);

            if (index >= 0 && index < parts.Count - 1) ShowPart(parts[index + 1]);
            else Show(HasTitle ? Screen.ShipIt : Screen.Title);   // the title is the last step before Polish
        }

        /// <summary>
        /// True if gerund is the -ing form of verb, allowing the usual spelling changes: fight -> fighting, make -> making,
        /// run -> running, die -> dying, panic -> panicking. For phrases like "fight back", only the first word changes.
        /// </summary>
        public static bool IsGerundOf(string verb, string gerund)
        {
            string[] verbWords = (verb ?? "").Trim().ToLowerInvariant().Split(' ');
            string[] gerundWords = (gerund ?? "").Trim().ToLowerInvariant().Split(' ');
            if (verbWords.Length != gerundWords.Length) return false;

            for (int i = 1; i < verbWords.Length; i++)
            {
                if (verbWords[i] != gerundWords[i]) return false;
            }

            string v = verbWords[0];
            string g = gerundWords[0];
            if (v.Length == 0 || !g.EndsWith("ing")) return false;

            string stem = g.Substring(0, g.Length - 3);

            if (stem == v) return true;                                                            // fight -> fighting, see -> seeing
            if (v.EndsWith("e") && stem == v.Substring(0, v.Length - 1)) return true;              // make -> making
            if (stem == v + v[v.Length - 1]) return true;                                          // run -> running
            if (v.EndsWith("ie") && stem == v.Substring(0, v.Length - 2) + "y") return true;       // die -> dying
            if (v.EndsWith("c") && stem == v + "k") return true;                                   // panic -> panicking

            return false;
        }

        /// <summary>Ship It! button. Works out the score and pay, files the game in the library and shows its review.</summary>
        public void Ship()
        {
            foreach (WordKind kind in PartsOf(Complexity))
            {
                if (!Part(kind).IsSet) { Message("The game isn't finished yet."); return; }
            }

            if (!HasTitle) { Message(Fill(TitleEmptyHint)); return; }
            if (PolishTime < Balance.PolishSeconds) { Message("Finish polishing first."); return; }

            float score = GetOverallScore();
            float pay = GetPay(score);

            List<string> picks = new List<string>();
            string sentence = WriteReviewSentence(score, out string template, picks);

            // the debug lines are worked out from the game being made, so build them before it's cleared
            string debug = "";
            if (DebugMode)
            {
                debug = "\n\n<size=65%><b>DEBUG</b>\n" + WordsDebug() + "\n" + StripTags(OverworksDebug()) + "\n" + ScoreDebug() + "\n" +
                        "Review template: " + Escape(template) + "\n" +
                        "Random words: " + (picks.Count > 0 ? Escape(string.Join(", ", picks)) : "none") + "</size>";
                Debug.Log("[GameDevApp] Shipped '" + CurrentTitle + "'\n" + StripTags(WordsDebug() + "\n" + OverworksDebug() + "\n" + ScoreDebug()), this);
            }

            FinishedGame game = new FinishedGame
            {
                Title = CurrentTitle, Complexity = Complexity, Mechanic = Mechanic, Subject = Subject,
                Score = score, Pay = pay, Rating = RatingFor(score), Review = sentence,
            };

            if (Complexity >= 2) { game.Location = Location; game.Character = Character; }
            if (Complexity >= 3) { game.Style = Style; game.Goal = Goal; }
            Games.Add(game);

            // the review shows every part's quality, so the Ideas list can too from now on
            foreach (WordKind kind in PartsOf(Complexity)) Reveal(Part(kind), kind);

            // the game is done. clear it now so it can't be shipped twice. it's paid for as the review opens, and the
            // review stays up until it's accepted
            PlayerStats stats = GetStats();
            PlaytestLog.Snapshot unpaid = PlaytestLog.Now();
            if (stats != null) stats.AddMoney(pay);
            _pendingPay = pay;
            _pendingPayPaid = true;
            ResetGame();
            Save();

            Message("");
            PlaytestLog.GameShipped(game.Title, "complexity " + game.Complexity + ", score " + (score * 100.0f).ToString("0") + "%, " +
                                    game.Rating + " review, paid $" + pay.ToString("0"), unpaid);
            ShowReview(game, false, debug);
        }

        /// <summary>
        /// Accept on a new review closes it (the game was paid for as it opened). Back on an old one goes back to the library.
        /// </summary>
        public void Accept()
        {
            if (_viewingOld)
            {
                Show(Screen.Library);
                return;
            }

            // a review left open in a save from before the pay moved still owes its pay
            if (!_pendingPayPaid && _pendingPay > 0.0f)
            {
                PlayerStats stats = GetStats();
                if (stats != null) stats.AddMoney(_pendingPay);
            }

            Message("Paid $" + _pendingPay.ToString("N0") + ".");
            _pendingPay = 0.0f;
            _pendingPayPaid = false;
            Save();

            ResetGame();
            Show(Screen.Home);
        }

        private void ShowReview(FinishedGame game, bool old, string extra = "")
        {
            _shownGame = game;
            _viewingOld = old;

            if (ScoreText != null)
            {
                ScoreText.text = string.Format(ScoreFormat, Mathf.RoundToInt(game.Score * 100.0f), RatingColored(game.Rating), Mathf.Max(1, game.Complexity));
                ScoreText.color = RatingColor(game.Rating);
            }

            if (ReviewText != null)
            {
                // the debug lines make the review long, so let the text shrink to fit
                if (DebugMode && !ReviewText.enableAutoSizing)
                {
                    ReviewText.fontSizeMax = ReviewText.fontSize;
                    ReviewText.fontSizeMin = 8.0f;
                    ReviewText.enableAutoSizing = true;
                }

                // without a score text or rows, everything goes in the review as before
                ReviewText.text = (ScoreText == null || BreakdownRowTemplate == null ? ReviewBody(game) : game.Review) + extra;
            }

            BuildBreakdownRows(game);

            if (PayText != null) PayText.text = (old ? "Earned $" : "You earned $") + game.Pay.ToString("N0");
            if (AcceptLabel != null) AcceptLabel.text = old ? "Back" : "Accept";

            Show(Screen.Review);

            if (_reveal != null) StopCoroutine(_reveal);
            _reveal = null;

            // coroutines can't run on a switched off object, so then it just shows
            if ((!old || AnimateOldReviews) && isActiveAndEnabled) _reveal = StartCoroutine(RevealReview(game));
            else ShowWholeReview();
        }

        // ---------- review reveal ----------

        private Coroutine _reveal;
        private readonly List<RectTransform> _breakdownRows = new List<RectTransform>();
        private int _shownRows;
        private Vector2 _reviewTextHome;
        private bool _reviewTextHomeSet;

        // one row per part of the game: a circle in the quality's color, and the part's line
        private void BuildBreakdownRows(FinishedGame game)
        {
            _shownRows = 0;
            if (BreakdownRowTemplate == null) return;

            BreakdownRowTemplate.gameObject.SetActive(false);

            foreach (WordKind kind in PartsOf(Mathf.Max(1, game.Complexity)))
            {
                PickedWord word = PartOf(game, kind);
                if (word == null || !word.IsSet) continue;

                if (_shownRows >= _breakdownRows.Count)
                {
                    RectTransform copy = Instantiate(BreakdownRowTemplate, BreakdownRowTemplate.parent);
                    copy.name = "BreakdownRow " + (_breakdownRows.Count + 1);
                    _breakdownRows.Add(copy);
                }

                RectTransform row = _breakdownRows[_shownRows];
                row.anchoredPosition = BreakdownRowTemplate.anchoredPosition + Vector2.down * (BreakdownRowSpacing * _shownRows);
                row.localScale = Vector3.one;

                QualityTier tier = GetTier(word);
                Transform icon = row.Find("Icon");
                if (icon != null && icon.TryGetComponent(out Image image)) image.color = tier.Color;

                TMP_Text text = row.GetComponentInChildren<TMP_Text>(true);
                if (text != null)
                {
                    text.text = PartName(kind) + ": " + Colored(word, BothForms(word.Word, word.AltForm)) +
                                " - <color=#" + ColorUtility.ToHtmlStringRGB(tier.Color) + ">" + tier.Name + "</color>" +
                                (word.Reused ? " (reused)" : "");
                }

                _shownRows++;
            }

            for (int i = 0; i < _breakdownRows.Count; i++) _breakdownRows[i].gameObject.SetActive(false);
        }

        private void ShowWholeReview()
        {
            SetReviewVisible(ScoreText, true);
            if (ReviewText != null) { ReviewText.alpha = 1.0f; PlaceReviewText(0.0f); }
            for (int i = 0; i < _breakdownRows.Count; i++) _breakdownRows[i].gameObject.SetActive(i < _shownRows);
            SetReviewVisible(PayText, true);
            if (AcceptButton != null) { AcceptButton.gameObject.SetActive(true); AcceptButton.transform.localScale = Vector3.one; }
        }

        private System.Collections.IEnumerator RevealReview(FinishedGame game)
        {
            // everything but the score starts hidden
            if (ReviewText != null) ReviewText.alpha = 0.0f;
            SetReviewVisible(PayText, false);
            if (AcceptButton != null) AcceptButton.gameObject.SetActive(false);

            // the score, straight away
            SetReviewVisible(ScoreText, true);
            if (ScoreText != null) Pop(ScoreText.transform, ScorePopScale);
            PlayAppSound(game.Rating == "Good" ? ScoreGoodSound : game.Rating == "Bad" ? ScoreBadSound : ScoreAverageSound, "Score " + game.Rating + " Sound");

            if (ReviewDelay > 0.0f) yield return new WaitForSeconds(ReviewDelay);

            // the review fades and slides up into place
            PlayAppSound(ReviewRevealSound, "Review Reveal Sound");
            if (ReviewText != null)
            {
                for (float t = 0.0f; t < ReviewFadeTime; t += Time.deltaTime)
                {
                    float k = Mathf.SmoothStep(0.0f, 1.0f, t / ReviewFadeTime);
                    ReviewText.alpha = k;
                    PlaceReviewText(1.0f - k);
                    yield return null;
                }

                ReviewText.alpha = 1.0f;
                PlaceReviewText(0.0f);
            }

            // each part of the game, one by one
            for (int i = 0; i < _shownRows; i++)
            {
                if (RowInterval > 0.0f) yield return new WaitForSeconds(RowInterval);
                _breakdownRows[i].gameObject.SetActive(true);
                Pop(_breakdownRows[i], PopScale);
                PlayAppSound(PartRevealSound, "Part Reveal Sound");
            }

            if (PayDelay > 0.0f) yield return new WaitForSeconds(PayDelay);
            SetReviewVisible(PayText, true);
            if (PayText != null) Pop(PayText.transform, PopScale);
            PlayAppSound(PayRevealSound, "Pay Reveal Sound");

            if (AcceptDelay > 0.0f) yield return new WaitForSeconds(AcceptDelay);
            if (AcceptButton != null)
            {
                AcceptButton.gameObject.SetActive(true);
                Pop(AcceptButton.transform, PopScale);
            }
            PlayAppSound(AcceptRevealSound, "Accept Reveal Sound");

            _reveal = null;
        }

        private static void SetReviewVisible(Component part, bool visible)
        {
            if (part == null) return;
            part.gameObject.SetActive(visible);
            part.transform.localScale = Vector3.one;
        }

        // 0 is in place, 1 is a little below where it belongs
        private void PlaceReviewText(float lowered)
        {
            RectTransform rect = ReviewText.rectTransform;
            if (!_reviewTextHomeSet) { _reviewTextHome = rect.anchoredPosition; _reviewTextHomeSet = true; }
            rect.anchoredPosition = _reviewTextHome + Vector2.down * (12.0f * lowered);
        }

        /// <summary>Starts something big and shrinks it back to its normal size.</summary>
        private void Pop(Transform target, float startScale)
        {
            if (target != null && isActiveAndEnabled) StartCoroutine(PopRoutine(target, startScale));
        }

        private System.Collections.IEnumerator PopRoutine(Transform target, float startScale)
        {
            for (float t = 0.0f; t < PopTime; t += Time.deltaTime)
            {
                if (target == null) yield break;
                float k = 1.0f - t / PopTime;
                target.localScale = Vector3.one * (1.0f + (startScale - 1.0f) * k * k);
                yield return null;
            }

            if (target != null) target.localScale = Vector3.one;
        }

        private void PlayAppSound(SoundEvent sound, string label)
        {
            if (Terminal != null) Terminal.PlaySound(sound, label);
            else SoundManager.Play(null, sound, this, label);
        }

        private void Reveal(PickedWord word, WordKind kind)
        {
            CreatedWord created = FindCreated(word.Word, kind);
            if (created != null) created.Revealed = true;
        }

        private CreatedWord FindCreated(string word, WordKind kind)
        {
            return CreatedWords.Find(w => w.Kind == kind && string.Equals(w.Word, word, StringComparison.OrdinalIgnoreCase));
        }

        private bool IsTitleUsed(string title)
        {
            return UsedTitles.Exists(t => string.Equals(t, title, StringComparison.OrdinalIgnoreCase));
        }

        private string RatingFor(float score) => score >= Balance.GoodReviewScore ? "Good" : score < Balance.BadReviewScore ? "Bad" : "Average";

        /// <summary>How much pay is multiplied by for a game of this complexity.</summary>
        public float PayMultiplier(int complexity)
        {
            int index = Mathf.Clamp(complexity, 1, MaxComplexity) - 1;
            return Balance.PayMultipliers != null && index < Balance.PayMultipliers.Length ? Mathf.Max(0.0f, Balance.PayMultipliers[index]) : 1.0f;
        }

        /// <summary>Dollars for the game being made at this score, after its complexity's multiplier.</summary>
        public float GetPay(float score) => Mathf.Max(0.0f, Mathf.Round(Balance.PayByScore.Evaluate(score) * PayMultiplier(Complexity)));

        private static string RatingColored(string rating)
        {
            return "<color=#" + ColorUtility.ToHtmlStringRGB(RatingColor(rating)) + ">" + rating + "</color>";
        }

        private static Color RatingColor(string rating)
        {
            return rating == "Good" ? new Color32(0x5F, 0xD3, 0x5F, 0xFF) : rating == "Bad" ? new Color32(0xE0, 0x50, 0x50, 0xFF) : new Color32(0xE0, 0xC0, 0x40, 0xFF);
        }

        // -------------------------------------
        // Ideas and Reviews screens

        /// <summary>Home screen button. Lists every core mechanic and core subject made so far.</summary>
        public void OpenIdeas()
        {
            Message("");
            _ideasPage = 0;
            Show(Screen.Ideas);
        }

        /// <summary>Home screen button. Lists every game shipped, oldest first.</summary>
        public void OpenLibrary()
        {
            Message("");
            _libraryPage = 0;
            Show(Screen.Library);
        }

        private void RefreshIdeas()
        {
            int perPage = IdeasPerPage > 0 ? IdeasPerPage : FittingIdeasPerPage();
            int pages = Mathf.Max(1, Mathf.CeilToInt(CreatedWords.Count / (float)perPage));
            List<int> entryStarts = new List<int>();
            _ideasPage = Mathf.Clamp(_ideasPage, 0, pages - 1);

            if (IdeasListText != null)
            {
                string text;

                if (CreatedWords.Count == 0)
                {
                    text = "You haven't made any ideas yet. Lock one in while making a game.";
                }
                else
                {
                    text = "";
                    entryStarts.Clear();

                    // two lines each: the idea, then its type and its quality if reused, smaller underneath
                    for (int i = _ideasPage * perPage; i < Mathf.Min(CreatedWords.Count, (_ideasPage + 1) * perPage); i++)
                    {
                        CreatedWord word = CreatedWords[i];
                        entryStarts.Add(text.Length);
                        text += Escape(Shorten(BothForms(word.Word, word.AltForm), 50)) + "\n" +
                                "<size=80%><color=#9AA0A6>" + KindShortName(word.Kind) + "</color>  " + QualityText(word) + "</size>\n";
                    }
                }

                IdeasListText.text = text;
                StripeEntries(IdeasListText, entryStarts, text.Length);
            }

            if (IdeasPageText != null) IdeasPageText.text = "Page " + (_ideasPage + 1) + " / " + pages;
            SetInteractable(IdeasPrevButton, _ideasPage > 0);
            SetInteractable(IdeasNextButton, _ideasPage < pages - 1);
        }

        // how many two line ideas fit down the list at its biggest font size
        private int FittingIdeasPerPage()
        {
            TMP_Text list = IdeasListText;
            if (list == null) return 8;

            Vector4 margin = list.margin;
            Rect area = list.rectTransform.rect;
            float room = area.height - margin.y - margin.w;

            const string sample = "Sample idea / ideas\n<size=80%>Verb  ???</size>\n";
            bool autoSize = list.enableAutoSizing;
            float size = list.fontSize;
            list.enableAutoSizing = false;
            list.fontSize = autoSize ? list.fontSizeMax : size;
            float one = list.GetPreferredValues(sample, area.width - margin.x - margin.z, 0.0f).y;
            float two = list.GetPreferredValues(sample + sample, area.width - margin.x - margin.z, 0.0f).y;
            list.fontSize = size;
            list.enableAutoSizing = autoSize;

            // the second entry's height includes the gap between entries, which the first one's doesn't
            float each = Mathf.Max(1.0f, two - one);
            return Mathf.Max(1, Mathf.FloorToInt((room - one) / each) + 1);
        }

        // what the word would be if used in the next game. hidden until a review has shown it
        private string QualityText(CreatedWord word)
        {
            return ReuseQualityText(word) + " <size=75%><color=#9AA0A6>used " + word.TimesUsed + "x</color></size>";
        }

        private string ReuseQualityText(CreatedWord word)
        {
            int next = Mathf.Min(Balance.QualityTiers.Length - 1, word.QualityIndex + Balance.ReuseQualityDrop * word.TimesUsed);
            if (!word.Revealed) return "???" + (DebugMode ? " <size=75%>(" + TierColored(next) + ")</size>" : "");
            return TierColored(next);
        }

        private void RefreshLibrary()
        {
            int perPage = Mathf.Max(1, LibraryRows.Length);
            int pages = Mathf.Max(1, Mathf.CeilToInt(Games.Count / (float)perPage));
            _libraryPage = Mathf.Clamp(_libraryPage, 0, pages - 1);

            for (int i = 0; i < LibraryRows.Length; i++)
            {
                if (LibraryRows[i] == null) continue;

                int index = _libraryPage * perPage + i;
                bool used = index < Games.Count;
                LibraryRows[i].gameObject.SetActive(used);
                if (!used) continue;

                FinishedGame game = Games[index];
                TMP_Text label = LibraryRows[i].GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.text = (index + 1) + ". " + Escape(Shorten(game.Title, 24)) + " <size=70%><color=#9AA0A6>C" + Mathf.Max(1, game.Complexity) + "</color></size>" +
                                 "<pos=68%>" + RatingColored(game.Rating) + "<pos=86%>$" + game.Pay.ToString("N0");
                }
            }

            if (LibraryEmptyText != null) LibraryEmptyText.gameObject.SetActive(Games.Count == 0);
            if (LibraryPageText != null) LibraryPageText.text = "Page " + (_libraryPage + 1) + " / " + pages;
            SetInteractable(LibraryPrevButton, _libraryPage > 0);
            SetInteractable(LibraryNextButton, _libraryPage < pages - 1);
        }

        /// <summary>Shows the review of the game at index in the library (0 is the first game made).</summary>
        public void OpenOldReview(int index)
        {
            if (index < 0 || index >= Games.Count) return;

            Message("");
            ShowReview(Games[index], true);
        }

        // -------------------------------------
        // Random buttons

        /// <summary>Fills the title box with a random title from the Review Database that hasn't been used before.</summary>
        public void RandomizeTitle()
        {
            PlaytestLog.Count("Used a Random button");
            if (Reviews == null || Reviews.GameTitles.Count == 0) { Message("There are no random titles in the Review Database."); return; }

            string current = TitleField != null ? Clean(TitleField.Value) : "";

            // titles are random, so keep trying until one comes up that's new
            for (int attempt = 0; attempt < 100; attempt++)
            {
                string title = Clean(Reviews.WriteTitle(TitleGameWord, TitleGameWordChance));
                if (title.Length == 0 || IsTitleUsed(title) || string.Equals(title, current, StringComparison.OrdinalIgnoreCase)) continue;

                if (TitleField != null) TitleField.Value = title;
                Message("");
                return;
            }

            Message("Couldn't come up with a new title. Add more to the Review Database.");
        }

        // the game's own word for a *Game ...* token, plain (no pitch colours). empty if the game doesn't have that word
        private string TitleGameWord(string key)
        {
            WordKind kind;
            bool main = true;

            switch (key)
            {
                case "game verb": kind = WordKind.CoreMechanic; break;
                case "game gerund": kind = WordKind.CoreMechanic; main = false; break;
                case "game noun": kind = WordKind.CoreSubject; break;
                case "game plural noun": kind = WordKind.CoreSubject; main = false; break;
                case "game location": kind = WordKind.Location; break;
                case "game character": kind = WordKind.MainCharacter; break;
                case "game style": kind = WordKind.CoreStyle; break;
                case "game goal": kind = WordKind.MainGoal; break;
                case "the game location": return WithThe(TitleGameWord("game location"));
                case "the game character": return WithThe(TitleGameWord("game character"));
                default: return "";
            }

            if (!PartsOf(Complexity).Contains(kind) || !Part(kind).IsSet) return "";
            return Clean(PitchText(kind, main));
        }

        public void RandomizeMechanic() => RandomizePart(WordKind.CoreMechanic);
        public void RandomizeSubject() => RandomizePart(WordKind.CoreSubject);

        /// <summary>Random button. Fills the part's boxes with something from the Review Database the player hasn't made before.</summary>
        public void RandomizePart(WordKind kind)
        {
            PlaytestLog.Count("Used a Random button");
            PartScreen screen = ScreenFor(kind);
            List<string[]> options = Reviews != null ? Reviews.RandomOptions(kind) : new List<string[]>();
            RandomizePair(options, kind, screen.Field, screen.SecondField, PartName(kind).ToLowerInvariant() + "s");
        }

        // fills the boxes with a random option the player hasn't made before. it isn't locked in, so it can still be changed
        private void RandomizePair(List<string[]> options, WordKind kind, ComputerTextField first, ComputerTextField second, string what)
        {
            string current = first != null ? Clean(first.Value) : "";
            List<string[]> fresh = new List<string[]>();
            bool anyNew = false;

            foreach (string[] pair in options)
            {
                if (FindCreated(pair[0], kind) != null) continue;
                anyNew = true;

                // don't pick the one already in the box, so pressing it again always changes something
                if (string.Equals(pair[0], current, StringComparison.OrdinalIgnoreCase)) continue;
                fresh.Add(pair);
            }

            if (fresh.Count == 0)
            {
                Message(anyNew ? "That's the only new one left." : "You've made all the random " + what + " already. Add more to the Review Database.");
                return;
            }

            string[] picked = fresh[UnityEngine.Random.Range(0, fresh.Count)];
            if (first != null) first.Value = picked[0];
            if (second != null) second.Value = picked[1];
            Message("");
        }

        // -------------------------------------
        // Save file

        private const string SaveKey = "gamedev";

        /// <summary>Saves the records and the game being made (with everything else in the save file).</summary>
        public void Save() => SaveGame.RequestSave();

        // asked for at every save, so Develop and Polish progress is kept too
        private GameDevSaveData Capture() => new GameDevSaveData
        {
            UsedTitles = UsedTitles, CreatedWords = CreatedWords, Games = Games, SeenReviews = SeenReviews, Upgrades = OwnedUpgrades,
            CurrentTitle = CurrentTitle, GameStarted = IsGameInProgress(), Complexity = Complexity, Mechanic = Mechanic, Subject = Subject,
            Location = Location, Character = Character, Style = Style, Goal = Goal,
            MechanicDevelopTime = MechanicDevelopTime, SubjectDevelopTime = SubjectDevelopTime,
            LocationDevelopTime = LocationDevelopTime, CharacterDevelopTime = CharacterDevelopTime,
            StyleDevelopTime = StyleDevelopTime, GoalDevelopTime = GoalDevelopTime, PolishTime = PolishTime,
            PendingPay = _pendingPay, PendingPayPaid = _pendingPayPaid,
            SpentMotivation = SpentMotivation, SpentInspiration = SpentInspiration,
            GameDevExp = GameDevExp, DevelopExpGiven = (int[])_developExpGiven.Clone(),
        };

        private void Load()
        {
            SaveGame.Register(SaveKey, Capture);

            GameDevSaveData data = SaveGame.Read<GameDevSaveData>(SaveKey);
            if (data == null) return;

            UsedTitles = data.UsedTitles ?? new List<string>();
            CreatedWords = data.CreatedWords ?? new List<CreatedWord>();
            Games = data.Games ?? new List<FinishedGame>();
            SeenReviews = data.SeenReviews ?? new List<string>();
            OwnedUpgrades = data.Upgrades ?? new List<string>();

            CurrentTitle = data.CurrentTitle ?? "";
            _gameStarted = data.GameStarted || !string.IsNullOrEmpty(CurrentTitle);   // older saves started with the title
            Complexity = Mathf.Clamp(data.Complexity, 1, MaxComplexity);
            Mechanic = data.Mechanic ?? new PickedWord();
            Subject = data.Subject ?? new PickedWord();
            Location = data.Location ?? new PickedWord();
            Character = data.Character ?? new PickedWord();
            Style = data.Style ?? new PickedWord();
            Goal = data.Goal ?? new PickedWord();
            MechanicDevelopTime = data.MechanicDevelopTime;
            SubjectDevelopTime = data.SubjectDevelopTime;
            LocationDevelopTime = data.LocationDevelopTime;
            CharacterDevelopTime = data.CharacterDevelopTime;
            StyleDevelopTime = data.StyleDevelopTime;
            GoalDevelopTime = data.GoalDevelopTime;
            PolishTime = data.PolishTime;
            _pendingPay = data.PendingPay;
            _pendingPayPaid = data.PendingPayPaid;
            SpentMotivation = data.SpentMotivation;
            SpentInspiration = data.SpentInspiration;
            GameDevExp = data.GameDevExp;
            if (data.DevelopExpGiven != null)
            {
                for (int i = 0; i < _developExpGiven.Length && i < data.DevelopExpGiven.Length; i++) _developExpGiven[i] = data.DevelopExpGiven[i];
            }

            // put the game being made back in its boxes
            if (TitleField != null) TitleField.Value = CurrentTitle;

            foreach (WordKind kind in PartOrder)
            {
                PartScreen screen = ScreenFor(kind);
                if (screen.Field != null) screen.Field.Value = Part(kind).Word;
                if (screen.SecondField != null) screen.SecondField.Value = Part(kind).AltForm;
            }

            if (DebugMode) Debug.Log("[GameDevApp] Loaded " + Games.Count + " games and " + CreatedWords.Count + " ideas from " + SaveGame.FilePath, this);
        }

        // -------------------------------------
        // Words and quality

        // locks a word pair into the game. a verb or noun typed before is reused at a lower quality, otherwise a new quality is rolled
        private PickedWord PickWord(string word, string altForm, WordKind kind)
        {
            CreatedWord existing = CreatedWords.Find(w => w.Kind == kind && string.Equals(w.Word, word, StringComparison.OrdinalIgnoreCase));

            PickedWord picked;

            if (existing != null)
            {
                int index = Mathf.Min(Balance.QualityTiers.Length - 1, existing.QualityIndex + Balance.ReuseQualityDrop * existing.TimesUsed);
                picked = new PickedWord
                {
                    Word = existing.Word, AltForm = altForm, QualityIndex = index, Reused = true,
                    BaseQualityIndex = existing.QualityIndex, TimesUsedBefore = existing.TimesUsed,
                    InspirationAtRoll = existing.InspirationAtRoll, ChancePercents = existing.ChancePercents,
                };
                existing.TimesUsed++;
                Message("You've used '" + existing.Word + "' before. Reusing it won't be as good.");
            }
            else
            {
                int rolled = RollQuality(out float inspiration, out float[] percents);
                CreatedWords.Add(new CreatedWord
                {
                    Word = word, AltForm = altForm, Kind = kind, QualityIndex = rolled, TimesUsed = 1,
                    InspirationAtRoll = inspiration, ChancePercents = percents,
                });
                picked = new PickedWord
                {
                    Word = word, AltForm = altForm, QualityIndex = rolled, BaseQualityIndex = rolled,
                    InspirationAtRoll = inspiration, ChancePercents = percents,
                };
                Message("'" + BothForms(word, altForm) + "' locked in.");
            }

            KeepIdea(kind, word, altForm);
            if (DebugMode) Debug.Log("[GameDevApp] Locked " + kind + ": " + StripTags(WordDebug(picked)), this);
            return picked;
        }

        // every idea locked in is kept in the player's words, filed under the banks the Review Database says, for reviews,
        // titles and letters to use
        private void KeepIdea(WordKind kind, string word, string altForm)
        {
            if (Reviews == null) return;

            switch (kind)
            {
                case WordKind.CoreMechanic:
                    Reviews.KeepPlayerWord(PlayerWordSource.MechanicVerb, word);
                    Reviews.KeepPlayerWord(PlayerWordSource.MechanicGerund, altForm);
                    break;
                case WordKind.CoreSubject:
                    Reviews.KeepPlayerWord(PlayerWordSource.Subject, word);
                    Reviews.KeepPlayerWord(PlayerWordSource.SubjectPlural, altForm);
                    break;
                case WordKind.Location: Reviews.KeepPlayerWord(PlayerWordSource.Location, word); break;
                // kept with its pronoun, like a Person bank entry, so *they* in a review matches them
                case WordKind.MainCharacter:
                    // "a store clerk" is kept as "store clerk", since reviews write "my *Person*" or add their own a / an
                    string character = word.Trim();
                    foreach (string article in new[] { "a ", "an ", "the " })
                    {
                        if (character.StartsWith(article, StringComparison.OrdinalIgnoreCase) && character.Length > article.Length) { character = character.Substring(article.Length).Trim(); break; }
                    }
                    Reviews.KeepPlayerWord(PlayerWordSource.Character, string.IsNullOrWhiteSpace(altForm) ? character : character + " (" + altForm.Trim() + ")");
                    break;
                case WordKind.CoreStyle: Reviews.KeepPlayerWord(PlayerWordSource.Style, word); break;
                case WordKind.MainGoal: Reviews.KeepPlayerWord(PlayerWordSource.Goal, word); break;
            }
        }

        /// <summary>Rolls a quality index (0 is best) using the player's current Inspiration.</summary>
        public int RollQuality() => RollQuality(out _, out _);

        /// <summary>The player's Inspiration from 0 to 100 (100 if there is no player).</summary>
        public float CurrentInspiration()
        {
            PlayerStats stats = GetStats();
            return stats != null ? stats.Inspiration : PlayerStats.MaxValue;
        }

        /// <summary>How far Inspiration moves the chances from the 'No Inspiration' column (0) to the 'Full' column (1).</summary>
        public float GetBlend(float inspiration) => Mathf.Clamp01(Balance.InspirationCurve.Evaluate(Mathf.Clamp01(inspiration / PlayerStats.MaxValue)));

        /// <summary>The % chance of each quality tier, best first, at the given Inspiration (0-100).</summary>
        public float[] GetChancePercents(float inspiration)
        {
            float blend = GetBlend(inspiration);
            float[] percents = new float[Balance.QualityTiers.Length];
            float total = 0.0f;
            for (int i = 0; i < Balance.QualityTiers.Length; i++) total += GetChance(i, blend);
            for (int i = 0; i < Balance.QualityTiers.Length; i++) percents[i] = total > 0.0f ? GetChance(i, blend) / total * 100.0f : 0.0f;
            return percents;
        }

        private int RollQuality(out float inspirationAtRoll, out float[] percents)
        {
            inspirationAtRoll = CurrentInspiration();
            percents = GetChancePercents(inspirationAtRoll);
            if (GameMaster.CheatBestIdeaQuality) return 0;
            float blend = GetBlend(inspirationAtRoll);

            float total = 0.0f;
            for (int i = 0; i < Balance.QualityTiers.Length; i++) total += GetChance(i, blend);

            if (total <= 0.0f) return Balance.QualityTiers.Length / 2;

            float roll = UnityEngine.Random.value * total;

            for (int i = 0; i < Balance.QualityTiers.Length; i++)
            {
                roll -= GetChance(i, blend);
                if (roll < 0.0f) return i;
            }

            return Balance.QualityTiers.Length - 1;
        }

        private float GetChance(int index, float blend)
        {
            QualityTier tier = Balance.QualityTiers[index];
            return Mathf.Max(0.0f, Mathf.Lerp(tier.ChanceAtNoInspiration, tier.ChanceAtFullInspiration, blend));
        }

        private QualityTier GetTier(PickedWord word) => Balance.QualityTiers[Mathf.Clamp(word.QualityIndex, 0, Balance.QualityTiers.Length - 1)];

        // the average quality score of every part the game has
        private float WordAverage()
        {
            List<WordKind> parts = PartsOf(Complexity);
            float total = 0.0f;
            foreach (WordKind kind in parts) total += GetTier(Part(kind)).Score;
            return total / parts.Count;
        }

        private float TotalOverworkBonus()
        {
            float total = OverworkBonus(PolishTime - Balance.PolishSeconds);
            foreach (WordKind kind in PartsOf(Complexity)) total += OverworkBonus(DevelopTime(kind) - Balance.DevelopSeconds);
            return total;
        }

        /// <summary>0 to 1. The average score of every part of the game, plus any overwork bonus.</summary>
        public float GetOverallScore() => Mathf.Clamp01(WordAverage() + TotalOverworkBonus());

        private float OverworkBonus(float extraSeconds)
        {
            if (extraSeconds <= 0.0f) return 0.0f;
            return Balance.OverworkMaxBonus * Mathf.Clamp01(extraSeconds / Balance.OverworkSeconds);
        }

        // how much score one more second of overwork would add right now
        private float OverworkPerSecond(float extraSeconds)
        {
            return extraSeconds < Balance.OverworkSeconds ? Balance.OverworkMaxBonus / Balance.OverworkSeconds : 0.0f;
        }

        // -------------------------------------
        // Debug text

        private static string Pct(float value01) => (value01 * 100.0f).ToString("0.0") + "%";

        private string TierColored(int index)
        {
            QualityTier tier = Balance.QualityTiers[Mathf.Clamp(index, 0, Balance.QualityTiers.Length - 1)];
            return "<color=#" + ColorUtility.ToHtmlStringRGB(tier.Color) + ">" + tier.Name + "</color>";
        }

        private string ChanceTable(float[] percents)
        {
            if (percents == null) return "?";
            List<string> parts = new List<string>();
            for (int i = 0; i < Balance.QualityTiers.Length && i < percents.Length; i++) parts.Add(TierColored(i) + " " + percents[i].ToString("0.0") + "%");
            return string.Join(", ", parts);
        }

        /// <summary>How a word pair ended up at its quality.</summary>
        public string WordDebug(PickedWord word)
        {
            if (!word.IsSet) return "not locked in";

            float chance = word.ChancePercents != null && word.BaseQualityIndex < word.ChancePercents.Length ? word.ChancePercents[word.BaseQualityIndex] : 0.0f;
            string text = "'" + Escape(BothForms(word.Word, word.AltForm)) + "' rolled " + TierColored(word.BaseQualityIndex) + " (" +
                          chance.ToString("0.0") + "% chance at " + word.InspirationAtRoll.ToString("0") + " Inspiration)";

            if (word.Reused)
            {
                text += ", used " + word.TimesUsedBefore + "x before -> drops " + Balance.ReuseQualityDrop + " x " + word.TimesUsedBefore +
                        " = " + (word.QualityIndex - word.BaseQualityIndex) + " tier(s) to " + TierColored(word.QualityIndex);
            }

            return text + ", score " + GetTier(word).Score.ToString("0.00");
        }

        /// <summary>Every part of the game, one per line.</summary>
        public string WordsDebug()
        {
            List<string> lines = new List<string>();
            foreach (WordKind kind in PartsOf(Complexity)) lines.Add(PartName(kind) + ": " + WordDebug(Part(kind)));
            return string.Join("\n", lines);
        }

        public string OverworkDebug(string name, float time, float required)
        {
            float extra = time - required;
            if (extra <= 0.0f)
                return name + ": " + time.ToString("0.0") + " / " + required.ToString("0.0") + "s. Not overworking. A bonus starts after " + required.ToString("0.0") + "s";

            if (extra >= Balance.OverworkSeconds)
                return name + ": " + extra.ToString("0.0") + "s overworked -> +" + Pct(OverworkBonus(extra)) + " score. Maxed out, holding longer does nothing";

            return name + ": " + time.ToString("0.0") + "s, " + extra.ToString("0.0") + "s overworked -> +" + Pct(OverworkBonus(extra)) +
                   " score (max +" + Pct(Balance.OverworkMaxBonus) + "). One more second adds +" + (OverworkPerSecond(extra) * 100.0f).ToString("0.000") + "%";
        }

        /// <summary>Every work step, one per line.</summary>
        public string OverworksDebug()
        {
            List<string> lines = new List<string>();
            foreach (WordKind kind in PartsOf(Complexity)) lines.Add(OverworkDebug("Develop " + PartName(kind).ToLowerInvariant(), DevelopTime(kind), Balance.DevelopSeconds));
            lines.Add(OverworkDebug("Polish", PolishTime, Balance.PolishSeconds));
            return string.Join("\n", lines);
        }

        /// <summary>The whole overall score sum written out.</summary>
        public string ScoreDebug()
        {
            List<WordKind> parts = PartsOf(Complexity);
            List<string> scores = new List<string>();
            List<string> bonuses = new List<string>();
            float bonusTotal = OverworkBonus(PolishTime - Balance.PolishSeconds);

            foreach (WordKind kind in parts)
            {
                string name = PartName(kind).ToLowerInvariant();
                float bonus = OverworkBonus(DevelopTime(kind) - Balance.DevelopSeconds);
                bonusTotal += bonus;
                scores.Add(name + " " + GetTier(Part(kind)).Score.ToString("0.00"));
                bonuses.Add(name + " " + Pct(bonus));
            }

            bonuses.Add("polish " + Pct(OverworkBonus(PolishTime - Balance.PolishSeconds)));

            float average = WordAverage();
            float raw = average + bonusTotal;
            float score = Mathf.Clamp01(raw);
            string review = RatingFor(score);

            return "Complexity " + Complexity + ". Word average = (" + string.Join(" + ", scores) + ") / " + parts.Count + " = " + Pct(average) + "\n" +
                   "+ overwork: " + string.Join(", ", bonuses) + "\n" +
                   "= " + Pct(raw) + (raw > 1.0f ? " (capped at 100%)" : "") + " -> overall " + Pct(score) + "\n" +
                   review + " review (good at " + Pct(Balance.GoodReviewScore) + "+, bad under " + Pct(Balance.BadReviewScore) + "), pay curve $" +
                   Mathf.Round(Balance.PayByScore.Evaluate(score)).ToString("N0") + " x " + PayMultiplier(Complexity).ToString("0.##") + " = $" + GetPay(score).ToString("N0");
        }

        public static string StripTags(string text) => Regex.Replace(text, "<.*?>", "");

        private Vector2 _debugScroll;
        private GUIStyle _debugStyle;

        // a live panel on the game view showing what the app is doing
        private void OnGUI()
        {
            if (!DebugMode) return;

            if (_debugStyle == null) _debugStyle = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true };
            _debugStyle.fontSize = DebugFontSize;

            float inspiration = CurrentInspiration();
            string text =
                "<b>GAME DEV APP DEBUG</b>   screen: " + _screen + "\n" +
                "Inspiration " + inspiration.ToString("0.0") + " -> curve blend " + GetBlend(inspiration).ToString("0.00") + " (0 = 'No Insp' column, 1 = 'Full Insp' column)\n" +
                "Chances if a new word is locked now: " + ChanceTable(GetChancePercents(inspiration)) + "\n\n" +
                "<b>Title</b>: " + (HasTitle ? Escape(CurrentTitle) : "(none yet)") + "   <b>Complexity</b> " + Complexity + " (unlocked up to " + UnlockedComplexity + ")\n" +
                WordsDebug() + "\n\n" +
                "<b>Overwork</b> (bonus = max x extra / " + Balance.OverworkSeconds.ToString("0.0") + "s, maxed out after that)\n" +
                OverworksDebug() + "\n\n" +
                "<b>Score if shipped now</b>\n" + ScoreDebug();

            float width = Mathf.Min(560.0f, UnityEngine.Screen.width - 20.0f);
            float height = UnityEngine.Screen.height - 20.0f;
            float textHeight = _debugStyle.CalcHeight(new GUIContent(text), width - 30.0f);
            float left = UnityEngine.Screen.width - width - 10.0f; // right side of the screen

            GUI.color = new Color(0.0f, 0.0f, 0.0f, 0.75f);
            GUI.DrawTexture(new Rect(left, 10.0f, width, Mathf.Min(height, textHeight + 16.0f)), Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUILayout.BeginArea(new Rect(left + 8.0f, 18.0f, width - 8.0f, height - 8.0f));
            _debugScroll = GUILayout.BeginScrollView(_debugScroll);
            GUILayout.Label(text, _debugStyle, GUILayout.Width(width - 30.0f));
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        // -------------------------------------
        // Review

        /// <summary>
        /// Deals a review like from a deck: one the player has never seen if there is any (picked at random), otherwise
        /// the one they saw longest ago. Whatever is dealt goes to the bottom of the deck. Null if the pool is empty.
        /// </summary>
        private string DealReview(List<string> pool)
        {
            if (pool == null || pool.Count == 0) return null;

            List<string> unseen = pool.FindAll(review => !SeenReviews.Contains(review));
            string dealt;

            if (unseen.Count > 0)
            {
                dealt = unseen[UnityEngine.Random.Range(0, unseen.Count)];
            }
            else
            {
                // SeenReviews runs from seen longest ago to most recent
                dealt = pool[0];
                int oldest = int.MaxValue;
                foreach (string review in pool)
                {
                    int when = SeenReviews.IndexOf(review);
                    if (when < oldest) { oldest = when; dealt = review; }
                }
            }

            SeenReviews.Remove(dealt);
            SeenReviews.Add(dealt);
            return dealt;
        }

        // a random review sentence for the score, filled in with the game being made
        private string WriteReviewSentence(float score, out string template, List<string> picks)
        {
            // the game's complexity's list for its rating, or a lower complexity's if that one is empty
            List<string> pool = Reviews != null ? Reviews.ReviewPool(Complexity, RatingFor(score)) : null;

            template = DealReview(pool) ?? "*Game Title* is a *Game Gerund* game where you *Game Verb* *Game Plural Noun*.";

            if (Reviews == null) Debug.LogWarning("[GameDevApp] No Review Database set, using a fallback review.", this);
            if (Reviews == null && _emptyReviews == null) _emptyReviews = ScriptableObject.CreateInstance<ReviewDatabase>();
            string pronoun = Complexity >= 2 ? ParsePronoun(Character.AltForm) : null;
            return (Reviews != null ? Reviews : _emptyReviews).Write(template, GameWord, picks, pronoun);
        }

        // the review sentence plus how each part scored
        private string ReviewBody(FinishedGame game)
        {
            string body = game.Review + "\n\n";

            foreach (WordKind kind in PartsOf(Mathf.Max(1, game.Complexity)))
            {
                PickedWord word = PartOf(game, kind);
                if (word != null && word.IsSet) body += Breakdown(PartName(kind), word) + "\n";
            }

            return body + "<size=80%>Complexity " + Mathf.Max(1, game.Complexity) + ". Overall score: " + Mathf.RoundToInt(game.Score * 100.0f) + "% - " +
                   RatingColored(game.Rating) + " review</size>";
        }

        private ReviewDatabase _emptyReviews;

        // fills a *Game ...* token. both forms of a word share its quality color
        private string GameWord(string key, bool capital)
        {
            switch (key)
            {
                case "game title": return "<b>" + Escape(CurrentTitle) + "</b>";
                case "game verb": return Colored(Mechanic, Capital(Mechanic.Word, capital));
                case "game gerund": return Colored(Mechanic, Capital(Mechanic.AltForm, capital));
                case "game noun": return Colored(Subject, Capital(Subject.Word, capital));
                case "game plural noun": return Colored(Subject, Capital(Subject.AltForm, capital));
                case "game location": return Colored(Location, Capital(Location.Word, capital));
                case "the game location": return Colored(Location, Capital(WithThe(Location.Word), capital));
                case "game character": return Colored(Character, Capital(Character.Word, capital));
                case "the game character": return Colored(Character, Capital(WithThe(Character.Word), capital));
                case "game style": return Colored(Style, Capital(Style.Word, capital));
                case "game goal": return Colored(Goal, Capital(Goal.Word, capital));
                default: return key;
            }
        }

        // "fight / fighting", or just "hell" for parts with one form
        private static string BothForms(string word, string altForm) => string.IsNullOrEmpty(altForm) ? word : word + " / " + altForm;

        private static string Capital(string word, bool capital)
        {
            if (!capital || string.IsNullOrEmpty(word)) return word;
            return char.ToUpperInvariant(word[0]) + word.Substring(1);
        }

        private string Colored(PickedWord word, string form)
        {
            return "<color=#" + ColorUtility.ToHtmlStringRGB(GetTier(word).Color) + ">" + Escape(form) + "</color>";
        }

        private string Breakdown(string label, PickedWord word)
        {
            QualityTier tier = GetTier(word);
            return "<size=80%>" + label + ": " + Colored(word, BothForms(word.Word, word.AltForm)) +
                   " - <color=#" + ColorUtility.ToHtmlStringRGB(tier.Color) + ">" + tier.Name + "</color>" +
                   (word.Reused ? " (reused)" : "") + "</size>";
        }

        // -------------------------------------
        // Stripes

        private readonly List<Image> _stripes = new List<Image>();
        private RectTransform _stripeHolder;
        private Color[] _pickerRowColors;

        // every other row of the Reuse Idea list is a little darker
        private void StripePickerRow(int row)
        {
            if (_pickerRowColors == null)
            {
                _pickerRowColors = new Color[IdeaPickerRows.Length];
                for (int i = 0; i < IdeaPickerRows.Length; i++)
                {
                    Graphic graphic = IdeaPickerRows[i] != null ? IdeaPickerRows[i].targetGraphic : null;
                    _pickerRowColors[i] = graphic != null ? graphic.color : Color.white;
                }
            }

            Graphic target = IdeaPickerRows[row].targetGraphic;
            if (target == null) return;

            Color normal = _pickerRowColors[row];
            target.color = row % 2 == 1 ? Color.Lerp(normal, new Color(0.0f, 0.0f, 0.0f, normal.a), PickerStripeDarken) : normal;
        }

        // puts a band behind every other entry of a list written as one text. starts are where each entry begins in
        // the text, so entries that wrap onto extra lines still get one whole band
        private void StripeEntries(TMP_Text text, List<int> starts, int end)
        {
            foreach (Image stripe in _stripes) stripe.gameObject.SetActive(false);
            if (text == null || starts.Count == 0) return;

            RectTransform textRect = text.rectTransform;
            if (_stripeHolder == null)
            {
                // sits exactly over the text, just behind it, so the bands can use the text's own coordinates
                _stripeHolder = new GameObject("Stripes", typeof(RectTransform)).GetComponent<RectTransform>();
                _stripeHolder.SetParent(textRect.parent, false);
                _stripeHolder.gameObject.layer = text.gameObject.layer;
            }

            _stripeHolder.anchorMin = textRect.anchorMin;
            _stripeHolder.anchorMax = textRect.anchorMax;
            _stripeHolder.pivot = textRect.pivot;
            _stripeHolder.anchoredPosition = textRect.anchoredPosition;
            _stripeHolder.sizeDelta = textRect.sizeDelta;
            _stripeHolder.localScale = textRect.localScale;
            if (_stripeHolder.GetSiblingIndex() > textRect.GetSiblingIndex()) _stripeHolder.SetSiblingIndex(textRect.GetSiblingIndex());

            text.ForceMeshUpdate(true);
            TMP_TextInfo info = text.textInfo;
            Rect area = textRect.rect;
            int used = 0;

            for (int entry = 1; entry < starts.Count; entry += 2)
            {
                int from = starts[entry];
                int to = entry + 1 < starts.Count ? starts[entry + 1] : end;
                int firstLine = -1, lastLine = -1;

                for (int c = 0; c < info.characterCount; c++)
                {
                    int source = info.characterInfo[c].index;
                    if (source < from || source >= to) continue;
                    if (firstLine < 0) firstLine = info.characterInfo[c].lineNumber;
                    lastLine = info.characterInfo[c].lineNumber;
                }

                if (firstLine < 0) continue;

                // the band reaches halfway into the gaps above and below, so the bands and gaps are even
                float top = info.lineInfo[firstLine].ascender;
                float bottom = info.lineInfo[lastLine].descender;
                if (firstLine > 0) top = (top + info.lineInfo[firstLine - 1].descender) * 0.5f;
                if (lastLine + 1 < info.lineCount) bottom = (bottom + info.lineInfo[lastLine + 1].ascender) * 0.5f;

                if (used == _stripes.Count)
                {
                    GameObject made = new GameObject("Stripe", typeof(RectTransform), typeof(Image));
                    made.layer = text.gameObject.layer;
                    made.transform.SetParent(_stripeHolder, false);
                    Image image = made.GetComponent<Image>();
                    image.raycastTarget = false;
                    _stripes.Add(image);
                }

                Image band = _stripes[used++];
                band.color = StripeColor;
                band.gameObject.SetActive(true);
                RectTransform rect = band.rectTransform;
                rect.anchorMin = rect.anchorMax = _stripeHolder.pivot;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(area.width + 12.0f, top - bottom);
                rect.anchoredPosition = new Vector2(area.center.x, (top + bottom) * 0.5f);
            }
        }

        private static string Escape(string text) => (text ?? "").Replace("<", "<noparse><</noparse>");

        // -------------------------------------
        // Helpers

        // called after the word's quality has been rolled, so the roll uses the Inspiration from before paying.
        // a reused word keeps its old quality and was already paid for the first time, so it's free
        private void SpendLockInInspiration(PickedWord word)
        {
            if (word == null || word.Reused) return;

            PlayerStats stats = GetStats();
            if (stats == null || Balance.LockInInspirationCost <= 0.0f) return;

            float before = stats.Inspiration;
            stats.AddInspiration(-Balance.LockInInspirationCost * InspirationCostScale);
            SpentInspiration += Mathf.Max(0.0f, before - stats.Inspiration);
            StatChangePopup.ShowSince(stats, StatType.Inspiration, before);
        }

        // speed above 1 fills the bar faster than real time. stats drain by real time held, so faster work costs less
        private void DoWork(PlayerStats stats, ComputerHoldButton button, ref float time, float required, WorkDrain drain, float speed = 1.0f)
        {
            speed = Mathf.Max(0.01f, speed);

            if (button != null && !button.IsHeld && _maxedSoundButton == button) _maxedSoundButton = null;
            if (button == null || !button.IsHeld || stats == null) return;

            if (Unmotivated(stats))
            {
                Message("You're too unmotivated to work. Go do something else.");
                PlaytestLog.Blocked("Too unmotivated to work");
                return;
            }

            // overwork that's maxed out does nothing more, so it stops costing anything too
            float maxed = required + Balance.OverworkSeconds;
            if (time >= maxed)
            {
                Message("Maxed out! Overworking it any more won't help.");
                PlayMaxedSound(button);
                return;
            }

            // stops exactly at 100% on the frame it gets there, so the percent (and the EXP rounded up from it) doesn't overshoot
            float stopAt = time < required ? required : maxed;
            float step = Mathf.Min(Time.deltaTime * speed, stopAt - time);
            PlaytestLog.Snapshot unworked = PlaytestLog.Now();
            float workedFrom = time / required * 100.0f;
            time += step;

            // what's actually taken (stats stop at 0) is remembered, so scrapping the game can give it back
            float motivation = stats.Motivation, inspiration = stats.Inspiration;
            drain.Apply(stats, step / speed, MotivationCostScale, InspirationCostScale, CostScale(UpgradeEffect.RestCost));
            SpentMotivation += Mathf.Max(0.0f, motivation - stats.Motivation);
            SpentInspiration += Mathf.Max(0.0f, inspiration - stats.Inspiration);
            PlaytestLog.Work(button == PolishButton ? "Polished \"" + CurrentTitle + "\"" : "Developed " + PartName(_part),
                             workedFrom, time / required * 100.0f, unworked);

            if (time >= required)
            {
                string overwork = DebugMode ? "Overworking: +" + Pct(OverworkBonus(time - required)) + " score of max +" + Pct(Balance.OverworkMaxBonus) : "Overworking...";
                if (time >= maxed)
                {
                    Message("Maxed out! +" + Pct(Balance.OverworkMaxBonus) + " score.");
                    PlayMaxedSound(button);
                }
                else Message(time - step < required ? "Done! Keep holding to overwork it, up to +" + Pct(Balance.OverworkMaxBonus) + " score." : overwork);
            }
        }

        private bool Unmotivated(PlayerStats stats) => Balance.WorkNeedsMotivation && stats != null && stats.Motivation <= 0.0f;

        // once per press, so holding a maxed out button doesn't repeat it
        private ComputerHoldButton _maxedSoundButton;

        private void PlayMaxedSound(ComputerHoldButton button)
        {
            if (_maxedSoundButton == button) return;
            _maxedSoundButton = button;
            PlayAppSound(OverworkMaxedSound, "Overwork Maxed Sound");
        }

        // the extra chance of success from overworking, next to the bar. hidden until it's past 100%. a button that's maxed
        // out, or that you're too unmotivated to use, also stops its hold loop, since holding it does nothing
        private void ShowBonus(TMP_Text label, ComputerHoldButton button, float time, float required)
        {
            bool maxed = time >= required + Balance.OverworkSeconds;
            if (button != null) button.Silenced = maxed || Unmotivated(GetStats());
            if (label == null) return;

            bool show = time >= required;
            if (label.gameObject.activeSelf != show) label.gameObject.SetActive(show);
            if (!show) return;

            string percent = (OverworkBonus(time - required) * 100.0f).ToString("0.0");
            string text = string.Format(maxed ? BonusMaxedFormat : BonusFormat, percent);
            if (label.text != text) label.text = text;
        }

        private static void ShowProgress(TMP_Text label, string name, RectTransform back, RectTransform fill, float progress)
        {
            if (label != null) label.text = name + "  " + Mathf.FloorToInt(Mathf.Max(0.0f, progress) * 100.0f) + "%";
            if (back != null && fill != null) fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, back.rect.width * Mathf.Clamp01(progress));
        }

        private static void SetInteractable(Selectable selectable, bool value)
        {
            if (selectable != null && selectable.interactable != value) selectable.interactable = value;
        }

        // cuts long text so it doesn't run into the next column
        private static string Shorten(string text, int max) => text == null || text.Length <= max ? text : text.Substring(0, max - 1).TrimEnd() + "...";

        private static string Clean(string text) => Regex.Replace((text ?? "").Trim(), @"\s+", " ");

        private void Message(string message)
        {
            if (Terminal != null) Terminal.ShowMessage(message);
        }

        private PlayerStats GetStats()
        {
            if (Terminal != null && Terminal.User != null) return Terminal.User.GetComponent<PlayerStats>();
            return FindFirstObjectByType<PlayerStats>();
        }
    }
}
