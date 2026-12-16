using UnityEngine;

namespace StarterAssets
{
    public enum StatType
    {
        Health,
        Rest,
        Hunger,
        Thirst,
        PeeNeed,
        PoopNeed,
        Environment,
        Sickness,
        Inspiration,
        Motivation
    }

    public enum ShakeCondition
    {
        Never,
        WhenAtOrAbove,
        WhenAtOrBelow
    }

    /// <summary>
    /// Put this on a UI bar. It listens to one stat on the PlayerStats and sets the width of the Fill image
    /// to match, from 0 (empty) up to the width of the Background (full).
    /// </summary>
    public class StatBar : MonoBehaviour
    {
        [Tooltip("The player stats to show. Found automatically in the scene if left empty")]
        public PlayerStats Stats;
        [Tooltip("Which stat this bar shows")]
        public StatType Stat;
        [Tooltip("The bar's background. Its width is the width of the bar when the stat is full")]
        public RectTransform Background;
        [Tooltip("The part of the bar that grows and shrinks with the stat")]
        public RectTransform Fill;

        [Header("Urgency Shake")]
        [Tooltip("Shake the whole bar (bar and text) to show urgency. Never turns it off for this bar")]
        public ShakeCondition Shake = ShakeCondition.Never;
        [Tooltip("The stat value the shake starts at. With 'When At Or Above' it shakes at this value and over, with 'When At Or Below' at this value and under")]
        [Range(0.0f, 100.0f)] public float ShakeThreshold = 100.0f;
        [Tooltip("How far the bar is thrown from its place, in UI pixels")]
        public float ShakeAmount = 3.0f;
        [Tooltip("How fast the bar shakes. Higher is more frantic")]
        public float ShakeSpeed = 40.0f;
        [Tooltip("Also urgent (shake, sound, vignette, border) while Health is draining because Hunger or Thirst is empty. Meant for the Health bar")]
        public bool UrgentWhileStarvingOrDehydrated = false;

        [Header("Urgency Sound")]
        [Tooltip("Loops while the bar is urgent (shaking), fading in and out. Leave empty for no sound")]
        public AudioClip UrgentLoopSound;
        [Range(0.0f, 1.0f)] public float UrgentSoundVolume = 0.5f;
        [Tooltip("The mixer group the sound plays through. Optional")]
        public UnityEngine.Audio.AudioMixerGroup UrgentSoundGroup;
        [Tooltip("Seconds for the sound to fade in when the bar becomes urgent, and out when it stops")]
        [Min(0.0f)] public float UrgentSoundFadeTime = 0.5f;

        [Header("Urgency Vignette")]
        [Tooltip("A screen overlay (e.g. a full-screen vignette Image) that fades in while the bar is urgent and out after. " +
                 "Its own colour's alpha is ignored; Vignette Max Alpha is used instead. Leave empty for none. " +
                 "Give each bar its own vignette, as two bars sharing one would fight over it")]
        public UnityEngine.UI.Graphic UrgentVignette;
        [Tooltip("How see-through the vignette is when fully faded in. 1 is fully solid")]
        [Range(0.0f, 1.0f)] public float VignetteMaxAlpha = 1.0f;
        [Tooltip("Seconds for the vignette to fade in when the bar becomes urgent")]
        [Min(0.0f)] public float VignetteFadeInTime = 1.5f;
        [Tooltip("Seconds for the vignette to fade out when the bar stops being urgent")]
        [Min(0.0f)] public float VignetteFadeOutTime = 1.0f;

        [Tooltip("Make the vignette throb: it brightens and dims, and swells in and out a little")]
        public bool VignettePulse = false;
        [Tooltip("Pulses per second")]
        [Min(0.0f)] public float VignettePulseSpeed = 1.0f;
        [Tooltip("How much the vignette dims between pulses. 0 doesn't dim, 1 fades out completely")]
        [Range(0.0f, 1.0f)] public float VignettePulseDim = 0.4f;
        [Tooltip("How much the vignette swells on each pulse, as a fraction of its size. Bigger pushes the edges further off screen")]
        [Range(0.0f, 0.5f)] public float VignettePulseSwell = 0.05f;

