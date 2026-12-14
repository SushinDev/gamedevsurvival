using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>What makes a tutorial pop up.</summary>
    public enum TutorialTrigger
    {
        StatAtOrBelow,
        StatAtOrAbove,
        SicknessEvent,
        SleptOrPassedOut
    }

    /// <summary>
    /// Pop up tutorials in the upper right of the screen: a title, a picture and some text, with a bar running down to when it
    /// closes. Each one in the Tutorials list shows the first time its trigger happens, a few seconds after, and never again
    /// in that save. Stat names in the text are made bold in the colour of their stat bar. Lives on the HUD canvas.
    /// Time stands still for it while the game is paused or the player is passed out.
    /// </summary>
    public class TutorialPopups : MonoBehaviour
    {
        [Serializable]
        public class Tutorial
        {
            [Tooltip("A name no other tutorial has. The save file remembers it was seen by this, so changing it shows it again")]
            public string Id;
            public TutorialTrigger When = TutorialTrigger.StatAtOrBelow;
            [Tooltip("For the stat triggers: which stat")]
            public StatType Stat;
            [Tooltip("For the stat triggers: the value it has to reach")]
            [Range(0.0f, 100.0f)] public float Threshold;
            public string Title;
            [TextArea(3, 8)] public string Text;
            public Sprite Graphic;
        }

        [Serializable]
        public class StatWords
        {
            public StatType Stat;
            [Tooltip("Words that mean this stat, separated by commas. Only whole words count, in any case")]
            public string Words;
        }

        [Tooltip("Off, nothing pops up (and nothing is marked as seen)")]
        public bool ShowTutorials = true;
        public List<Tutorial> Tutorials = new List<Tutorial>();

        [Header("Timing")]
        [Tooltip("Seconds between something happening and its tutorial popping up")]
        [Min(0.0f)] public float Delay = 5.0f;
        [Tooltip("Seconds a tutorial stays up")]
        [Min(1.0f)] public float Duration = 15.0f;
        [Tooltip("Seconds to fade in and out")]
        [Min(0.0f)] public float FadeTime = 0.3f;
        [Tooltip("Seconds between one tutorial closing and the next one waiting")]
        [Min(0.0f)] public float Gap = 1.0f;

        [Header("Stat Words")]
        [Tooltip("Shown bold, in the colour of that stat's bar")]
        public List<StatWords> Highlight = new List<StatWords>
        {
            new StatWords { Stat = StatType.Health, Words = "health" },
            new StatWords { Stat = StatType.Rest, Words = "rest" },
            new StatWords { Stat = StatType.Hunger, Words = "hunger" },
            new StatWords { Stat = StatType.Thirst, Words = "thirst" },
            new StatWords { Stat = StatType.PeeNeed, Words = "pee" },
            new StatWords { Stat = StatType.PoopNeed, Words = "poop" },
            new StatWords { Stat = StatType.Environment, Words = "environment" },
            new StatWords { Stat = StatType.Sickness, Words = "sickness, sick" },
            new StatWords { Stat = StatType.Inspiration, Words = "inspiration" },
            new StatWords { Stat = StatType.Motivation, Words = "motivation" },
        };

        [Header("Parts")]
        public CanvasGroup Panel;
        public TMP_Text TitleLabel;
        public TMP_Text BodyLabel;
        public Image GraphicImage;
        [Tooltip("The bar that runs down. Its right anchor moves from 1 to 0")]
        public RectTransform TimerFill;
        [Tooltip("The player. Found in the parents or the scene if left empty")]
        public PlayerStats Stats;

        private const string SaveKey = "tutorials";

        [Serializable]
        private class SaveData
        {
            public List<string> Seen = new List<string>();
        }

        private class Waiting
        {
            public Tutorial Tutorial;
            public float Left;
        }

        private readonly HashSet<string> _seen = new HashSet<string>();
        private readonly List<Waiting> _waiting = new List<Waiting>();
        private PlayerActions _actions;
        private PassOut _passOut;
        private Tutorial _showing;
        private float _age;
        private float _gap;

        private void Awake()
        {
            SaveData data = SaveGame.Read<SaveData>(SaveKey);
            if (data != null) _seen.UnionWith(data.Seen);
            SaveGame.Register(SaveKey, Capture);

            Hide();
        }

        private void Start()
        {
            if (Stats == null) Stats = GetComponentInParent<PlayerStats>();
            if (Stats == null) Stats = FindFirstObjectByType<PlayerStats>();
            if (Stats != null) _actions = Stats.GetComponent<PlayerActions>();
            else Debug.LogWarning("TutorialPopups: no PlayerStats found, so nothing will pop up.", this);

            if (Stats != null) _passOut = Stats.GetComponent<PassOut>();
            if (_passOut == null) return;
            _passOut.OnWokeUp += WokeUp;
            _passOut.OnWokeFromSleep += WokeUp;
        }

        private void OnDestroy()
        {
            SaveGame.Unregister(SaveKey, Capture);

            if (_passOut == null) return;
            _passOut.OnWokeUp -= WokeUp;
            _passOut.OnWokeFromSleep -= WokeUp;
        }

        // back on their feet after sleeping or passing out
        private void WokeUp()
        {
            foreach (Tutorial tutorial in Tutorials)
            {
                if (tutorial.When == TutorialTrigger.SleptOrPassedOut) LineUp(tutorial);
            }
        }

        private void LineUp(Tutorial tutorial)
        {
            if (string.IsNullOrEmpty(tutorial.Id) || _seen.Contains(tutorial.Id) || IsWaiting(tutorial)) return;
            _waiting.Add(new Waiting { Tutorial = tutorial, Left = Delay });
        }

        private SaveData Capture() => new SaveData { Seen = new List<string>(_seen) };

        /// <summary>Forgets which tutorials have been seen, so they can all pop up again.</summary>
        [ContextMenu("Forget Seen Tutorials")]
        public void ForgetSeen()
        {
            _seen.Clear();
            _waiting.Clear();
            SaveGame.RequestSave();
        }

        private void Update()
        {
            if (Stats == null || Panel == null) return;

            // out cold: it's dark, so nothing is noticed, shown or counted down
            if (Stats.Frozen)
            {
                Panel.alpha = 0.0f;
                return;
            }

            if (!ShowTutorials)
            {
                Hide();
                _waiting.Clear();
                return;
            }

            Notice();

            for (int i = 0; i < _waiting.Count; i++) _waiting[i].Left -= Time.deltaTime;

            if (_showing != null) Run();
            else if (_gap > 0.0f) _gap -= Time.deltaTime;
            else if (_waiting.Count > 0 && _waiting[0].Left <= 0.0f)
            {
                Tutorial next = _waiting[0].Tutorial;
                _waiting.RemoveAt(0);
                Show(next);
            }
        }

        // lines up any tutorial whose moment has just come
        private void Notice()
        {
            foreach (Tutorial tutorial in Tutorials)
            {
                if (Happening(tutorial)) LineUp(tutorial);
            }
        }

        private bool IsWaiting(Tutorial tutorial)
        {
            for (int i = 0; i < _waiting.Count; i++)
            {
                if (_waiting[i].Tutorial == tutorial) return true;
            }

            return false;
        }

        private bool Happening(Tutorial tutorial)
        {
            switch (tutorial.When)
            {
                case TutorialTrigger.StatAtOrBelow: return Stats.Get(tutorial.Stat) <= tutorial.Threshold;
                case TutorialTrigger.StatAtOrAbove: return Stats.Get(tutorial.Stat) >= tutorial.Threshold;
                case TutorialTrigger.SicknessEvent: return _actions != null && _actions.IsInSicknessEvent;
                default: return false;   // lined up by events instead
            }
        }

        /// <summary>Pops a tutorial up right now, and marks it as seen.</summary>
        public void Show(Tutorial tutorial)
        {
            _showing = tutorial;
            _age = 0.0f;
            PlaytestLog.Event("Tutorial shown: " + tutorial.Title);
            if (_seen.Add(tutorial.Id)) SaveGame.RequestSave();

            if (TitleLabel != null) TitleLabel.text = Colored(tutorial.Title);
            if (BodyLabel != null) BodyLabel.text = Colored(tutorial.Text);
            if (GraphicImage != null)
            {
                GraphicImage.sprite = tutorial.Graphic;
                GraphicImage.gameObject.SetActive(tutorial.Graphic != null);
            }

            Panel.alpha = 0.0f;
            Panel.gameObject.SetActive(true);
            SetTimer(1.0f);
        }

        private void Run()
        {
            _age += Time.deltaTime;
            if (_age >= Duration)
            {
                Hide();
                _gap = Gap;
                return;
            }

            float fade = FadeTime > 0.0f ? Mathf.Clamp01(Mathf.Min(_age, Duration - _age) / FadeTime) : 1.0f;
            Panel.alpha = fade;
            SetTimer(1.0f - _age / Duration);
        }

        private void Hide()
        {
            _showing = null;
            if (Panel != null) Panel.gameObject.SetActive(false);
        }

        private void SetTimer(float left)
        {
            if (TimerFill != null) TimerFill.anchorMax = new Vector2(left, TimerFill.anchorMax.y);
        }

        /// <summary>The text with every stat word in bold, in the colour of that stat's bar.</summary>
        public string Colored(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;

            var colors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            StatBar[] bars = transform.root.GetComponentsInChildren<StatBar>(true);
            foreach (StatWords entry in Highlight)
            {
                Color color;
                if (!BarColor(bars, entry.Stat, out color)) continue;

                foreach (string word in (entry.Words ?? "").Split(','))
                {
                    if (word.Trim().Length > 0) colors[word.Trim()] = ColorUtility.ToHtmlStringRGB(color);
                }
            }

            if (colors.Count == 0) return text;

            // all in one pass, so a word is never coloured twice
            var words = new List<string>();
            foreach (string word in colors.Keys) words.Add(Regex.Escape(word));
            string pattern = @"\b(" + string.Join("|", words) + @")\b";

            return Regex.Replace(text, pattern, match => "<b><color=#" + colors[match.Value] + ">" + match.Value + "</color></b>", RegexOptions.IgnoreCase);
        }

        private static bool BarColor(StatBar[] bars, StatType stat, out Color color)
        {
            foreach (StatBar bar in bars)
            {
                if (bar.Stat != stat || bar.Fill == null) continue;

                Graphic fill = bar.Fill.GetComponent<Graphic>();
                if (fill == null) continue;

                color = fill.color;
                return true;
            }

            color = Color.white;
            return false;
        }
    }
}
