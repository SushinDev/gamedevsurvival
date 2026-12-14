using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// A sign on the wall, like the calendar, showing how dirty the whole house is and how often rats are turning up.
    /// The dirt is every piece of dirt in the house added up (each piece's Environment penalty, seen or not), and the rats
    /// are the average time between them at the current rate from RatSpawning, not when the next one is due.
    /// </summary>
    public class HouseReport : MonoBehaviour
    {
        [System.Serializable]
        public class DirtRating
        {
            [Tooltip("This rating is used from this much dirt upwards")]
            [Min(0.0f)] public float From;
            [Tooltip("Put in for {rating}")]
            public string Word;
            [Tooltip("{dirt} and {rating} are written in this color while this is the house's rating. The default is the sign's own dark text color")]
            public Color Color = new Color(0.15f, 0.15f, 0.18f, 1.0f);
            [Tooltip("Optional. Shown while this is the house's rating, and hidden the rest of the time. Any object: a sprite, " +
                     "a mesh, a light. Start it hidden, or it shows until the sign first updates")]
            public GameObject Graphic;
            [Tooltip("The Graphic flashes on and off instead of staying on")]
            public bool Flash = false;
            [Tooltip("Seconds the Graphic stays on, then off, while flashing")]
            [Min(0.05f)] public float FlashInterval = 0.5f;
        }

        [Tooltip("The sign's text. Found in the children if left empty")]
        public TMP_Text Text;
        [Tooltip("{dirt} is the house's total dirt, rounded. {rating} is its Dirt Rating word. Both are in the rating's Color. " +
                 "{rats} is the time between rats, like 2 MIN 30 SEC, or No Rats Text when none are coming")]
        [TextArea(2, 8)] public string Format =
            "<size=40%>HOUSE DIRT</size>\n{dirt}\n<size=30%>{rating}</size>\n<size=30%>A RAT EVERY</size>\n<size=50%>{rats}</size>";
        [Tooltip("Words for how dirty the house is, by total dirt. The highest one the dirt reaches is used. For scale: a poop or a rat " +
                 "is 20, dirty food 5, a dirty tissue 2, a pee splash 0.25")]
        public List<DirtRating> DirtRatings = new List<DirtRating>
        {
            new DirtRating { From = 0.0f, Word = "SPOTLESS", Color = new Color(0.1f, 0.55f, 0.2f) },
            new DirtRating { From = 1.0f, Word = "TIDY", Color = new Color(0.35f, 0.6f, 0.1f) },
            new DirtRating { From = 40.0f, Word = "MESSY", Color = new Color(0.8f, 0.55f, 0.0f) },
            new DirtRating { From = 150.0f, Word = "FILTHY", Color = new Color(0.85f, 0.3f, 0.05f) },
            new DirtRating { From = 400.0f, Word = "DISGUSTING", Color = new Color(0.75f, 0.05f, 0.05f) },
        };
        [Tooltip("Put in for {rats} while rat spawning is switched off")]
        public string NoRatsText = "NEVER";
        [Tooltip("How the time between rats is written. {min} is whole minutes, {sec} is the seconds left over")]
        public string MinutesFormat = "{min} MIN {sec} SEC";
        [Tooltip("Used instead of Minutes Format for under a minute")]
        public string SecondsFormat = "{sec} SEC";
        [Tooltip("Seconds between updates of the sign")]
        [Min(0.1f)] public float UpdateInterval = 1.0f;

        private float _timer;
        private DirtRating _current;
        private float _currentSince;

        private void Start()
        {
            if (Text == null) Text = GetComponentInChildren<TMP_Text>(true);
            if (Text == null) Debug.LogWarning("HouseReport: no TextMeshPro text found in the children, so there's nothing to write on.", this);
            Refresh();
        }

        private void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer <= 0.0f) Refresh();
            UpdateGraphics();
        }

        /// <summary>Writes the sign again now.</summary>
        public void Refresh()
        {
            _timer = UpdateInterval;

            float dirt = EnvironmentChecker.TotalDirt;
            DirtRating rating = RatingAt(dirt);
            if (rating != _current)
            {
                // a new rating starts its flashing on
                _current = rating;
                _currentSince = Time.time;
            }
            UpdateGraphics();

            if (Text == null) return;
            Text.text = Format
                .Replace("{dirt}", Colored(Mathf.RoundToInt(dirt).ToString(), rating))
                .Replace("{rating}", rating != null ? Colored(rating.Word, rating) : "")
                .Replace("{rats}", RatTime());
        }

        /// <summary>The Dirt Rating word for an amount of dirt.</summary>
        public string RatingFor(float dirt)
        {
            DirtRating rating = RatingAt(dirt);
            return rating != null ? rating.Word : "";
        }

        // text in a rating's color, as rich text. without a rating it's left as it is
        private static string Colored(string text, DirtRating rating)
        {
            if (rating == null || string.IsNullOrEmpty(text)) return text;
            return "<color=#" + ColorUtility.ToHtmlStringRGBA(rating.Color) + ">" + text + "</color>";
        }

        // the highest rating the dirt reaches, or null if it reaches none
        private DirtRating RatingAt(float dirt)
        {
            DirtRating found = null;
            float best = float.NegativeInfinity;
            foreach (DirtRating rating in DirtRatings)
            {
                if (rating != null && dirt >= rating.From && rating.From >= best)
                {
                    best = rating.From;
                    found = rating;
                }
            }
            return found;
        }

        // only the current rating's graphic shows, flashing if it's set to. the others are hidden first, so a graphic
        // shared by more than one rating still shows for the current one
        private void UpdateGraphics()
        {
            foreach (DirtRating rating in DirtRatings)
            {
                if (rating != null && rating != _current && rating.Graphic != null && rating.Graphic.activeSelf) rating.Graphic.SetActive(false);
            }

            if (_current == null || _current.Graphic == null) return;

            bool on = !_current.Flash || Mathf.FloorToInt((Time.time - _currentSince) / _current.FlashInterval) % 2 == 0;
            if (_current.Graphic.activeSelf != on) _current.Graphic.SetActive(on);
        }

        // the average time between rats at the rate they're coming now
        private string RatTime()
        {
            RatSpawning spawning = RatSpawning.Instance;
            if (spawning == null || !spawning.SpawningEnabled || spawning.RatsPerMinute <= 0.0f) return NoRatsText;

            int seconds = Mathf.Max(1, Mathf.RoundToInt(60.0f / spawning.RatsPerMinute));
            string format = seconds < 60 ? SecondsFormat : MinutesFormat;
            return format.Replace("{min}", (seconds / 60).ToString()).Replace("{sec}", (seconds % 60).ToString());
        }
    }
}