        [Tooltip("On the Health bar, how many times a second the vignette flashes while the player is burning")]
        [Min(0.0f)] public float BurnFlashesPerSecond = 3.0f;
        [Tooltip("How see-through it gets between flashes. 0 doesn't flash, 1 disappears completely")]
        [Range(0.0f, 1.0f)] public float BurnFlashDim = 0.75f;

        [Tooltip("Make the vignette drift and sway around the screen, for a woozy, queasy feel. It is scaled up a little to hide its edges while it moves")]
        public bool VignetteScroll = false;
        [Tooltip("How fast it drifts around. Low is a slow, seasick wander")]
        [Min(0.0f)] public float VignetteScrollSpeed = 0.3f;
        [Tooltip("How far it drifts from the middle, as a fraction of its size")]
        [Range(0.0f, 0.25f)] public float VignetteScrollDistance = 0.05f;
        [Tooltip("How far it tilts back and forth, in degrees")]
        [Range(0.0f, 15.0f)] public float VignetteScrollTilt = 3.0f;

        [Header("Border")]
        [Tooltip("The border image behind the bar. Its colour shows the bar's state: default, active (ready to use) or urgent")]
        public UnityEngine.UI.Image Border;
        [Tooltip("Border colour when the bar is neither active nor urgent")]
        public Color DefaultBorderColor = new Color(0.4f, 0.4f, 0.4f, 1.0f);
        [Tooltip("Border colour when the bar is active, e.g. a need that is high enough to be used")]
        public Color ActiveBorderColor = Color.white;
        [Tooltip("The border flashes between this colour and Urgent Colour B while the bar is urgent")]
        public Color UrgentBorderColorA = Color.red;
        public Color UrgentBorderColorB = Color.yellow;
        [Tooltip("How many times per second the urgent border flips between its two colours")]
        public float UrgentFlashesPerSecond = 4.0f;

        [Header("Environment Outline (Inspiration and Motivation only)")]
        [Tooltip("The border shows what a spotless or filthy home is doing to this stat. At Environment 0: Inspiration is Gaining, " +
                 "Motivation is Losing. At Environment 100: Motivation is Gaining. The urgent and active colours come first")]
        public bool ShowEnvironmentOutline = true;
        public Color EnvironmentGainingColor = new Color(0.25f, 0.9f, 0.25f, 1.0f);
        public Color EnvironmentLosingColor = Color.red;

        [Header("Active (ready) State")]
        [Tooltip("When the bar counts as active. Urgent (the Urgency Shake settings above) takes priority over active")]
        public ShakeCondition Active = ShakeCondition.Never;
        [Tooltip("The stat value the bar becomes active at")]
        [Range(0.0f, 100.0f)] public float ActiveThreshold = 50.0f;
        [Tooltip("For Pee and Poop bars: use the player's real thresholds from PlayerActions (Pee Start Threshold, Poop Manual Threshold) instead of the settings above, so the border always matches when the action works")]
        public bool ActiveFromPlayerActions = false;

        private RectTransform _rect;
        private Vector2 _basePosition;
        private float _value;
        private bool _shaking;
        private PlayerActions _actions;
        private AudioSource _urgentSource;
        private float _soundFade;   // 0 silent .. 1 full volume
        private float _vignetteFade; // 0 hidden .. 1 fully shown
        private RectTransform _vignetteRect;
        private Vector2 _vignetteBasePosition;
        private Vector3 _vignetteBaseScale;
        private Quaternion _vignetteBaseRotation;

