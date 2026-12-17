using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>
    /// The writing prompt for an inspiration letter: a panel over the screen with the letter, a text box and Submit / Cancel.
    /// Put it on the panel's parent on a screen canvas (one with a Graphic Raycaster), with the panel as Root.
    /// While it's open the player stands still, their stats are frozen and the real mouse cursor is shown.
    /// Enter submits, Escape cancels. Submitting mails the letter straight away, the same as putting it in the Mailbox.
    /// </summary>
    public class LetterWriter : MonoBehaviour, OnScreenKeyboard.ITarget
    {
        public static LetterWriter Instance { get; private set; }

        /// <summary>Whether the prompt is open.</summary>
        public static bool IsOpen => Instance != null && Instance._letter != null;

        [Header("Parts")]
        [Tooltip("The panel shown while writing. Hidden the rest of the time")]
        public GameObject Root;
        [Tooltip("Optional. Shows the letter's sentence, with the word as it's being typed")]
        public TMP_Text LetterText;
        [Tooltip("Optional. Says what kind of word to write. {bank} is the kind, like verb")]
        public TMP_Text HintText;
        public string HintFormat = "Write your own {bank}";
        public TMP_InputField Input;
        public Button SubmitButton;
        public Button CancelButton;
        [Tooltip("Where a submitted letter is mailed. Found in the scene if left empty")]
        public Mailbox Mailbox;

        [Header("Rules")]
        [Tooltip("The most letters the word can have")]
        [Min(1)] public int MaxLength = 30;

        [Header("Sounds")]
        [Tooltip("Plays the prompt's sounds. Found on this object if left empty")]
        public AudioSource Audio;
        public SoundEvent OpenSound = new SoundEvent();
        public SoundEvent SubmitSound = new SoundEvent();
        public SoundEvent CancelSound = new SoundEvent();

        private InspirationLetter _letter;
        private PassOut _player;

        private void Awake()
        {
            Instance = this;
            if (Audio == null) Audio = GetComponent<AudioSource>();
            if (Root != null) Root.SetActive(false);

            if (Input != null)
            {
                Input.characterLimit = MaxLength;
                Input.lineType = TMP_InputField.LineType.SingleLine;
                Input.onValueChanged.AddListener(_ => RefreshTyped());
                Input.onSubmit.AddListener(_ => Submit());
            }

            if (SubmitButton != null) SubmitButton.onClick.AddListener(Submit);
            if (CancelButton != null) CancelButton.onClick.AddListener(Cancel);
        }

        private void Start() => SoundManager.Route(Audio, SoundGroup.Player);

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_player != null) _player.SetWriting(false);
        }

        /// <summary>Opens the prompt for a letter. Returns false if it can't (no prompt in the scene, or one already open).</summary>
        public static bool Open(InspirationLetter letter, PassOut player)
        {
            if (Instance == null)
            {
                Debug.LogWarning("LetterWriter: there's no writing prompt in the scene, so the letter can't be written in.", letter);
                return false;
            }

            return Instance.OpenFor(letter, player);
        }

        private bool OpenFor(InspirationLetter letter, PassOut player)
        {
            if (_letter != null || letter == null || Root == null || Input == null) return false;
            if (player != null && player.IsOut) return false;

            _letter = letter;
            _player = player;

            Root.SetActive(true);
            if (HintText != null) HintText.text = HintFormat.Replace("{bank}", (letter.Bank ?? "word").ToLowerInvariant());

            Input.characterLimit = MaxLength;
            Input.SetTextWithoutNotify(letter.Answer);
            RefreshTyped();

            if (_player != null)
            {
                _player.SetWriting(true);
                _player.OnPassedOut += Cancel;
                _player.OnSlept += Cancel;
            }

            StartTyping();

            SoundManager.Play(Audio, OpenSound, this, "Open Sound");
            return true;
        }

        /// <summary>Writes the typed word on the letter and closes. Does nothing while the box is empty.</summary>
        public void Submit()
        {
            if (_letter == null || Input == null) return;

            string word = Input.text.Trim();
            if (word.Length == 0) return;
            if (word.Length > MaxLength) word = word.Substring(0, MaxLength).Trim();

            _letter.SetAnswer(word);
            SoundManager.Play(Audio, SubmitSound, this, "Submit Sound");

            // submitting sends the letter straight off, as if it had been put in the mailbox
            InspirationLetter letter = _letter;
            PassOut player = _player;
            Close();
            SendOff(letter, player);
        }

        private void SendOff(InspirationLetter letter, PassOut player)
        {
            Mailbox mailbox = Mailbox != null ? Mailbox : FindFirstObjectByType<Mailbox>();
            if (mailbox == null)
            {
                Debug.LogWarning("LetterWriter: no Mailbox found, so the letter is kept to be mailed by hand.", this);
                return;
            }

            mailbox.Mail(letter, player != null ? player.GetComponent<PlayerStats>() : null);

            PlayerInteraction hand = player != null ? player.GetComponent<PlayerInteraction>() : null;
            Item item = letter.GetComponent<Item>();
            if (hand != null && item != null && hand.HeldItem == item)
            {
                hand.ReplaceHeldItem(null);
                return;
            }

            letter.gameObject.SetActive(false);
            Destroy(letter.gameObject);
        }

        /// <summary>Closes without changing the letter.</summary>
        public void Cancel()
        {
            if (_letter == null) return;

            SoundManager.Play(Audio, CancelSound, this, "Cancel Sound");
            Close();
        }

        private void Close()
        {
            if (_player != null)
            {
                _player.OnPassedOut -= Cancel;
                _player.OnSlept -= Cancel;
                _player.SetWriting(false);
            }

            _letter = null;
            _player = null;

            OnScreenKeyboard.Close();
            if (Input != null) Input.DeactivateInputField();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (Root != null) Root.SetActive(false);
        }

        private void Update()
        {
            if (_letter == null) return;

            // the letter was lost somehow (mailed, cleared away): nothing left to write on
            if (!_letter || !_letter.gameObject.activeInHierarchy)
            {
                Close();
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                Cancel();
                return;
            }

            if (PauseMenu.InputBlocked) return;

            // switching between controller and keyboard part way through changes how the word is typed
            if ((InputMode.IsController || InputMode.IsTouch) != _controllerTyping) StartTyping();
            // the controller's buttons belong to the on screen keyboard, not to whatever the menu system has picked
            if (_controllerTyping && EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private bool _controllerTyping;

        private void StartTyping()
        {
            _controllerTyping = InputMode.IsController || InputMode.IsTouch;
            if (_controllerTyping)
            {
                Input.DeactivateInputField();
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                OnScreenKeyboard.Open(this);
            }
            else
            {
                Input.Select();
                Input.ActivateInputField();
                Input.MoveTextEnd(false);
            }
        }

        // -------------------------------------
        // The on screen keyboard, for controllers: Done sends the letter, B cancels

        string OnScreenKeyboard.ITarget.Typed => Input != null ? Input.text : "";
        bool OnScreenKeyboard.ITarget.StillTyping => _letter != null;
        void OnScreenKeyboard.ITarget.Cancel() => Cancel();

        void OnScreenKeyboard.ITarget.Type(char c)
        {
            if (Input != null && Input.text.Length < MaxLength) Input.text += c;
        }

        void OnScreenKeyboard.ITarget.Backspace()
        {
            if (Input != null && Input.text.Length > 0) Input.text = Input.text.Substring(0, Input.text.Length - 1);
        }

        bool OnScreenKeyboard.ITarget.Done()
        {
            Submit();
            return _letter != null;   // nothing typed yet: stay open
        }

        // the letter in the prompt reads with the word as it's typed, and Submit only works with something written
        private void RefreshTyped()
        {
            string typed = Input != null ? Input.text.Trim() : "";
            if (SubmitButton != null) SubmitButton.interactable = typed.Length > 0;
            if (LetterText != null && _letter != null) LetterText.text = _letter.Preview(typed);
        }
    }
}
