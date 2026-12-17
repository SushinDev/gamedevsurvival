using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>
    /// The pause menu, opened with Esc or P. Pausing stops the game (time, stats, sound) and the player's controls, and frees
    /// the mouse. Resume, Settings, Credits and Quit. Esc goes back a screen; P closes the menu from anywhere.
    /// Esc and P do nothing while a letter is being written (Esc cancels the letter), and P does nothing while typing on
    /// the computer.
    /// In a build it also pauses when the game loses focus or the mouse is freed by something outside the game (in a
    /// browser, Esc frees the mouse before the game sees the key). On the web, Quit is hidden.
    /// The start menu is this same prefab with Is Start Menu ticked: it's open from the start, Resume becomes Start Game
    /// and nothing pauses. So Settings and Credits only need changing in the prefab.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public class PauseMenu : MonoBehaviour
    {
        [Header("Start Menu")]
        [Tooltip("Ticked only in the start menu scene")]
        public bool IsStartMenu;
        [Tooltip("The heading on the main screen, which the start menu rewrites")]
        public TMPro.TMP_Text Title;
        public string StartTitle = "GAME DEV GAME";
        public string StartLabel = "Start Game";
        [Tooltip("The scene Start Game opens. It has to be in the build's scene list")]
        public string GameScene = "Assets/MyAssets/TestScene.unity";

        [Header("Screens")]
        [Tooltip("Everything shown while paused: the dark background and the screens. Hidden while playing")]
        public GameObject Root;
        public GameObject MainScreen;
        public GameObject SettingsScreen;
        public GameObject CreditsScreen;

        [Header("Buttons")]
        public Button ResumeButton;
        public Button SettingsButton;
        public Button CreditsButton;
        public Button QuitButton;
        public Button CreditsBackButton;
        public SettingsMenu Settings;

        [Header("Losing Focus")]
        [Tooltip("Pauses when the player clicks away from the game, switches window or tab, or (in a browser) presses Esc, " +
                 "which the browser uses to free the mouse. Only in a build, not while playing in the editor")]
        public bool PauseWhenFocusLost = true;

        /// <summary>True while the game is paused.</summary>
        public static bool IsPaused { get; private set; }

        /// <summary>
        /// True while paused, and for the rest of the frame the game was unpaused in, so the key that closed the menu
        /// isn't also read by something else (like Esc cancelling a letter).
        /// </summary>
        public static bool InputBlocked => IsPaused || Time.frameCount == _resumedFrame;

        private static int _resumedFrame = -1;

        private PlayerInput _playerInput;
        private StarterAssetsInputs _inputs;
        private bool _inputWasActive;
        private bool _wasCursorLocked;
        private CursorLockMode _lockMode;
        private bool _cursorVisible;
        private float _timeScale = 1.0f;

        private bool _lockedAtFrameEnd;
        private bool _browserHadMouse;
        private float _ignoreKeysUntil;
        private static readonly WaitForEndOfFrame EndOfFrame = new WaitForEndOfFrame();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsPaused = false;
            _resumedFrame = -1;
        }

        private void Awake()
        {
            if (ResumeButton != null) ResumeButton.onClick.AddListener(() => { if (IsStartMenu) StartGame(); else Resume(); });
            if (SettingsButton != null) SettingsButton.onClick.AddListener(() => Show(SettingsScreen));
            if (CreditsButton != null) CreditsButton.onClick.AddListener(() => Show(CreditsScreen));
            if (QuitButton != null) QuitButton.onClick.AddListener(Quit);
            if (CreditsBackButton != null) CreditsBackButton.onClick.AddListener(() => Show(MainScreen));
            if (Settings != null) Settings.OnBack += () => Show(MainScreen);

            if (Root != null) Root.SetActive(false);

            if (IsStartMenu)
            {
                if (Title != null) Title.text = StartTitle;
                TMPro.TMP_Text label = ResumeButton != null ? ResumeButton.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
                if (label != null) label.text = StartLabel;
            }

            // a browser tab can't close itself
            if (GameSettings.IsWeb && QuitButton != null) QuitButton.gameObject.SetActive(false);
        }

        private void Start()
        {
            if (IsStartMenu)
            {
                Time.timeScale = 1.0f;
                AudioListener.pause = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                if (Root != null) Root.SetActive(true);
                Show(MainScreen);
                return;
            }

            _playerInput = FindFirstObjectByType<PlayerInput>();
            _inputs = _playerInput != null ? _playerInput.GetComponent<StarterAssetsInputs>() : FindFirstObjectByType<StarterAssetsInputs>();
            StartCoroutine(WatchCursorLock());
        }

        private void OnDestroy()
        {
            if (IsPaused) Resume();
        }

        // clicking another window or tab
        private void OnApplicationFocus(bool focused)
        {
            if (!focused && WatchesFocus && CanPauseNow()) PauseAfterFocusLost();
        }

        private bool WatchesFocus => PauseWhenFocusLost && !Application.isEditor;

        // Remembers whether the mouse was locked once everything has had its turn this frame. If it's unlocked by the next
        // frame, nothing in the game did it, so the browser (or system) took it away: usually Esc or clicking outside.
        private System.Collections.IEnumerator WatchCursorLock()
        {
            while (true)
            {
                yield return EndOfFrame;
                _lockedAtFrameEnd = Cursor.lockState == CursorLockMode.Locked;
            }
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern int GameDevHasPointerLock();
#endif

        // In a browser, Unity can go on saying the mouse is locked after Esc has freed it, so the browser is asked too.
        // True on the frame it lets go while the game still thinks it has it.
        private bool BrowserTookMouse()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            bool wanted = Cursor.lockState == CursorLockMode.Locked;
            bool has = wanted && GameDevHasPointerLock() != 0;
            bool taken = wanted && !has && _browserHadMouse;
            _browserHadMouse = has;
            return taken;
#else
            return false;
#endif
        }

        private bool CanPauseNow() => !IsStartMenu && !IsPaused && !LetterWriter.IsOpen && isActiveAndEnabled;

        // pauses so that Resume locks the mouse again, and briefly ignores Esc so the same press doesn't also close the menu
        private void PauseAfterFocusLost()
        {
            Pause();
            _lockMode = CursorLockMode.Locked;
            _cursorVisible = false;
            _ignoreKeysUntil = Time.unscaledTime + 0.3f;
        }

        private void Update()
        {
            if (IsStartMenu)
            {
                UpdateStartMenu();
                return;
            }

            bool taken = BrowserTookMouse();
            bool freed = _lockedAtFrameEnd && Cursor.lockState != CursorLockMode.Locked;
            if (WatchesFocus && (taken || freed) && CanPauseNow())
            {
                _lockedAtFrameEnd = false;
                PauseAfterFocusLost();
                return;
            }

            if (IsPaused) UpdateControllerMenu();
            if (Time.unscaledTime < _ignoreKeysUntil || OnScreenKeyboard.InputBlocked) return;

            Keyboard keyboard = Keyboard.current;
            Gamepad pad = Gamepad.current;
            bool escape = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
            bool p = keyboard != null && keyboard.pKey.wasPressedThisFrame;
#if UNITY_EDITOR
            p = false;   // in the editor P is the vomit cheat (see PlayerActions). Esc still pauses
#endif
            bool start = pad != null && pad.startButton.wasPressedThisFrame;
            bool back = IsPaused && pad != null && pad.buttonEast.wasPressedThisFrame;
            if (!escape && !p && !start && !back) return;

            if (!IsPaused)
            {
                // a letter being written uses Esc to cancel, and P is a letter like any other while typing
                if (LetterWriter.IsOpen) return;
                if (p && !escape && !start && ComputerTextField.KeyboardCaptured) return;
                Pause();
                return;
            }

            // Esc or B goes back a screen, then closes. P and Start always close
            if ((escape || back) && (SettingsScreen != null && SettingsScreen.activeSelf || CreditsScreen != null && CreditsScreen.activeSelf))
            {
                if (SettingsScreen != null && SettingsScreen.activeSelf && Settings != null) Settings.Close();
                Show(MainScreen);
                return;
            }

            Resume();
        }

        private bool OnSubScreen => SettingsScreen != null && SettingsScreen.activeSelf || CreditsScreen != null && CreditsScreen.activeSelf;

        private void GoBack()
        {
            if (SettingsScreen != null && SettingsScreen.activeSelf && Settings != null) Settings.Close();
            Show(MainScreen);
        }

        // nothing to pause or resume: Esc or B only goes back a screen
        private void UpdateStartMenu()
        {
            UpdateControllerMenu();

            Keyboard keyboard = Keyboard.current;
            Gamepad pad = Gamepad.current;
            bool back = keyboard != null && keyboard.escapeKey.wasPressedThisFrame || pad != null && pad.buttonEast.wasPressedThisFrame;
            if (back && OnSubScreen && !OnScreenKeyboard.InputBlocked) GoBack();
        }

        /// <summary>Opens the game from the start menu.</summary>
        public void StartGame()
        {
            GameSettings.Save();
            // here, on the click itself, as a browser only hands over the mouse to one
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            GameRestart.Load(GameScene);
        }

        private MenuNavigator _navigator;

        // the controller moves round whichever screen is up: the menu system's own navigation would wander off onto the
        // computer's buttons out in the world
        private void UpdateControllerMenu()
        {
            EventSystem events = EventSystem.current;
            bool controller = InputMode.IsController;
            if (events != null) events.sendNavigationEvents = !controller;
            Cursor.visible = !controller;

            GameObject screen = SettingsScreen != null && SettingsScreen.activeSelf ? SettingsScreen
                              : CreditsScreen != null && CreditsScreen.activeSelf ? CreditsScreen : MainScreen;

            if (!controller || screen == null)
            {
                _navigator?.Hide();
                return;
            }

            if (events != null && events.currentSelectedGameObject != null) events.SetSelectedGameObject(null);
            if (_navigator == null) _navigator = new MenuNavigator(Root.transform);

            // LB and RB flip through the settings tabs
            Gamepad pad = Gamepad.current;
            if (pad != null && screen == SettingsScreen && Settings != null)
            {
                if (pad.leftShoulder.wasPressedThisFrame) _navigator.Pick(Settings.StepTab(-1));
                if (pad.rightShoulder.wasPressedThisFrame) _navigator.Pick(Settings.StepTab(1));
            }

            _navigator.Update(screen.transform);
        }

        /// <summary>Stops the game and opens the menu.</summary>
        public void Pause()
        {
            if (IsPaused) return;
            IsPaused = true;

            _timeScale = Time.timeScale;
            Time.timeScale = 0.0f;
            AudioListener.pause = true;

            // the player's controls go quiet, and nothing held down carries on after
            if (_playerInput != null)
            {
                _inputWasActive = _playerInput.inputIsActive;
                _playerInput.DeactivateInput();
            }
            if (_inputs != null)
            {
                ClearInputs();
                _wasCursorLocked = _inputs.cursorLocked;
                _inputs.cursorLocked = false;
            }

            _lockMode = Cursor.lockState;
            _cursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (Root != null) Root.SetActive(true);
            Show(MainScreen);
        }

        /// <summary>Closes the menu and carries on the game.</summary>
        public void Resume()
        {
            if (!IsPaused) return;
            IsPaused = false;
            _resumedFrame = Time.frameCount;

            if (Settings != null && SettingsScreen != null && SettingsScreen.activeSelf) Settings.Close();
            if (Root != null) Root.SetActive(false);
            _navigator?.Hide();
            if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = true;

            // the Master's game speed, if there is one, in case it was changed while paused
            Time.timeScale = GameMaster.Instance != null ? GameMaster.Instance.GameSpeed : _timeScale;
            AudioListener.pause = false;

            if (_inputs != null)
            {
                ClearInputs();
                _inputs.cursorLocked = _wasCursorLocked;
            }
            if (_playerInput != null && _inputWasActive) _playerInput.ActivateInput();

            Cursor.lockState = _lockMode;
            Cursor.visible = _cursorVisible;

            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        /// <summary>Saves and closes the game. In the editor it stops play mode.</summary>
        public void Quit()
        {
            GameSettings.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void Show(GameObject screen)
        {
            if (MainScreen != null) MainScreen.SetActive(screen == MainScreen);
            if (SettingsScreen != null) SettingsScreen.SetActive(screen == SettingsScreen);
            if (CreditsScreen != null) CreditsScreen.SetActive(screen == CreditsScreen);

            if (screen == SettingsScreen && Settings != null) Settings.Open();

            // the first button is picked, so the menu works with the keyboard's arrows and Enter too
            Button first = screen == MainScreen ? ResumeButton : screen == CreditsScreen ? CreditsBackButton : null;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(first != null ? first.gameObject : null);
        }

        private void ClearInputs()
        {
            _inputs.move = Vector2.zero;
            _inputs.look = Vector2.zero;
            _inputs.jump = false;
            _inputs.sprint = false;
            _inputs.pee = false;
            _inputs.poop = false;
            _inputs.pickup = false;
            _inputs.use = false;
            _inputs.throwItem = false;
        }
    }
}