        private void Awake()
        {
            _rect = transform as RectTransform;

            if (UrgentVignette != null)
            {
                // remember where the vignette sits so the effects always move it relative to its own place
                _vignetteRect = UrgentVignette.rectTransform;
                _vignetteBasePosition = _vignetteRect.anchoredPosition;
                _vignetteBaseScale = _vignetteRect.localScale;
                _vignetteBaseRotation = _vignetteRect.localRotation;
            }

            if (UrgentLoopSound != null)
            {
                // its own 2D source, so it never cuts off other sounds on this object
                _urgentSource = gameObject.AddComponent<AudioSource>();
                _urgentSource.clip = UrgentLoopSound;
                _urgentSource.loop = true;
                _urgentSource.playOnAwake = false;
                _urgentSource.spatialBlend = 0.0f;
                _urgentSource.volume = 0.0f;
                _urgentSource.outputAudioMixerGroup = UrgentSoundGroup;
            }

            SetVignetteAlpha(0.0f);
        }

        private void UpdateUrgentSound(bool urgent)
        {
            if (_urgentSource == null) return;

            float step = UrgentSoundFadeTime > 0.0f ? Time.unscaledDeltaTime / UrgentSoundFadeTime : 1.0f;
            _soundFade = Mathf.MoveTowards(_soundFade, urgent ? 1.0f : 0.0f, step);
            _urgentSource.volume = _soundFade * UrgentSoundVolume;

            if (_soundFade > 0.0f && !_urgentSource.isPlaying) _urgentSource.Play();
            else if (_soundFade <= 0.0f && _urgentSource.isPlaying) _urgentSource.Stop();
        }

        private void UpdateVignette(bool urgent)
        {
            if (UrgentVignette == null) return;

            // fire shows it too, whatever the health, and comes up almost at once
            bool burning = Stat == StatType.Health && FireSystem.PlayerBurning;
            float time = burning ? 0.1f : urgent ? VignetteFadeInTime : VignetteFadeOutTime;
            urgent |= burning;
            float step = time > 0.0f ? Time.unscaledDeltaTime / time : 1.0f;
            _vignetteFade = Mathf.MoveTowards(_vignetteFade, urgent ? 1.0f : 0.0f, step);
            if (_vignetteFade <= 0.0f)
            {
                SetVignetteAlpha(0.0f);
                return;
            }

            float now = Time.unscaledTime;
            float alphaScale = 1.0f;
            float scale = 1.0f;
            Vector2 offset = Vector2.zero;
            float tilt = 0.0f;

            if (VignettePulse)
            {
                // 0..1..0 once per pulse, eased so it throbs rather than bouncing
                float pulse = 0.5f - 0.5f * Mathf.Cos(now * VignettePulseSpeed * Mathf.PI * 2.0f);
                alphaScale = 1.0f - VignettePulseDim * (1.0f - pulse);
                scale += VignettePulseSwell * pulse;
            }

            if (burning && BurnFlashDim > 0.0f)
            {
                // in place of the slow throb's dimming, so the flash is clear
                float flash = 0.5f + 0.5f * Mathf.Cos(now * BurnFlashesPerSecond * Mathf.PI * 2.0f);
                alphaScale = 1.0f - BurnFlashDim * (1.0f - flash);
            }

            if (VignetteScroll && _vignetteRect != null)
            {
                // smooth noise, so it wanders instead of moving in an obvious loop
                float t = now * VignetteScrollSpeed;
                Vector2 size = _vignetteRect.rect.size;
                float x = (Mathf.PerlinNoise(t, 10.0f) - 0.5f) * 2.0f;
                float y = (Mathf.PerlinNoise(20.0f, t) - 0.5f) * 2.0f;
                offset = new Vector2(x * size.x, y * size.y) * VignetteScrollDistance;
                tilt = (Mathf.PerlinNoise(t, 30.0f) - 0.5f) * 2.0f * VignetteScrollTilt;

                // grow just enough that the moved and tilted image still covers the whole screen
                float rad = VignetteScrollTilt * Mathf.Deg2Rad;
                float aspect = size.y > 0.0f ? Mathf.Max(size.x / size.y, size.y / size.x) : 1.0f;
                scale *= Mathf.Cos(rad) + Mathf.Sin(rad) * aspect + VignetteScrollDistance * 2.0f;
            }

            if (_vignetteRect != null)
            {
                _vignetteRect.anchoredPosition = _vignetteBasePosition + offset;
                _vignetteRect.localScale = _vignetteBaseScale * scale;
                _vignetteRect.localRotation = _vignetteBaseRotation * Quaternion.Euler(0.0f, 0.0f, tilt);
            }

            SetVignetteAlpha(_vignetteFade, alphaScale);
        }

