using System;
using UnityEngine;

namespace StarterAssets
{
    public enum DisplayModeSetting { Borderless, Fullscreen, Windowed }
    public enum ShadowSetting { Off, Low, Medium, High }

    /// <summary>
    /// The player's settings: graphics, controls and sound. Kept on this computer (in PlayerPrefs), not in the save file,
    /// so they stay the same whichever game is loaded and survive erasing the save. Changing one fires OnChanged, and the
    /// SettingsApplier puts it into effect. Defaults are set here.
    /// </summary>
    public static class GameSettings
    {
        private const string Prefix = "Settings.";

        // ---------- defaults ----------

        public const DisplayModeSetting DefaultDisplayMode = DisplayModeSetting.Borderless;
        public const bool DefaultVSync = true;
        public const int DefaultFrameCap = 0; // 0 is no cap
        public const float DefaultRenderScale = 1.0f;
        public const ShadowSetting DefaultShadows = ShadowSetting.Medium;
        public const int DefaultAntiAliasing = 1; // 1 is off, then 2, 4, 8 samples
        public const bool DefaultAmbientOcclusion = true;
        public const float DefaultFieldOfView = 0.0f; // 0 is the camera's own, as set in the scene
        public const bool DefaultShowFps = false;
        public const float DefaultMouseSensitivity = 1.0f;
        public const bool DefaultInvertY = false;
        public const float DefaultControllerSensitivity = 1.0f;
        public const float DefaultVolume = 1.0f;

        /// <summary>
        /// True when the game is running in a web browser. The browser owns the window there, so display mode, resolution,
        /// VSync and the frame limit don't apply, and the game can't quit itself.
        /// </summary>
        public static bool IsWeb => Application.platform == RuntimePlatform.WebGLPlayer;

        /// <summary>Fires whenever any setting changes.</summary>
        public static event Action OnChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { OnChanged = null; }

        // ---------- graphics ----------

        public static DisplayModeSetting DisplayMode { get => (DisplayModeSetting)GetInt("DisplayMode", (int)DefaultDisplayMode); set => SetInt("DisplayMode", (int)value); }

        /// <summary>The screen resolution, or 0 x 0 for the screen's own.</summary>
        public static int ResolutionWidth { get => GetInt("ResolutionWidth", 0); set => SetInt("ResolutionWidth", value); }
        public static int ResolutionHeight { get => GetInt("ResolutionHeight", 0); set => SetInt("ResolutionHeight", value); }

        public static bool VSync { get => GetBool("VSync", DefaultVSync); set => SetBool("VSync", value); }

        /// <summary>Most frames per second while VSync is off. 0 is no limit.</summary>
        public static int FrameCap { get => GetInt("FrameCap", DefaultFrameCap); set => SetInt("FrameCap", value); }

        /// <summary>The 3D view's resolution as a share of the screen's, 0.5 to 1. Lower runs faster but looks softer.</summary>
        public static float RenderScale { get => GetFloat("RenderScale", DefaultRenderScale); set => SetFloat("RenderScale", Mathf.Clamp(value, 0.5f, 1.0f)); }

        public static ShadowSetting Shadows { get => (ShadowSetting)GetInt("Shadows", (int)DefaultShadows); set => SetInt("Shadows", (int)value); }

        /// <summary>MSAA samples: 1 (off), 2, 4 or 8.</summary>
        public static int AntiAliasing { get => GetInt("AntiAliasing", DefaultAntiAliasing); set => SetInt("AntiAliasing", value); }

        public static bool AmbientOcclusion { get => GetBool("AmbientOcclusion", DefaultAmbientOcclusion); set => SetBool("AmbientOcclusion", value); }

        /// <summary>Vertical field of view in degrees, or 0 for the camera's own.</summary>
        public static float FieldOfView { get => GetFloat("FieldOfView", DefaultFieldOfView); set => SetFloat("FieldOfView", value); }

        public static bool ShowFps { get => GetBool("ShowFps", DefaultShowFps); set => SetBool("ShowFps", value); }

        // ---------- controls ----------

        /// <summary>Multiplies how fast the mouse turns the view. 1 is normal.</summary>
        public static float MouseSensitivity { get => GetFloat("MouseSensitivity", DefaultMouseSensitivity); set => SetFloat("MouseSensitivity", Mathf.Clamp(value, 0.05f, 5.0f)); }

        public static bool InvertY { get => GetBool("InvertY", DefaultInvertY); set => SetBool("InvertY", value); }

        /// <summary>Multiplies how fast a controller's stick turns the view. 1 is normal.</summary>
        public static float ControllerSensitivity { get => GetFloat("ControllerSensitivity", DefaultControllerSensitivity); set => SetFloat("ControllerSensitivity", Mathf.Clamp(value, 0.05f, 5.0f)); }

        /// <summary>Shows the on screen controls. Starts on for phones and tablets.</summary>
        public static bool TouchControls { get => GetBool("TouchControls", IsTouchDevice); set => SetBool("TouchControls", value); }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern int GameDevIsTouchFirst();
#endif

        /// <summary>True on a phone or tablet, including in its browser.</summary>
        public static bool IsTouchDevice
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return Application.isMobilePlatform || GameDevIsTouchFirst() != 0;
#else
                return Application.isMobilePlatform;
#endif
            }
        }

        // ---------- sound (0 to 1) ----------

        public static float MasterVolume { get => GetFloat("MasterVolume", DefaultVolume); set => SetFloat("MasterVolume", Mathf.Clamp01(value)); }
        public static float MusicVolume { get => GetFloat("MusicVolume", DefaultVolume); set => SetFloat("MusicVolume", Mathf.Clamp01(value)); }
        public static float EffectsVolume { get => GetFloat("EffectsVolume", DefaultVolume); set => SetFloat("EffectsVolume", Mathf.Clamp01(value)); }
        public static float AmbienceVolume { get => GetFloat("AmbienceVolume", DefaultVolume); set => SetFloat("AmbienceVolume", Mathf.Clamp01(value)); }

        // -------------------------------------

        /// <summary>Puts every setting back to its default.</summary>
        public static void ResetAll()
        {
            foreach (string key in new[]
            {
                "DisplayMode", "ResolutionWidth", "ResolutionHeight", "VSync", "FrameCap", "RenderScale", "Shadows", "AntiAliasing",
                "AmbientOcclusion", "FieldOfView", "ShowFps", "MouseSensitivity", "InvertY", "ControllerSensitivity", "TouchControls",
                "MasterVolume", "MusicVolume", "EffectsVolume", "AmbienceVolume",
            })
            {
                PlayerPrefs.DeleteKey(Prefix + key);
            }

            PlayerPrefs.Save();
            OnChanged?.Invoke();
        }

        /// <summary>Writes the settings to disk. Called when the settings screen closes.</summary>
        public static void Save() => PlayerPrefs.Save();

        private static int GetInt(string key, int fallback) => PlayerPrefs.GetInt(Prefix + key, fallback);
        private static float GetFloat(string key, float fallback) => PlayerPrefs.GetFloat(Prefix + key, fallback);
        private static bool GetBool(string key, bool fallback) => PlayerPrefs.GetInt(Prefix + key, fallback ? 1 : 0) != 0;

        private static void SetInt(string key, int value)
        {
            PlayerPrefs.SetInt(Prefix + key, value);
            OnChanged?.Invoke();
        }

        private static void SetFloat(string key, float value)
        {
            PlayerPrefs.SetFloat(Prefix + key, value);
            OnChanged?.Invoke();
        }

        private static void SetBool(string key, bool value) => SetInt(key, value ? 1 : 0);
    }
}
