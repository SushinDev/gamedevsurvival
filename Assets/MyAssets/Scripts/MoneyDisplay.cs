using TMPro;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Shows the player's money on the HUD. Whenever it changes, the number pops (scales up and back down quickly),
    /// flashes green or red, and plays the Money Added or Money Deducted sound. ShowNote puts a short line next to it
    /// saying why, like rent, which fades away after a few seconds.
    /// </summary>
    public class MoneyDisplay : MonoBehaviour
    {
        [Tooltip("The text that shows the money. Found on this object if left empty")]
        public TMP_Text Text;
        [Tooltip("{0} is the amount. Debt gets a minus in front of it all, like -$25.00")]
        public string Format = "${0:#,0.00}";
        [Tooltip("The money's colour while the player is in debt")]
        public Color DebtColor = new Color(1.0f, 0.35f, 0.3f);
        [Tooltip("The player's stats. Found in the scene if left empty")]
        public PlayerStats Stats;

        [Header("Pop")]
        [Tooltip("How big the money gets at the top of the pop, compared to normal")]
        [Min(1.0f)] public float PopScale = 1.35f;
        [Tooltip("Seconds for the whole pop, up and back down")]
        [Min(0.01f)] public float PopTime = 0.3f;
        [Tooltip("The money flashes this colour as it goes up")]
        public Color GainColor = new Color(0.45f, 1.0f, 0.45f);
        [Tooltip("The money flashes this colour as it goes down")]
        public Color LossColor = new Color(1.0f, 0.4f, 0.35f);

        [Header("Note")]
        [Tooltip("Optional. A line next to the money saying why it changed")]
        public TMP_Text Note;
        [Tooltip("{amount} is the change, like -$25.00, and {reason} is why")]
        public string NoteFormat = "{amount}  {reason}";
        [Tooltip("Seconds the note stays before fading")]
        [Min(0.0f)] public float NoteTime = 3.0f;
        [Min(0.01f)] public float NoteFadeTime = 0.6f;

        [Header("Sounds")]
        [Tooltip("Plays the money sounds. Found on this object if left empty")]
        public AudioSource Audio;
        public SoundEvent MoneyAddedSound = new SoundEvent();
        public SoundEvent MoneyDeductedSound = new SoundEvent();

        private float _shown;
        private bool _started;
        private float _popTimer = -1.0f;
        private Color _popColor;
        private Color _baseColor;
        private Vector3 _baseScale;
        private float _noteTimer = -1.0f;
        private Color _noteColor;

        private void Awake()
        {
            if (Text == null) Text = GetComponent<TMP_Text>();
            if (Audio == null) Audio = GetComponent<AudioSource>();
            if (Text != null)
            {
                _baseColor = Text.color;
                _baseScale = Text.rectTransform.localScale;
            }
            if (Note != null)
            {
                _noteColor = Note.color;
                Note.text = "";
            }
        }

        private void Start()
        {
            if (Stats == null) Stats = FindFirstObjectByType<PlayerStats>();
            SoundManager.Route(Audio, SoundGroup.Player);

            // the money the game starts with just shows, without a pop
            _shown = Stats != null ? Stats.Money : 0.0f;
            Show(_shown);
            _started = true;
        }

        private void Update()
        {
            if (Stats == null || Text == null) return;

            // read every frame rather than on the change event, so several changes in one frame make one pop
            float money = Stats.Money;
            if (_started && !Mathf.Approximately(money, _shown))
            {
                bool gained = money > _shown;
                _shown = money;
                Show(money);
                Pop(gained);
            }

            Animate();
        }

        private Color _normalColor;
        private bool _normalColorSet;

        private void Show(float money)
        {
            if (Text == null) return;
            Text.text = PlayerStats.Dollars(money, Format);

            // red while in debt. the pop flashes from (and back to) this colour
            if (!_normalColorSet) { _normalColor = _baseColor; _normalColorSet = true; }
            _baseColor = money < 0.0f ? DebtColor : _normalColor;
            if (_popTimer < 0.0f) Text.color = _baseColor;
        }

        private void Pop(bool gained)
        {
            _popTimer = 0.0f;
            _popColor = gained ? GainColor : LossColor;
            SoundManager.Play(Audio, gained ? MoneyAddedSound : MoneyDeductedSound, this, gained ? "Money Added Sound" : "Money Deducted Sound");
        }

        private void Animate()
        {
            if (_popTimer >= 0.0f)
            {
                _popTimer += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(_popTimer / PopTime);

                // straight up, then eases back down
                float bump = k < 0.3f ? k / 0.3f : 1.0f - Mathf.SmoothStep(0.0f, 1.0f, (k - 0.3f) / 0.7f);
                Text.rectTransform.localScale = _baseScale * Mathf.Lerp(1.0f, PopScale, bump);
                Text.color = Color.Lerp(_baseColor, _popColor, bump);

                if (k >= 1.0f)
                {
                    _popTimer = -1.0f;
                    Text.rectTransform.localScale = _baseScale;
                    Text.color = _baseColor;
                }
            }

            if (Note != null && _noteTimer >= 0.0f)
            {
                _noteTimer += Time.unscaledDeltaTime;
                float fade = Mathf.Clamp01((_noteTimer - NoteTime) / NoteFadeTime);
                Note.color = new Color(_noteColor.r, _noteColor.g, _noteColor.b, _noteColor.a * (1.0f - fade));

                if (fade >= 1.0f)
                {
                    _noteTimer = -1.0f;
                    Note.text = "";
                }
            }
        }

        /// <summary>Shows why the money changed next to it, like rent. Amount is the change: negative for money taken.</summary>
        public void ShowNote(string reason, float amount)
        {
            if (Note == null) return;

            string sign = amount < 0.0f ? "-" : "+";
            Note.text = NoteFormat
                .Replace("{amount}", sign + string.Format("${0:#,0.00}", Mathf.Abs(amount)))
                .Replace("{reason}", reason);
            Note.color = _noteColor;
            _noteTimer = 0.0f;
        }
    }
}