        private void SetVignetteAlpha(float fade, float alphaScale = 1.0f)
        {
            if (UrgentVignette == null) return;

            // smoothstep, so it eases in and out instead of starting and stopping sharply
            Color c = UrgentVignette.color;
            c.a = Mathf.SmoothStep(0.0f, 1.0f, fade) * VignetteMaxAlpha * alphaScale;
            UrgentVignette.color = c;
            UrgentVignette.enabled = c.a > 0.0f;
        }

        // the value out of 100, for the thresholds. pee and poop can hold more than 100, so for them it's how full they are
        private float Percent => Stats == null ? _value : _value * PlayerStats.MaxValue / Capacity;

        private float Capacity => Stat == StatType.PeeNeed ? Stats.PeeCapacity
                                : Stat == StatType.PoopNeed ? Stats.PoopCapacity
                                : PlayerStats.MaxValue;

        private bool IsUrgent()
        {
            if (UrgentWhileStarvingOrDehydrated && Stats != null && Stats.IsLosingHealthFromNeeds) return true;

            return Shake == ShakeCondition.WhenAtOrAbove ? Percent >= ShakeThreshold
                 : Shake == ShakeCondition.WhenAtOrBelow ? Percent <= ShakeThreshold
                 : false;
        }

        private bool IsActive()
        {
            if (ActiveFromPlayerActions && _actions != null)
            {
                if (Stat == StatType.PeeNeed) return _value > _actions.PeeStartThreshold;
                if (Stat == StatType.PoopNeed) return _actions.CanPoop;
                return false;
            }

            return Active == ShakeCondition.WhenAtOrAbove ? Percent >= ActiveThreshold
                 : Active == ShakeCondition.WhenAtOrBelow ? Percent <= ActiveThreshold
                 : false;
        }

        private bool TryGetEnvironmentColor(out Color color)
        {
            color = DefaultBorderColor;
            if (!ShowEnvironmentOutline || Stats == null) return false;

            bool filthy = Stats.Environment <= PlayerStats.MinValue;
            bool spotless = Stats.Environment >= PlayerStats.MaxValue;

            if (Stat == StatType.Inspiration && filthy) color = EnvironmentGainingColor;
            else if (Stat == StatType.Motivation && filthy) color = EnvironmentLosingColor;
            else if (Stat == StatType.Motivation && spotless) color = EnvironmentGainingColor;
            else return false;

            return true;
        }

        private void UpdateBorder(bool urgent)
        {
            if (Border == null) return;

            if (urgent)
            {
                // flip between the two urgent colours
                bool first = Mathf.Repeat(Time.unscaledTime * UrgentFlashesPerSecond, 1.0f) < 0.5f;
                Border.color = first ? UrgentBorderColorA : UrgentBorderColorB;
            }
            else if (IsActive())
            {
                Border.color = ActiveBorderColor;
            }
            else
            {
                Border.color = TryGetEnvironmentColor(out Color color) ? color : DefaultBorderColor;
            }
        }

