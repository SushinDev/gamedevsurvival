using TMPro;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StarterAssets
{
    /// <summary>
    /// Shows the key for peeing or pooping next to its stat bar, like [X Key], while the player is able to do it. The key
    /// is read from the player's input bindings, so it stays right if the controls change. Put it on the stat bar.
    /// </summary>
    public class ActionKeyHint : MonoBehaviour
    {
        public enum Need { Pee, Poop }

        public Need Action = Need.Pee;
        [Tooltip("Where the key is written")]
        public TMP_Text Label;
        [Tooltip("{0} is the key's name")]
        public string Format = "[{0} Key]";
        [Tooltip("The player. Found in the scene if left empty")]
        public PlayerActions Player;

        private const float Interval = 0.2f;
        private PlayerStats _stats;
        private PassOut _passOut;
        private float _timer;

        private void Start()
        {
            if (Player == null) Player = FindFirstObjectByType<PlayerActions>();
            if (Player != null)
            {
                _stats = Player.GetComponent<PlayerStats>();
                _passOut = Player.GetComponent<PassOut>();
            }
            if (Label != null) Label.enabled = false;
        }

        private void Update()
        {
            if (Label == null || _stats == null) return;

            _timer -= Time.unscaledDeltaTime;
            if (_timer > 0.0f) return;
            _timer = Interval;

            bool able = CanDoIt();
            Label.enabled = able;
            // read every time, so a rebound key shows straight away
            if (able) Label.text = string.Format(Format, KeyName());
        }

        // the same rules PlayerActions goes by
        private bool CanDoIt()
        {
            if (_passOut != null && _passOut.IsOut) return false;

            return Action == Need.Pee
                ? _stats.PeeNeed > Player.PeeStartThreshold || GameMaster.CheatInfinitePee
                : _stats.PoopNeed >= Player.PoopManualThreshold || GameMaster.CheatInfinitePoop;
        }

        private string KeyName()
        {
            string fallback = Action == Need.Pee ? "X" : "CTRL";
#if ENABLE_INPUT_SYSTEM
            PlayerInput input = Player.GetComponent<PlayerInput>();
            InputAction action = input != null && input.actions != null ? input.actions.FindAction(Action.ToString()) : null;
            if (action == null || action.bindings.Count == 0) return fallback;

            // the first keyboard and mouse binding, or the first binding if there isn't one
            int index = 0;
            for (int i = 0; i < action.bindings.Count; i++)
            {
                if (action.bindings[i].groups != null && action.bindings[i].groups.Contains("KeyboardMouse"))
                {
                    index = i;
                    break;
                }
            }

            string path = action.bindings[index].effectivePath ?? "";
            if (path.ToLowerInvariant().Contains("ctrl")) return "CTRL";

            string display = action.GetBindingDisplayString(index, InputBinding.DisplayStringOptions.DontIncludeInteractions);
            return string.IsNullOrEmpty(display) ? fallback : display.Replace("Left ", "").Replace("Right ", "").ToUpperInvariant();
#else
            return fallback;
#endif
        }
    }
}
