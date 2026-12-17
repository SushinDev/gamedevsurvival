using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>
    /// The settings screen: Graphics, Controls and Sound tabs, filled from GameSettings and writing back to it as each
    /// row is changed (the SettingsApplier puts them into effect straight away). Reset puts everything back to default.
    /// </summary>
    public class SettingsMenu : MonoBehaviour
    {
        [Header("Tabs")]
        public Button GraphicsTab;
        public Button ControlsTab;
        public Button SoundTab;
        public Button DataTab;
        public GameObject GraphicsPage;
        public GameObject ControlsPage;
        public GameObject SoundPage;
        public GameObject DataPage;
        [Tooltip("The tab button's colour while its page is showing, and while it isn't")]
        public Color TabSelected = new Color(0.95f, 0.75f, 0.3f, 1.0f);
        public Color TabNormal = new Color(0.22f, 0.22f, 0.26f, 1.0f);

        [Header("Graphics")]
        public OptionRow DisplayMode;
        public OptionRow Resolution;
        public OptionRow VSync;
        public OptionRow FrameCap;
        public SliderRow RenderScale;
        public OptionRow Shadows;
        public OptionRow AntiAliasing;
        public OptionRow AmbientOcclusion;
        public SliderRow FieldOfView;
        public OptionRow ShowFps;

        [Header("Controls")]
        public SliderRow MouseSensitivity;
        public OptionRow InvertY;
        public SliderRow ControllerSensitivity;
        public OptionRow TouchControlsRow;
        [Tooltip("Lists the keys, read from the player's controls")]
        public TMP_Text KeyList;
        [Tooltip("The player's controls, for listing the keys where there's no player, like the start menu")]
        public InputActionAsset Controls;

        [Header("Sound")]
        public SliderRow MasterVolume;
        public SliderRow MusicVolume;
        public SliderRow EffectsVolume;
        public SliderRow AmbienceVolume;

        [Header("Data")]
        [Tooltip("Erases the saved game and restarts. Pressed twice")]
        public Button EraseProgressButton;
        [Tooltip("Erases the words the player has written and restarts. Pressed twice")]
        public Button EraseWordsButton;
        [Tooltip("Shows where the saved files are. Only on a computer: hidden in a browser and on phones and tablets")]
        public Button OpenSaveFolderButton;
        public string EraseConfirmText = "Press again to erase";
        [Min(0.5f)] public float EraseConfirmSeconds = 3.0f;

        [Header("Bottom")]
        public Button ResetButton;
        public Button BackButton;

        /// <summary>Fires when Back is pressed.</summary>
        public event Action OnBack;

        private static readonly string[] OnOff = { "Off", "On" };
        private static readonly string[] DisplayModes = { "Borderless", "Fullscreen", "Windowed" };
        private static readonly int[] FrameCaps = { 30, 60, 120, 144, 240, 0 };
        private static readonly string[] FrameCapNames = { "30", "60", "120", "144", "240", "Unlimited" };
        private static readonly string[] ShadowNames = { "Off", "Low", "Medium", "High" };
        private static readonly int[] AntiAliasingSamples = { 1, 2, 4, 8 };
        private static readonly string[] AntiAliasingNames = { "Off", "2x", "4x", "8x" };

        private readonly List<Vector2Int> _resolutions = new List<Vector2Int>();
        private bool _wired;

        // the erase button waiting for its second press
        private Button _armed;
        private string _armedWords;
        private float _armedUntil;

        private void Awake()
        {
            Wire();
            if (GameSettings.IsWeb) HideDesktopOnlyRows();
            // a browser keeps saves inside itself and a phone hides them, so there is no folder to show
            if (OpenSaveFolderButton != null) OpenSaveFolderButton.gameObject.SetActive(!GameSettings.IsWeb && !GameSettings.IsTouchDevice);
        }

        // these do nothing in a browser: it owns the window, and the web quality level's renderer has no ambient occlusion
        private void HideDesktopOnlyRows()
        {
            foreach (Component row in new Component[] { DisplayMode, Resolution, VSync, FrameCap, AmbientOcclusion })
            {
                if (row != null) row.gameObject.SetActive(false);
            }
        }

        /// <summary>Called when the screen opens: shows the current settings on the Graphics tab.</summary>
        public void Open()
        {
            Wire();
            Refresh();
            ShowTab(GraphicsPage);
        }

        /// <summary>Called when the screen closes: writes the settings to disk.</summary>
        public void Close()
        {
            GameSettings.Save();
        }

        // -------------------------------------

        private void Wire()
        {
            if (_wired) return;
            _wired = true;

            if (GraphicsTab != null) GraphicsTab.onClick.AddListener(() => ShowTab(GraphicsPage));
            if (ControlsTab != null) ControlsTab.onClick.AddListener(() => ShowTab(ControlsPage));
            if (SoundTab != null) SoundTab.onClick.AddListener(() => ShowTab(SoundPage));
            if (DataTab != null) DataTab.onClick.AddListener(() => ShowTab(DataPage));
            if (EraseProgressButton != null) EraseProgressButton.onClick.AddListener(() => PressErase(EraseProgressButton, EraseProgress));
            if (EraseWordsButton != null) EraseWordsButton.onClick.AddListener(() => PressErase(EraseWordsButton, EraseWords));
            // the folder above the save folder, which holds the player's words too
            if (OpenSaveFolderButton != null) OpenSaveFolderButton.onClick.AddListener(
                () => Application.OpenURL(new Uri(Application.persistentDataPath).AbsoluteUri));
            if (ResetButton != null) ResetButton.onClick.AddListener(() => { GameSettings.ResetAll(); Refresh(); });
            if (BackButton != null) BackButton.onClick.AddListener(() => { Close(); OnBack?.Invoke(); });

            Listen(DisplayMode, i => GameSettings.DisplayMode = (DisplayModeSetting)i);
            Listen(Resolution, i =>
            {
                if (i < 0 || i >= _resolutions.Count) return;
                GameSettings.ResolutionWidth = _resolutions[i].x;
                GameSettings.ResolutionHeight = _resolutions[i].y;
            });
            Listen(VSync, i => { GameSettings.VSync = i == 1; RefreshFrameCapLock(); });
            Listen(FrameCap, i => GameSettings.FrameCap = FrameCaps[i]);
            Listen(RenderScale, v => GameSettings.RenderScale = v / 100.0f);
            Listen(Shadows, i => GameSettings.Shadows = (ShadowSetting)i);
            Listen(AntiAliasing, i => GameSettings.AntiAliasing = AntiAliasingSamples[i]);
            Listen(AmbientOcclusion, i => GameSettings.AmbientOcclusion = i == 1);
            Listen(FieldOfView, v => GameSettings.FieldOfView = v);
            Listen(ShowFps, i => GameSettings.ShowFps = i == 1);

            Listen(MouseSensitivity, v => GameSettings.MouseSensitivity = v);
            Listen(InvertY, i => GameSettings.InvertY = i == 1);
            Listen(ControllerSensitivity, v => GameSettings.ControllerSensitivity = v);
            Listen(TouchControlsRow, i => { GameSettings.TouchControls = i == 1; ShowKeys(); });

            Listen(MasterVolume, v => GameSettings.MasterVolume = v / 100.0f);
            Listen(MusicVolume, v => GameSettings.MusicVolume = v / 100.0f);
            Listen(EffectsVolume, v => GameSettings.EffectsVolume = v / 100.0f);
            Listen(AmbienceVolume, v => GameSettings.AmbienceVolume = v / 100.0f);
        }

        // -------------------------------------
        // Erasing saved data

        private void PressErase(Button button, Action erase)
        {
            if (_armed == button && Time.unscaledTime <= _armedUntil)
            {
                Disarm();
                erase();
                return;
            }

            Disarm();
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label == null) return;
            _armed = button;
            _armedWords = label.text;
            _armedUntil = Time.unscaledTime + EraseConfirmSeconds;
            label.text = EraseConfirmText;
        }

        private void Disarm()
        {
            if (_armed != null) _armed.GetComponentInChildren<TMP_Text>(true).text = _armedWords;
            _armed = null;
        }

        private void Update()
        {
            if (_armed != null && Time.unscaledTime > _armedUntil) Disarm();
        }

        private static void EraseProgress()
        {
            GameMaster.EraseSaveData();
            GameRestart.Restart();
        }

        private static void EraseWords()
        {
            PlayerWords.EraseAll();
            // the game itself is kept through the restart. with none yet, saving would make an empty one that looks started
            if (SaveGame.HasSave) SaveGame.SaveNow();
            GameRestart.Restart();
        }

        private static void Listen(OptionRow row, Action<int> changed) { if (row != null) row.Changed += changed; }
        private static void Listen(SliderRow row, Action<float> changed) { if (row != null) row.Changed += changed; }

        /// <summary>Shows every row's current setting.</summary>
        public void Refresh()
        {
            DisplayMode?.Show(DisplayModes, (int)GameSettings.DisplayMode);
            ShowResolutions();
            VSync?.Show(OnOff, GameSettings.VSync ? 1 : 0);
            FrameCap?.Show(FrameCapNames, Math.Max(0, Array.IndexOf(FrameCaps, GameSettings.FrameCap)));
            RefreshFrameCapLock();
            RenderScale?.Show(50, 100, Mathf.Round(GameSettings.RenderScale * 100.0f), true);
            Shadows?.Show(ShadowNames, (int)GameSettings.Shadows);
            AntiAliasing?.Show(AntiAliasingNames, Math.Max(0, Array.IndexOf(AntiAliasingSamples, GameSettings.AntiAliasing)));
            AmbientOcclusion?.Show(OnOff, GameSettings.AmbientOcclusion ? 1 : 0);
            FieldOfView?.Show(50, 110, Mathf.Round(GameSettings.FieldOfView > 0.0f ? GameSettings.FieldOfView : SettingsApplier.SceneFieldOfView), true);
            ShowFps?.Show(OnOff, GameSettings.ShowFps ? 1 : 0);

            MouseSensitivity?.Show(0.1f, 3.0f, GameSettings.MouseSensitivity);
            InvertY?.Show(OnOff, GameSettings.InvertY ? 1 : 0);
            ControllerSensitivity?.Show(0.1f, 3.0f, GameSettings.ControllerSensitivity);
            TouchControlsRow?.Show(OnOff, GameSettings.TouchControls ? 1 : 0);
            ShowKeys();

            MasterVolume?.Show(0, 100, Mathf.Round(GameSettings.MasterVolume * 100.0f), true);
            MusicVolume?.Show(0, 100, Mathf.Round(GameSettings.MusicVolume * 100.0f), true);
            EffectsVolume?.Show(0, 100, Mathf.Round(GameSettings.EffectsVolume * 100.0f), true);
            AmbienceVolume?.Show(0, 100, Mathf.Round(GameSettings.AmbienceVolume * 100.0f), true);
        }

        // the list reads as whatever's in the player's hands
        private void OnEnable()
        {
            InputMode.Changed += ShowKeys;
            ShowKeys();
        }

        private void OnDisable()
        {
            InputMode.Changed -= ShowKeys;
            Disarm();
        }

        private void ShowKeys()
        {
            if (KeyList != null) KeyList.text = DescribeKeys();
        }

        // the frame limit only matters with VSync off
        private void RefreshFrameCapLock()
        {
            if (FrameCap != null) FrameCap.SetInteractable(!GameSettings.VSync);
        }

        private void ShowResolutions()
        {
            if (Resolution == null) return;

            _resolutions.Clear();
            foreach (UnityEngine.Resolution r in Screen.resolutions)
            {
                Vector2Int size = new Vector2Int(r.width, r.height);
                if (!_resolutions.Contains(size)) _resolutions.Add(size);
            }

            Vector2Int screen = new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);
            if (!_resolutions.Contains(screen)) _resolutions.Add(screen);
            _resolutions.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));

            Vector2Int chosen = GameSettings.ResolutionWidth > 0 ? new Vector2Int(GameSettings.ResolutionWidth, GameSettings.ResolutionHeight) : screen;
            int index = _resolutions.IndexOf(chosen);
            if (index < 0) index = _resolutions.IndexOf(screen);

            string[] names = new string[_resolutions.Count];
            for (int i = 0; i < names.Length; i++) names[i] = _resolutions[i].x + " x " + _resolutions[i].y;
            Resolution.Show(names, index);
        }

        // the buttons or keys for each of the player's actions, as the controls are set up, for what's being used now
        private string DescribeKeys()
        {
            if (InputMode.IsTouch)
                return "Drag the left side to move, and push past the ring to sprint.\nDrag the right side to look.\nButtons appear when they can be used.";

            bool controller = InputMode.IsController;
            PlayerInput input = FindFirstObjectByType<PlayerInput>();
            StringBuilder text = new StringBuilder();

            InputActionAsset actions = input != null && input.actions != null ? input.actions : Controls;
            if (actions != null)
            {
                InputActionMap map = (input != null ? input.currentActionMap : null) ?? actions.FindActionMap("Player");
                if (map != null)
                {
                    foreach (InputAction action in map.actions)
                    {
                        string keys = action.name == "Look" ? (controller ? "Right Stick" : "Mouse")
                                    : action.name == "Move" ? (controller ? "Left Stick" : "WASD / Arrow Keys")
                                    : InputMode.Label(actions, action.name, "");
                        if (keys.Length > 0) AppendKey(text, Nice(action.name), keys);
                    }
                }
            }

            AppendKey(text, "Pause", controller ? "Start" : "Esc / P");
            return text.ToString().TrimEnd('\n');
        }

        private static void AppendKey(StringBuilder text, string action, string keys)
        {
            text.Append("<b>").Append(action).Append("</b><pos=40%><color=#F2BF4D>").Append(keys).Append("</color>\n");
        }

        private static string Nice(string action)
        {
            switch (action)
            {
                case "Pickup": return "Pick Up / Interact";
                case "Use": return "Use Item";
                case "Throw": return "Throw";
                case "Look": return "Look";
                default: return action;
            }
        }

        private void ShowTab(GameObject page)
        {
            if (GraphicsPage != null) GraphicsPage.SetActive(page == GraphicsPage);
            if (ControlsPage != null) ControlsPage.SetActive(page == ControlsPage);
            if (SoundPage != null) SoundPage.SetActive(page == SoundPage);
            if (DataPage != null) DataPage.SetActive(page == DataPage);
            Disarm();

            Tint(GraphicsTab, page == GraphicsPage);
            Tint(ControlsTab, page == ControlsPage);
            Tint(SoundTab, page == SoundPage);
            Tint(DataTab, page == DataPage);
        }

        /// <summary>Moves to the tab before or after the one showing, for the controller's LB and RB. Returns its button.</summary>
        public Button StepTab(int direction)
        {
            GameObject[] pages = { GraphicsPage, ControlsPage, SoundPage, DataPage };
            Button[] tabs = { GraphicsTab, ControlsTab, SoundTab, DataTab };
            int current = Array.FindIndex(pages, page => page != null && page.activeSelf);
            int next = (Mathf.Max(0, current) + direction + pages.Length) % pages.Length;
            ShowTab(pages[next]);
            return tabs[next];
        }

        private void Tint(Button tab, bool selected)
        {
            if (tab == null || tab.targetGraphic == null) return;
            tab.targetGraphic.color = selected ? TabSelected : TabNormal;
            TMP_Text label = tab.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.color = selected ? Color.black : Color.white;
        }
    }
}
