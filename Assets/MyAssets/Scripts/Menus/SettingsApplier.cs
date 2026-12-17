using System.Reflection;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StarterAssets
{
    /// <summary>
    /// Puts the player's settings (GameSettings) into effect: screen, graphics, mouse and volume. Applies them all when the
    /// game starts and again whenever one changes. Lives on the pause menu.
    /// The graphics are changed on a copy of the render pipeline asset, so playing in the editor never changes the
    /// project's own settings, and anything else it changes is put back when play stops.
    /// </summary>
    [DefaultExecutionOrder(-800)]
    public class SettingsApplier : MonoBehaviour
    {
        [Header("Sound")]
        [Tooltip("The game's mixer. Its volume sliders are the exposed parameters named below")]
        public AudioMixer Mixer;
        public string MasterParameter = "MasterVolume";
        public string MusicParameter = "MusicVolume";
        [Tooltip("Every group the Sound Effects slider turns up and down")]
        public string[] EffectsParameters = { "EffectsVolume", "ComputerVolume", "UIVolume" };
        public string AmbienceParameter = "AmbienceVolume";

        [Header("Graphics")]
        [Tooltip("The ambient occlusion feature on the renderer, switched by the Ambient Occlusion setting")]
        public ScriptableRendererFeature AmbientOcclusionFeature;
        [Tooltip("The frames-per-second counter, shown by the Show FPS setting")]
        public GameObject FpsCounter;
        [Tooltip("What the Field Of View setting shows where there's no player camera, like the start menu. Match the player camera")]
        public float FieldOfViewWithoutCamera = 40.0f;

        /// <summary>The player camera's field of view as set in the scene, used when the setting is left at its default.</summary>
        public static float SceneFieldOfView { get; private set; } = 60.0f;
        /// <summary>The camera the player looks through while walking around.</summary>
        public static CinemachineCamera PlayerCamera { get; private set; }

        private UniversalRenderPipelineAsset _asset;
        private RenderPipelineAsset _originalQualityAsset;
        private int _originalVSync;
        private int _originalFrameRate;
        private bool _originalAmbientOcclusion;

        // a stick pushed all the way turns this much of the mouse's base speed, so 1x on the slider isn't too twitchy
        private const float StickTurnScale = 0.6f;

        private FirstPersonController _controller;
        private UnityEngine.InputSystem.PlayerInput _playerInput;
        private float _baseRotationSpeed = 1.0f;
        private CinemachineCamera _playerCamera;

        private DisplayModeSetting _appliedMode = (DisplayModeSetting)(-1);
        private int _appliedWidth = -1, _appliedHeight = -1;

        private void Awake()
        {
            _originalVSync = QualitySettings.vSyncCount;
            _originalFrameRate = Application.targetFrameRate;
            if (AmbientOcclusionFeature != null) _originalAmbientOcclusion = AmbientOcclusionFeature.isActive;

            // a copy of the pipeline asset to change, so the real one is left alone
            _originalQualityAsset = QualitySettings.renderPipeline;
            UniversalRenderPipelineAsset current = (_originalQualityAsset != null ? _originalQualityAsset : GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;
            if (current != null)
            {
                _asset = Instantiate(current);
                _asset.name = current.name + " (settings)";
                QualitySettings.renderPipeline = _asset;
            }

            _controller = FindFirstObjectByType<FirstPersonController>();
            if (_controller != null) _baseRotationSpeed = _controller.RotationSpeed;
            _playerCamera = FindPlayerCamera();
            PlayerCamera = _playerCamera;
            SceneFieldOfView = _playerCamera != null ? _playerCamera.Lens.FieldOfView : FieldOfViewWithoutCamera;

            if (_controller != null) _playerInput = _controller.GetComponent<UnityEngine.InputSystem.PlayerInput>();

            GameSettings.OnChanged += ApplyAll;
            InputMode.Changed += MatchControls;
        }

        // the player input only changes over by itself on a button press. this keeps it in step with the prompts, so
        // moving the mouse after using a controller turns the view straight away
        private void MatchControls()
        {
            if (_playerInput == null || !_playerInput.isActiveAndEnabled) return;

            // the touch buttons are a controller as far as the player input goes
            if (InputMode.IsTouch)
            {
                if (TouchControls.Pad != null) _playerInput.SwitchCurrentControlScheme("Gamepad", TouchControls.Pad);
                return;
            }

            string scheme = InputMode.IsController ? "Gamepad" : "KeyboardMouse";
            // coming off the touch buttons onto a real controller keeps the scheme but changes the device
            bool onTouchPad = false;
            foreach (UnityEngine.InputSystem.InputDevice device in _playerInput.devices) onTouchPad |= device == TouchControls.Pad;
            if (_playerInput.currentControlScheme == scheme && !onTouchPad) return;

            if (InputMode.IsController) _playerInput.SwitchCurrentControlScheme(scheme, UnityEngine.InputSystem.Gamepad.current);
            else if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Mouse.current != null)
                _playerInput.SwitchCurrentControlScheme(scheme, UnityEngine.InputSystem.Keyboard.current, UnityEngine.InputSystem.Mouse.current);
        }

        // the mixer ignores volumes set before its first frame, so everything is applied here
        private void Start()
        {
            ApplyAll();
            if (InputMode.IsTouch) MatchControls();
        }

        private void OnDestroy()
        {
            GameSettings.OnChanged -= ApplyAll;
            InputMode.Changed -= MatchControls;

            // put back what would otherwise stay changed in the project after play stops
            QualitySettings.vSyncCount = _originalVSync;
            Application.targetFrameRate = _originalFrameRate;
            if (AmbientOcclusionFeature != null) AmbientOcclusionFeature.SetActive(_originalAmbientOcclusion);
            if (_asset != null)
            {
                QualitySettings.renderPipeline = _originalQualityAsset;
                Destroy(_asset);
            }
        }

        /// <summary>Puts every setting into effect.</summary>
        public void ApplyAll()
        {
            // in a browser the page sets the size and pace: the game just draws once per browser frame
            if (GameSettings.IsWeb)
            {
                Application.targetFrameRate = -1;
            }
            else
            {
                ApplyDisplay();
                QualitySettings.vSyncCount = GameSettings.VSync ? 1 : 0;
                Application.targetFrameRate = !GameSettings.VSync && GameSettings.FrameCap > 0 ? GameSettings.FrameCap : -1;
            }

            if (_asset != null)
            {
                _asset.renderScale = GameSettings.RenderScale;
                _asset.msaaSampleCount = Mathf.ClosestPowerOfTwo(Mathf.Clamp(GameSettings.AntiAliasing, 1, 8));
                ApplyShadows(GameSettings.Shadows);
            }

            if (AmbientOcclusionFeature != null) AmbientOcclusionFeature.SetActive(GameSettings.AmbientOcclusion);
            if (FpsCounter != null) FpsCounter.SetActive(GameSettings.ShowFps);

            if (_playerCamera != null)
            {
                LensSettings lens = _playerCamera.Lens;
                lens.FieldOfView = GameSettings.FieldOfView > 0.0f ? GameSettings.FieldOfView : SceneFieldOfView;
                _playerCamera.Lens = lens;
            }

            if (_controller != null)
            {
                _controller.RotationSpeed = _baseRotationSpeed * GameSettings.MouseSensitivity;
                _controller.StickRotationSpeed = _baseRotationSpeed * StickTurnScale * GameSettings.ControllerSensitivity;
            }
            StarterAssetsInputs.InvertY = GameSettings.InvertY;

            SetVolume(MasterParameter, GameSettings.MasterVolume);
            SetVolume(MusicParameter, GameSettings.MusicVolume);
            foreach (string parameter in EffectsParameters) SetVolume(parameter, GameSettings.EffectsVolume);
            SetVolume(AmbienceParameter, GameSettings.AmbienceVolume);
        }

        // only when it actually changes, so moving a slider doesn't make the screen flicker
        private void ApplyDisplay()
        {
            DisplayModeSetting mode = GameSettings.DisplayMode;
            int width = GameSettings.ResolutionWidth, height = GameSettings.ResolutionHeight;
            if (mode == _appliedMode && width == _appliedWidth && height == _appliedHeight) return;

            _appliedMode = mode;
            _appliedWidth = width;
            _appliedHeight = height;

            FullScreenMode screenMode = mode == DisplayModeSetting.Fullscreen ? FullScreenMode.ExclusiveFullScreen
                                      : mode == DisplayModeSetting.Windowed ? FullScreenMode.Windowed
                                      : FullScreenMode.FullScreenWindow;

            if (width <= 0 || height <= 0)
            {
                width = Screen.currentResolution.width;
                height = Screen.currentResolution.height;
            }

#if !UNITY_EDITOR
            Screen.SetResolution(width, height, screenMode);
#endif
        }

        private void ApplyShadows(ShadowSetting shadows)
        {
            switch (shadows)
            {
                case ShadowSetting.Off:
                    _asset.shadowDistance = 0.0f;
                    break;
                case ShadowSetting.Low:
                    _asset.shadowDistance = 15.0f;
                    _asset.shadowCascadeCount = 1;
                    _asset.mainLightShadowmapResolution = 1024;
                    _asset.additionalLightsShadowmapResolution = 1024;
                    SetSoftShadows(false);
                    break;
                case ShadowSetting.Medium:
                    _asset.shadowDistance = 25.0f;
                    _asset.shadowCascadeCount = 2;
                    _asset.mainLightShadowmapResolution = 2048;
                    _asset.additionalLightsShadowmapResolution = 2048;
                    SetSoftShadows(true);
                    break;
                default:
                    _asset.shadowDistance = 35.0f;
                    _asset.shadowCascadeCount = 2;
                    _asset.mainLightShadowmapResolution = 4096;
                    _asset.additionalLightsShadowmapResolution = 4096;
                    SetSoftShadows(true);
                    break;
            }
        }

        // soft shadows can only be switched from inside URP, so it's done by name
        private static readonly FieldInfo SoftShadowsField = typeof(UniversalRenderPipelineAsset).GetField("m_SoftShadowsSupported", BindingFlags.Instance | BindingFlags.NonPublic);

        private void SetSoftShadows(bool on)
        {
            if (SoftShadowsField != null) SoftShadowsField.SetValue(_asset, on);
        }

        private void SetVolume(string parameter, float volume)
        {
            if (Mixer == null || string.IsNullOrEmpty(parameter)) return;
            // the mixer works in decibels: full volume is 0, and -80 is silent
            float decibels = volume > 0.0001f ? Mathf.Log10(volume) * 20.0f : -80.0f;
            Mixer.SetFloat(parameter, decibels);
        }

        // the camera that follows the player's head
        private CinemachineCamera FindPlayerCamera()
        {
            Transform target = _controller != null && _controller.CinemachineCameraTarget != null ? _controller.CinemachineCameraTarget.transform : null;
            CinemachineCamera fallback = null;

            foreach (CinemachineCamera cam in FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (target != null && (cam.Follow == target || cam.LookAt == target)) return cam;
                if (fallback == null && cam.name.Contains("Player")) fallback = cam;
            }

            return fallback;
        }
    }
}
