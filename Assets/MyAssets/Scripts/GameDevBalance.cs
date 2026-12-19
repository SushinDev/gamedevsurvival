using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Every number that tunes how the game making app plays: idea quality, the rules, how long Develop and Polish take
    /// and what they cost, overwork, pay, reviews, EXP and upgrades. Kept apart from GameDevApp so it can be tweaked without
    /// scrolling past all the screens and buttons. Put it next to the GameDevApp.
    /// </summary>
    public class GameDevBalance : MonoBehaviour
    {
        [Header("Complexity")]
        [Tooltip("Highest complexity the player can make before buying any upgrades. Higher ones are unlocked on the Upgrades screen. " +
                 "Raise it to test bigger games without buying them")]
        [Range(1, GameDevApp.MaxComplexity)] public int StartingComplexity = 1;

        [Header("Quality")]
        [Tooltip("Best first. Colors show in the review. Chances blend from the 'No Inspiration' column to the 'Full Inspiration' column as Inspiration goes up")]
        public QualityTier[] QualityTiers =
        {
            new QualityTier("Very High", new Color(0.64f, 0.21f, 0.93f), 0.0f, 10.0f, 1.0f),   // purple
            new QualityTier("High", new Color(1.0f, 0.76f, 0.15f), 1.0f, 20.0f, 0.75f),        // gold
            new QualityTier("Average", new Color(0.24f, 0.75f, 0.26f), 20.0f, 50.0f, 0.5f),    // green
            new QualityTier("Low", new Color(0.62f, 0.62f, 0.62f), 49.0f, 10.0f, 0.25f),       // grey
            new QualityTier("Very Low", new Color(0.55f, 0.35f, 0.17f), 30.0f, 10.0f, 0.0f),   // brown
        };
        [Tooltip("How Inspiration blends between the two chance columns. X is Inspiration from 0 to 1, Y is 0 (No Inspiration chances) to 1 (Full Inspiration chances)")]
        public AnimationCurve InspirationCurve = AnimationCurve.EaseInOut(0.0f, 0.0f, 1.0f, 1.0f);
        [Tooltip("How many quality levels a word drops each time it is reused")]
        [Min(0)] public int ReuseQualityDrop = 1;

        [Header("Rules")]
        [Tooltip("The gerund has to end in 'ing', like 'Fighting'")]
        public bool GerundMustEndInIng = true;
        [Tooltip("The gerund has to be the -ing form of the verb typed with it (fight -> fighting, make -> making, run -> running, die -> dying)")]
        public bool GerundMustMatchVerb = true;
        [Tooltip("Holding Develop or Polish does nothing at 0 Motivation")]
        public bool WorkNeedsMotivation = true;
        [Tooltip("Inspiration used up in one go when a new core idea (mechanic or subject) is locked in. " +
                 "The idea's quality is rolled first, at the Inspiration the player had before paying. Reusing an old word is free")]
        [Min(0.0f)] public float LockInInspirationCost = 25.0f;

        [Header("Develop (every part screen)")]
        [Tooltip("Seconds Develop has to be held on each part before moving on, before any speed upgrades. " +
                 "Upgrades make it fill faster, and overwork speeds up by the same amount")]
        [Min(0.1f)] public float DevelopSeconds = 10.0f;
        [Tooltip("Stats used up per second while holding Develop")]
        public WorkDrain DevelopDrain = new WorkDrain();

        [Header("Polish (Ship It screen)")]
        [Tooltip("Seconds Polish has to be held before the game can be shipped")]
        [Min(0.1f)] public float PolishSeconds = 10.0f;
        [Tooltip("Stats used up per second while holding Polish")]
        public WorkDrain PolishDrain = new WorkDrain();

        [Header("Overwork")]
        [Tooltip("Score each idea's Develop (and the Polish) adds once its overwork is maxed out. Score runs from 0 to 1, so 0.05 is +5%")]
        [Range(0.0f, 0.5f)] public float OverworkMaxBonus = 0.05f;
        [Tooltip("Extra seconds of holding past 100% to max out the overwork. The bonus builds up evenly until then, " +
                 "and holding any longer does nothing (and costs nothing)")]
        [Min(0.1f)] public float OverworkSeconds = 10.0f;

        [Header("Pay")]
        [Tooltip("Dollars paid for a game. X is the game's overall score from 0 to 1")]
        public AnimationCurve PayByScore = new AnimationCurve(new Keyframe(0.0f, 10.0f), new Keyframe(0.5f, 100.0f), new Keyframe(1.0f, 500.0f));
        [Tooltip("Pay is multiplied by this for each complexity, 1 to 3, since bigger games take longer to make")]
        public float[] PayMultipliers = { 1.0f, 2.5f, 5.0f };

        [Header("Reviews")]
        [Tooltip("Overall score at or above this gets a good review")]
        [Range(0.0f, 1.0f)] public float GoodReviewScore = 0.6f;
        [Tooltip("Overall score below this gets a bad review. In between is average")]
        [Range(0.0f, 1.0f)] public float BadReviewScore = 0.35f;

        [Header("Game Dev EXP")]
        [Tooltip("EXP for developing an idea to 100%. Overworking it pays the same rate, so 200% is twice this. Rounded up")]
        [Min(0.0f)] public float ExpPerFullDevelop = 10.0f;

        [Header("Upgrades")]
        [Tooltip("Everything that can be bought, in the order they're listed")]
        public List<GameDevUpgrade> Upgrades = new List<GameDevUpgrade>
        {
            new GameDevUpgrade("complexity2", "Unlock Complexity 2", "Make bigger games, with a location and a main character. Pays more.",
                50, "", UpgradeEffect.UnlockComplexity, 2),
            new GameDevUpgrade("complexity3", "Unlock Complexity 3", "Make the biggest games, with a style and a main goal. Pays the most.",
                150, "complexity2", UpgradeEffect.UnlockComplexity, 3),
            new GameDevUpgrade("devspeed1", "Faster Development", "Develop takes 3.5 seconds instead of 5.",
                40, "", UpgradeEffect.DevelopSeconds, 3.5f),
            new GameDevUpgrade("devspeed2", "Faster Development 2", "Develop takes 2 seconds.",
                120, "devspeed1", UpgradeEffect.DevelopSeconds, 2.0f, "complexity3"),
            new GameDevUpgrade("inspirationcost1", "Lasting Inspiration", "Locking in ideas and working use 25% less Inspiration.",
                40, "", UpgradeEffect.InspirationCost, 0.75f),
            new GameDevUpgrade("inspirationcost2", "Lasting Inspiration 2", "Locking in ideas and working use 50% less Inspiration.",
                120, "inspirationcost1", UpgradeEffect.InspirationCost, 0.5f, "complexity3"),
            new GameDevUpgrade("motivationcost1", "Lasting Motivation", "Working uses 25% less Motivation.",
                40, "", UpgradeEffect.MotivationCost, 0.75f),
            new GameDevUpgrade("motivationcost2", "Lasting Motivation 2", "Working uses 50% less Motivation.",
                120, "motivationcost1", UpgradeEffect.MotivationCost, 0.5f, "complexity3"),
            new GameDevUpgrade("bladder", "Large Bladder", "Hold twice as much pee.",
                60, "complexity2", UpgradeEffect.PeeCapacity, 2.0f),
            new GameDevUpgrade("intestines", "Large Intestines", "Hold twice as much poop.",
                60, "complexity2", UpgradeEffect.PoopCapacity, 2.0f),
            new GameDevUpgrade("eatfast", "Eat Faster", "Eating takes half as long, for the same benefits.",
                60, "complexity2", UpgradeEffect.EatSpeed, 2.0f),
            new GameDevUpgrade("drinkfast", "Drink Faster", "Drinking takes half as long, for the same benefits. Works at the sink too.",
                60, "complexity2", UpgradeEffect.DrinkSpeed, 2.0f),
            new GameDevUpgrade("restcost", "Deep Focus", "Developing and polishing tire you out a third less.",
                150, "complexity3", UpgradeEffect.RestCost, 0.67f),
            new GameDevUpgrade("nourishment", "Iron Stomach", "Food fills you up half as much again.",
                150, "complexity3", UpgradeEffect.Nourishment, 1.5f),
        };
    }
}
