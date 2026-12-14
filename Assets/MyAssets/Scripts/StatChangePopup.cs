using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Shows a stat changing on the HUD: a "+40 Inspiration" that pops up beside that stat's bar, drifts up and fades,
    /// with a sound. Put it on the HUD canvas, then call StatChangePopup.Show(StatType.Inspiration, 40) from anywhere.
    /// It only shows what it's told to, so each place that changes a stat decides whether it's worth a popup. Used for sudden
    /// changes only (a letter mailed, a rat killed, an idea locked in), never for eating, bodily needs, sleep or stats ticking.
    /// </summary>
    public class StatChangePopup : MonoBehaviour
    {
        public static StatChangePopup Instance { get; private set; }

        [Tooltip("Where the popup sits, from the top left of the stat's bar")]
        public Vector2 Offset = new Vector2(176.0f, -8.0f);
        [Tooltip("{amount} is the change, like +40, and {stat} is the stat's name")]
        public string Format = "{amount} {stat}";
        [Tooltip("Changes smaller than this (either way) don't pop up, like a stat that was nearly full only going up a little")]
        [Min(0.0f)] public float MinimumChange = 10.0f;
        [Min(1.0f)] public float FontSize = 20.0f;
        public Color GainColor = new Color(0.55f, 1.0f, 0.55f);
        public Color LossColor = new Color(1.0f, 0.45f, 0.4f);

        [Header("Motion")]
        [Tooltip("Seconds it stays before it's gone")]
        [Min(0.1f)] public float Duration = 1.6f;
        [Tooltip("How far it drifts up while it fades, in UI pixels")]
        public float Rise = 22.0f;
        [Tooltip("How big it starts, shrinking back to normal")]
        [Min(1.0f)] public float PopScale = 1.4f;

        [Header("Sounds")]
        [Tooltip("Plays the popup sounds. Found on this object if left empty")]
        public AudioSource Audio;
        public SoundEvent GainSound = new SoundEvent();
        public SoundEvent LossSound = new SoundEvent();

        private class Popup
        {
            public RectTransform Rect;
            public TMP_Text Text;
            public Vector2 Start;
            public Color Color;
            public float Age;
        }

        private readonly List<Popup> _popups = new List<Popup>();
        private readonly Dictionary<StatType, StatBar> _bars = new Dictionary<StatType, StatBar>();

        private void Awake()
        {
            Instance = this;
            if (Audio == null) Audio = GetComponent<AudioSource>();
        }

        private void Start() => SoundManager.Route(Audio, SoundGroup.Player);

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Pops up a change next to a stat's bar, like +40 Inspiration. Does nothing if there's no popup on the HUD.</summary>
        /// <summary>always: shows it even if it's smaller than Minimum Change, for small changes that still matter (like a gunshot).
        /// silent: no gain or loss sound, for popups that come thick and fast (like an automatic gun).
        /// exact: shows a decimal, like +2.5, instead of rounding to a whole number</summary>
        public static void Show(StatType stat, float amount, bool always = false, bool silent = false, bool exact = false)
        {
            if (Instance != null) Instance.ShowChange(stat, amount, always, silent, exact);
        }

        /// <summary>Pops up how far a stat really moved since 'before', which can be less than asked for if it hit the top or bottom.</summary>
        public static void ShowSince(PlayerStats stats, StatType stat, float before, bool always = false, bool silent = false, bool exact = false)
        {
            if (stats != null) Show(stat, stats.Get(stat) - before, always, silent, exact);
        }

        public void ShowChange(StatType stat, float amount, bool always = false, bool silent = false, bool exact = false)
        {
            if (Mathf.Approximately(amount, 0.0f) || (!always && Mathf.Abs(amount) < MinimumChange)) return;

            StatBar bar = BarFor(stat);
            RectTransform anchor = bar != null ? (RectTransform)bar.transform : (RectTransform)transform;
            TMP_Text font = bar != null ? bar.GetComponentInChildren<TMP_Text>(true) : null;

            GameObject made = new GameObject("Stat Popup", typeof(RectTransform));
            made.layer = gameObject.layer;
            RectTransform rect = (RectTransform)made.transform;
            rect.SetParent(anchor.parent != null ? anchor.parent : transform, false);
            rect.anchorMin = rect.anchorMax = anchor.anchorMin;
            rect.pivot = new Vector2(0.0f, 0.5f);
            rect.sizeDelta = new Vector2(220.0f, 30.0f);
            Vector2 start = anchor.anchoredPosition + Offset;
            rect.anchoredPosition = start;

            TextMeshProUGUI text = made.AddComponent<TextMeshProUGUI>();
            if (font != null) { text.font = font.font; text.fontSharedMaterial = font.fontSharedMaterial; }
            text.fontSize = FontSize;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            bool gain = amount > 0.0f;
            text.color = gain ? GainColor : LossColor;
            text.text = Format
                .Replace("{amount}", (gain ? "+" : "-") + (exact ? Mathf.Abs(amount).ToString("0.#")
                                                                 : Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(amount))).ToString()))
                .Replace("{stat}", NameOf(stat));

            _popups.Add(new Popup { Rect = rect, Text = text, Start = start, Color = text.color });
            if (!silent) SoundManager.Play(Audio, gain ? GainSound : LossSound, this, gain ? "Gain Sound" : "Loss Sound");
        }

        private void Update()
        {
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                Popup popup = _popups[i];
                if (popup.Rect == null) { _popups.RemoveAt(i); continue; }

                popup.Age += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(popup.Age / Duration);

                popup.Rect.anchoredPosition = popup.Start + Vector2.up * (Rise * Mathf.SmoothStep(0.0f, 1.0f, k));
                float pop = Mathf.Clamp01(popup.Age / 0.2f);
                popup.Rect.localScale = Vector3.one * Mathf.Lerp(PopScale, 1.0f, Mathf.SmoothStep(0.0f, 1.0f, pop));
                float fade = Mathf.Clamp01((k - 0.6f) / 0.4f);
                popup.Text.color = new Color(popup.Color.r, popup.Color.g, popup.Color.b, popup.Color.a * (1.0f - fade));

                if (k >= 1.0f)
                {
                    Destroy(popup.Rect.gameObject);
                    _popups.RemoveAt(i);
                }
            }
        }

        private StatBar BarFor(StatType stat)
        {
            if (_bars.TryGetValue(stat, out StatBar bar) && bar != null) return bar;

            foreach (StatBar found in FindObjectsByType<StatBar>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (found.Stat == stat) { _bars[stat] = found; return found; }
            }
            return null;
        }

        private static string NameOf(StatType stat)
        {
            switch (stat)
            {
                case StatType.PeeNeed: return "Pee Need";
                case StatType.PoopNeed: return "Poop Need";
                default: return stat.ToString();
            }
        }
    }
}
