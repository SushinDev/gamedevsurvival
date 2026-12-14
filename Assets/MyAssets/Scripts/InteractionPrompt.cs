using System.Text;
using TMPro;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StarterAssets
{
    /// <summary>
    /// Put this on the interaction text in the canvas. It shows what the player can do with the item they are looking at,
    /// or what they can do with the item they are holding, using the prompts set on the Item itself.
    /// The key names are read from the player's input bindings, so they stay right if the controls change.
    /// </summary>
    public class InteractionPrompt : MonoBehaviour
    {
        [Tooltip("The player's interaction script. Found automatically in the scene if left empty")]
        public PlayerInteraction Interaction;
        [Tooltip("The text to write into. Uses the TMP text on this object if left empty")]
        public TMP_Text Text;

        [Tooltip("Optional. Shows the name of the held item, or of the item being looked at if the hands are empty. Blank otherwise")]
        public TMP_Text NameText;

        [Header("Computer and phone")]
        [Tooltip("Shows how to get up while at the computer or phone, off to the side of their screens. " +
                 "The other prompts are hidden meanwhile")]
        public TMP_Text ExitText;
        public string ExitPrompt = "Exit";

        [Header("Unavailable")]
        [Tooltip("Colour of an action that can't be done right now, like Use on paper towels not aimed at any mess")]
        public Color UnavailableColor = new Color(0.55f, 0.55f, 0.55f, 0.8f);
        [Tooltip("Seconds between checks of whether the held item could be used right now")]
        [Min(0.02f)] public float AvailabilityCheckInterval = 0.1f;

        [Header("Fallback key names")]
        [Tooltip("Shown when the real key name can't be read from the input bindings")]
        public string PickupKey = "E";
        public string UseKey = "LMB";
        public string ThrowKey = "RMB";

        private PlayerInput _playerInput;
        private readonly StringBuilder _builder = new StringBuilder();
        private bool _heldUsable = true;
        private bool _heldReceivable;
        private string _heldUsePrompt;
        private string _thingPrompt;
        private float _checkTimer;
        private bool _atScreen;   // sitting at the computer or the phone

        private void OnEnable()
        {
            if (Text == null) Text = GetComponent<TMP_Text>();
            if (Interaction == null) Interaction = FindFirstObjectByType<PlayerInteraction>();

            if (Text == null || Interaction == null)
            {
                Debug.LogWarning("InteractionPrompt: needs a TMP text and a PlayerInteraction in the scene.", this);
                return;
            }

            _playerInput = Interaction.GetComponent<PlayerInput>();

            Interaction.OnLookedAtItemChanged += HandleItemChanged;
            Interaction.OnHeldItemChanged += HandleItemChanged;
            Interaction.OnLookedAtInteractableChanged += HandleInteractableChanged;
            Interaction.OnLookedAtCrateChanged += HandleCrateChanged;
            Interaction.OnLookedAtReceiverChanged += HandleReceiverChanged;
            Interaction.OnCanReleaseChanged += HandleCanReleaseChanged;
            Interaction.OnCanPlaceChanged += HandleCanReleaseChanged;
            Interaction.OnLookedAtWaterChanged += HandleWaterChanged;
            Crate.ContentsChanged += HandleCrateContentsChanged;
            Refresh();
        }

        private void OnDisable()
        {
            if (Interaction == null) return;

            Interaction.OnLookedAtItemChanged -= HandleItemChanged;
            Interaction.OnHeldItemChanged -= HandleItemChanged;
            Interaction.OnLookedAtInteractableChanged -= HandleInteractableChanged;
            Interaction.OnLookedAtCrateChanged -= HandleCrateChanged;
            Interaction.OnLookedAtReceiverChanged -= HandleReceiverChanged;
            Interaction.OnCanReleaseChanged -= HandleCanReleaseChanged;
            Interaction.OnCanPlaceChanged -= HandleCanReleaseChanged;
            Interaction.OnLookedAtWaterChanged -= HandleWaterChanged;
            Crate.ContentsChanged -= HandleCrateContentsChanged;
        }

        private void HandleCanReleaseChanged(bool canRelease)
        {
            Refresh();
        }

        private void HandleWaterChanged(DrinkableWater water)
        {
            Refresh();
        }

        private void HandleCrateChanged(Crate crate)
        {
            Refresh();
        }

        private void HandleReceiverChanged(IHeldItemReceiver receiver)
        {
            Refresh();
        }

        // the prompt names the item that would come out, so it changes as things go in and out
        private void HandleCrateContentsChanged(Crate crate)
        {
            if (Interaction != null && crate == Interaction.LookedAtCrate) Refresh();
        }

        private void HandleItemChanged(Item item)
        {
            Refresh();
        }

        private void HandleInteractableChanged(IInteractable interactable)
        {
            Refresh();
        }

        // a held tool that only works aimed at something (paper towels, trash bag, crate) is checked a few times a second,
        // since what it's aimed at changes without any event
        private void Update()
        {
            if (Interaction == null || Text == null) return;

            // nothing announces sitting down or getting up, so it's looked for every frame
            if (_atScreen != (Interaction.UsingComputer != null)) Refresh();
            if (_atScreen) return;

            _checkTimer -= Time.unscaledDeltaTime;
            if (_checkTimer > 0.0f) return;
            _checkTimer = AvailabilityCheckInterval;

            Item held = Interaction.HeldItem;
            bool usable = held == null || held.CanUseNow;
            IHeldItemReceiver receiver = Interaction.LookedAtReceiver;
            bool receivable = held != null && receiver != null && receiver.CanReceive(held);
            string usePrompt = held != null ? held.CurrentUsePrompt : null;
            // fixed things change their prompt too, like the toilet hiding Flush while it's flushing
            string thingPrompt = ThingPrompt();
            if (usable != _heldUsable || receivable != _heldReceivable || usePrompt != _heldUsePrompt || thingPrompt != _thingPrompt) Refresh();
        }

        // the prompt of the fixed thing being looked at, or null. a destroyed one counts as nothing
        private string ThingPrompt()
        {
            IInteractable thing = Interaction.LookedAtInteractable;
            if (thing == null || (thing is Object unityObject && unityObject == null)) return null;
            return thing.InteractPrompt;
        }

        private void Refresh()
        {
            _builder.Clear();

            _atScreen = Interaction.UsingComputer != null;
            // the key that gets up is the throw key (see ComputerTerminal)
            if (_atScreen) AppendLine(ThrowKey, "Throw", ExitPrompt);
            if (ExitText != null) ExitText.text = _builder.ToString();
            if (_atScreen)
            {
                Text.text = "";
                if (NameText != null) NameText.text = "";
                return;
            }

            _thingPrompt = ThingPrompt();

            Item held = Interaction.HeldItem;
            Item looked = Interaction.LookedAtItem;
            IInteractable thing = Interaction.LookedAtInteractable;
            Crate crate = Interaction.LookedAtCrate;
            DrinkableWater water = Interaction.LookedAtWater;

            if (held != null)
            {
                // what the held item can do. empty prompts on the item hide their line. greyed out while it can't do it here
                _heldUsable = held.CanUseNow;
                _heldUsePrompt = held.CurrentUsePrompt;
                AppendLine(UseKey, "Use", _heldUsePrompt, !_heldUsable);

                // aimed at something that takes it, like a mailbox, pickup hands it over. greyed out while it won't take it yet
                IHeldItemReceiver receiver = Interaction.LookedAtReceiver;
                _heldReceivable = receiver != null && receiver.CanReceive(held);
                if (receiver != null) AppendLine(PickupKey, "Pickup", receiver.ReceivePrompt(held), !_heldReceivable);

                // aimed at a crate with room, pickup puts it in instead of dropping it
                bool intoCrate = receiver == null && crate != null && crate.CanStore(held);
                if (intoCrate) AppendLine(PickupKey, "Pickup", crate.PutInPrompt);

                // greyed out while there's no room to let go of it, e.g. a crate jammed up against a wall
                bool cantRelease = !Interaction.CanReleaseHeldItem;
                AppendLine(ThrowKey, "Throw", held.ThrowPrompt, cantRelease);
                // with a ghost showing it can always be set down there. with none it's just dropped, if there's room to let go
                bool cantDrop = cantRelease && !(Interaction.PlaceInsteadOfDrop && Interaction.CanPlaceHeldItem);
                if (!intoCrate && receiver == null) AppendLine(PickupKey, "Pickup", held.DropPrompt, cantDrop);
            }
            else if (looked != null)
            {
                // a crate with something in it: pickup takes the last thing out, throw lifts the crate itself
                Item next = looked.AsCrate != null ? looked.AsCrate.Last : null;
                if (next != null)
                {
                    AppendLine(PickupKey, "Pickup", string.Format(looked.AsCrate.TakePrompt, next.ItemName));
                    AppendLine(ThrowKey, "Throw", looked.PickupPrompt);
                }
                else
                {
                    AppendLine(PickupKey, "Pickup", looked.PickupPrompt);
                }
            }
            else if (crate != null && crate.IsFixed)
            {
                // looking into a fridge shelf: pickup takes the last thing put on it
                Item next = crate.Last;
                if (next != null) AppendLine(PickupKey, "Pickup", string.Format(crate.TakePrompt, next.ItemName));
            }
            else if (thing != null)
            {
                // greyed out while it can't be used yet, like the bed before the player is tired
                bool unavailable = thing is IInteractableNow now && !now.CanInteractNow;
                AppendLine(PickupKey, "Pickup", thing.InteractPrompt, unavailable);
            }
            else if (water != null)
            {
                AppendLine(UseKey, "Use", water.Prompt);
            }

            Text.text = _builder.ToString();

            if (NameText != null)
            {
                // the held item wins, then whatever is being looked at. looked at is only ever set while the hands are empty
                Item shown = held != null ? held : looked;
                string fixedName = held == null && crate != null && crate.IsFixed ? crate.DisplayName : null;
                NameText.text = shown != null ? shown.ItemName : !string.IsNullOrEmpty(fixedName) ? fixedName : thing != null ? thing.InteractName : water != null ? water.DisplayName : "";
            }
        }

        private void AppendLine(string fallbackKey, string actionName, string prompt, bool unavailable = false)
        {
            if (string.IsNullOrEmpty(prompt)) return;

            if (_builder.Length > 0) _builder.Append('\n');
            if (unavailable) _builder.Append("<color=#").Append(ColorUtility.ToHtmlStringRGBA(UnavailableColor)).Append('>');
            _builder.Append('[').Append(GetKeyName(actionName, fallbackKey)).Append("] ").Append(prompt);
            if (unavailable) _builder.Append("</color>");
        }

        private string GetKeyName(string actionName, string fallbackKey)
        {
#if ENABLE_INPUT_SYSTEM
            if (_playerInput != null && _playerInput.actions != null)
            {
                InputAction action = _playerInput.actions.FindAction(actionName);

                if (action != null)
                {
                    // use the first keyboard and mouse binding, or the first binding if there isn't one
                    int index = 0;

                    for (int i = 0; i < action.bindings.Count; i++)
                    {
                        if (action.bindings[i].groups.Contains("KeyboardMouse"))
                        {
                            index = i;
                            break;
                        }
                    }

                    if (action.bindings.Count > 0)
                    {
                        string display = action.GetBindingDisplayString(index);
                        if (!string.IsNullOrEmpty(display)) return display;
                    }
                }
            }
#endif
            return fallbackKey;
        }
    }
}