        private void LateUpdate()
        {
            bool shouldShake = IsUrgent();
            UpdateBorder(shouldShake);
            UpdateUrgentSound(shouldShake);
            UpdateVignette(shouldShake);

            if (shouldShake)
            {
                if (!_shaking)
                {
                    // remember where the bar belongs so it can be put back
                    _shaking = true;
                    _basePosition = _rect.anchoredPosition;
                }

                // smooth noise on both axes, so it vibrates instead of teleporting around. unscaled so a paused game doesn't freeze it oddly
                float t = Time.unscaledTime * ShakeSpeed;
                float x = (Mathf.PerlinNoise(t, 0.0f) - 0.5f) * 2.0f;
                float y = (Mathf.PerlinNoise(0.0f, t + 100.0f) - 0.5f) * 2.0f;
                _rect.anchoredPosition = _basePosition + new Vector2(x, y) * ShakeAmount;
            }
            else if (_shaking)
            {
                _shaking = false;
                _rect.anchoredPosition = _basePosition;
            }
        }

        private void OnEnable()
        {
            if (Stats == null) Stats = FindFirstObjectByType<PlayerStats>();

            if (Stats == null)
            {
                Debug.LogWarning("StatBar: no PlayerStats found in the scene.", this);
                return;
            }

            _actions = Stats.GetComponent<PlayerActions>();
            Subscribe(true);
            SetFill(GetValue());
        }

        private void OnDisable()
        {
            if (Stats != null) Subscribe(false);

            // a hidden bar shouldn't keep the sound or vignette going
            _soundFade = 0.0f;
            _vignetteFade = 0.0f;
            if (_urgentSource != null) _urgentSource.Stop();
            SetVignetteAlpha(0.0f);

            // don't leave the bar stuck off to the side if it was shaking
            if (_shaking)
            {
                _shaking = false;
                _rect.anchoredPosition = _basePosition;
            }
        }

        private void SetFill(float value)
        {
            _value = value;

            if (Fill == null || Background == null) return;

            float max = Stats != null ? Capacity : PlayerStats.MaxValue;
            float t = Mathf.Clamp01((value - PlayerStats.MinValue) / (max - PlayerStats.MinValue));
            Fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Background.rect.width * t);
        }

        private float GetValue()
        {
            switch (Stat)
            {
                case StatType.Health: return Stats.Health;
                case StatType.Rest: return Stats.Rest;
                case StatType.Hunger: return Stats.Hunger;
                case StatType.Thirst: return Stats.Thirst;
                case StatType.PeeNeed: return Stats.PeeNeed;
                case StatType.PoopNeed: return Stats.PoopNeed;
                case StatType.Environment: return Stats.Environment;
                case StatType.Inspiration: return Stats.Inspiration;
                case StatType.Motivation: return Stats.Motivation;
                default: return Stats.Sickness;
            }
        }

        private void Subscribe(bool subscribe)
        {
            switch (Stat)
            {
                case StatType.Health: Stats.OnHealthChanged -= SetFill; if (subscribe) Stats.OnHealthChanged += SetFill; break;
                case StatType.Rest: Stats.OnRestChanged -= SetFill; if (subscribe) Stats.OnRestChanged += SetFill; break;
                case StatType.Hunger: Stats.OnHungerChanged -= SetFill; if (subscribe) Stats.OnHungerChanged += SetFill; break;
                case StatType.Thirst: Stats.OnThirstChanged -= SetFill; if (subscribe) Stats.OnThirstChanged += SetFill; break;
                case StatType.PeeNeed: Stats.OnPeeNeedChanged -= SetFill; if (subscribe) Stats.OnPeeNeedChanged += SetFill; break;
                case StatType.PoopNeed: Stats.OnPoopNeedChanged -= SetFill; if (subscribe) Stats.OnPoopNeedChanged += SetFill; break;
                case StatType.Environment: Stats.OnEnvironmentChanged -= SetFill; if (subscribe) Stats.OnEnvironmentChanged += SetFill; break;
                case StatType.Inspiration: Stats.OnInspirationChanged -= SetFill; if (subscribe) Stats.OnInspirationChanged += SetFill; break;
                case StatType.Motivation: Stats.OnMotivationChanged -= SetFill; if (subscribe) Stats.OnMotivationChanged += SetFill; break;
                default: Stats.OnSicknessChanged -= SetFill; if (subscribe) Stats.OnSicknessChanged += SetFill; break;
            }
        }
    }
}
