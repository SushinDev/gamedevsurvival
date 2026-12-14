using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StarterAssets
{
    /// <summary>
    /// What being drunk does, going by the player's hidden Drunkenness: slightly drunk (above 0) and fully drunk (Fully Drunk
    /// At and up, on Player Stats) each sway the camera more and blur the view. Fully drunk, using a held item sometimes
    /// throws it instead, and typing at the computer sometimes swaps vowels. Put it on the player, next to Player Stats.
    /// </summary>
    public class DrunkEffects : MonoBehaviour
    {
        [Header("Fully Drunk")]
        [Tooltip("Chance (0 to 1) that pressing use on a held item throws it instead, while fully drunk. 0.25 is 1 in 4")]
        [Range(0.0f, 1.0f)] public float ThrowInsteadOfUseChance = 0.25f;
        [Tooltip("Chance (0 to 1) that each vowel typed at the computer comes out as a different vowel, while fully drunk")]
        [Range(0.0f, 1.0f)] public float VowelSwapChance = 0.3f;

        [Header("Camera Sway")]
        [Tooltip("The player camera's noise, whose gains are turned up. Found in the scene if left empty. Its own gains are the sober sway")]
        public CinemachineBasicMultiChannelPerlin CameraNoise;
        [Tooltip("How much bigger the sway is while slightly drunk, compared to sober")]
        [Min(0.0f)] public float SlightAmplitude = 3.0f;
        [Tooltip("How much faster the sway is while slightly drunk, compared to sober")]
        [Min(0.0f)] public float SlightFrequency = 1.5f;
        [Tooltip("How much bigger the sway is while fully drunk, compared to sober")]
        [Min(0.0f)] public float FullAmplitude = 6.0f;
        [Tooltip("How much faster the sway is while fully drunk, compared to sober")]
        [Min(0.0f)] public float FullFrequency = 2.0f;

        [Header("Blur")]
        [Tooltip("Turn the blur off entirely, e.g. for low-end devices")]
        public bool Blur = true;
        [Tooltip("Slightly drunk: things start to blur this far away, in meters, and are fully blurred from Slight Blur End")]
        [Min(0.0f)] public float SlightBlurStart = 2.0f;
        [Min(0.0f)] public float SlightBlurEnd = 10.0f;
        [Tooltip("Slightly drunk: how strong the blur is at its strongest, 0.5 to 1.5")]
        [Range(0.5f, 1.5f)] public float SlightBlurRadius = 0.75f;
        [Tooltip("Fully drunk: things start to blur this far away, in meters, and are fully blurred from Full Blur End")]
        [Min(0.0f)] public float FullBlurStart = 0.5f;
        [Min(0.0f)] public float FullBlurEnd = 5.0f;
        [Tooltip("Fully drunk: how strong the blur is at its strongest, 0.5 to 1.5")]
        [Range(0.5f, 1.5f)] public float FullBlurRadius = 1.25f;

        [Header("Fading")]
        [Tooltip("How quickly the sway and blur move between sober, slightly and fully drunk. Higher is faster")]
        [Min(0.01f)] public float FadeSpeed = 0.5f;

        /// <summary>The one on the player, or null.</summary>
        public static DrunkEffects Instance { get; private set; }

        private const string Vowels = "aeiou";

        private PlayerStats _stats;
        private float _level;   // 0 sober, 0.5 slightly drunk, 1 fully drunk, eased towards the real one
        private float _soberAmplitude, _soberFrequency;
        private bool _haveSoberSway;

        private Volume _volume;
        private VolumeProfile _profile;
        private DepthOfField _depthOfField;
        private UniversalAdditionalCameraData _cameraData;
        private bool _postWasOn;
        private bool _postForced;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Instance = null; }

        private void Awake()
        {
            Instance = this;
            _stats = GetComponent<PlayerStats>();
        }

        private void Start()
        {
            if (CameraNoise == null) CameraNoise = FindFirstObjectByType<CinemachineBasicMultiChannelPerlin>();
            if (CameraNoise != null)
            {
                _soberAmplitude = CameraNoise.AmplitudeGain;
                _soberFrequency = CameraNoise.FrequencyGain;
                _haveSoberSway = true;
            }

            // already drunk from a save: no fading in
            _level = TargetLevel();
            Apply();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;

            // leave the camera how it was found
            if (_haveSoberSway && CameraNoise != null)
            {
                CameraNoise.AmplitudeGain = _soberAmplitude;
                CameraNoise.FrequencyGain = _soberFrequency;
            }
            SetPostProcessing(false);
            if (_volume != null) Destroy(_volume.gameObject);
            if (_profile != null) Destroy(_profile);
        }

        private float TargetLevel()
        {
            if (_stats == null) return 0.0f;
            if (_stats.IsFullyDrunk) return 1.0f;
            return _stats.IsSlightlyDrunk ? 0.5f : 0.0f;
        }

        private void Update()
        {
            _level = Mathf.MoveTowards(_level, TargetLevel(), FadeSpeed * Time.deltaTime);
            Apply();
        }

        private void Apply()
        {
            // 0 to 1 is sober to slightly drunk, then 1 to 2 is slightly to fully drunk
            float stage = _level * 2.0f;
            float toSlight = Mathf.Clamp01(stage);
            float toFull = Mathf.Clamp01(stage - 1.0f);

            if (_haveSoberSway && CameraNoise != null)
            {
                float amplitude = Mathf.Lerp(Mathf.Lerp(1.0f, SlightAmplitude, toSlight), FullAmplitude, toFull);
                float frequency = Mathf.Lerp(Mathf.Lerp(1.0f, SlightFrequency, toSlight), FullFrequency, toFull);
                CameraNoise.AmplitudeGain = _soberAmplitude * amplitude;
                CameraNoise.FrequencyGain = _soberFrequency * frequency;
            }

            ApplyBlur(Blur ? toSlight : 0.0f, toFull);
        }

        // the blur fades in with the volume's weight, then moves from the slight settings to the full ones
        private void ApplyBlur(float weight, float toFull)
        {
            if (weight <= 0.001f)
            {
                if (_volume != null) _volume.weight = 0.0f;
                SetPostProcessing(false);
                return;
            }

            if (_volume == null) MakeVolume();
            _volume.weight = weight;
            _depthOfField.gaussianStart.value = Mathf.Lerp(SlightBlurStart, FullBlurStart, toFull);
            _depthOfField.gaussianEnd.value = Mathf.Max(_depthOfField.gaussianStart.value + 0.01f, Mathf.Lerp(SlightBlurEnd, FullBlurEnd, toFull));
            _depthOfField.gaussianMaxRadius.value = Mathf.Lerp(SlightBlurRadius, FullBlurRadius, toFull);
            SetPostProcessing(true);
        }

        /// <summary>
        /// A global volume with only the blur in it. The camera normally renders without post-processing, and turning it on
        /// would also turn on the render pipeline's own Tonemapping, Bloom and Vignette, so those are switched off here
        /// to keep everything looking the same apart from the blur.
        /// </summary>
        private void MakeVolume()
        {
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.name = "Drunk Blur";

            _depthOfField = _profile.Add<DepthOfField>(true);
            _depthOfField.mode.value = DepthOfFieldMode.Gaussian;
            _depthOfField.highQualitySampling.value = false;

            _profile.Add<Tonemapping>(true).mode.value = TonemappingMode.None;
            _profile.Add<Bloom>(true).intensity.value = 0.0f;
            _profile.Add<Vignette>(true).intensity.value = 0.0f;

            var holder = new GameObject("Drunk Blur Volume");
            holder.transform.SetParent(transform, false);
            _volume = holder.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 100.0f;
            _volume.sharedProfile = _profile;
        }

        // post-processing is only on while the blur is showing, so being sober costs nothing
        private void SetPostProcessing(bool on)
        {
            if (on && !_postForced)
            {
                Camera camera = Camera.main;
                _cameraData = camera != null ? camera.GetUniversalAdditionalCameraData() : null;
                if (_cameraData == null) return;

                _postWasOn = _cameraData.renderPostProcessing;
                _cameraData.renderPostProcessing = true;
                _postForced = true;
            }
            else if (!on && _postForced)
            {
                if (_cameraData != null) _cameraData.renderPostProcessing = _postWasOn;
                _postForced = false;
            }
        }

        /// <summary>
        /// Rolled each time the player presses use on a held item: true means they fumble it and throw it instead.
        /// Only ever true while fully drunk.
        /// </summary>
        public static bool RollThrowInsteadOfUse()
        {
            DrunkEffects drunk = Instance;
            return drunk != null && drunk._stats != null && drunk._stats.IsFullyDrunk && Random.value < drunk.ThrowInsteadOfUseChance;
        }

        /// <summary>A typed character, with vowels sometimes swapped for a different vowel while fully drunk. Keeps upper case.</summary>
        public static char Slur(char typed)
        {
            DrunkEffects drunk = Instance;
            if (drunk == null || drunk._stats == null || !drunk._stats.IsFullyDrunk) return typed;

            char lower = char.ToLowerInvariant(typed);
            int index = Vowels.IndexOf(lower);
            if (index < 0 || Random.value >= drunk.VowelSwapChance) return typed;

            // any vowel but the one typed
            int other = (index + Random.Range(1, Vowels.Length)) % Vowels.Length;
            char swapped = Vowels[other];
            return char.IsUpper(typed) ? char.ToUpperInvariant(swapped) : swapped;
        }
    }
}
