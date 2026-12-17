using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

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
        [Tooltip("The same, while a controller is being used")]
        public string ControllerFormat = "[{0}]";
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
            // the touch screen has a button of its own for it
            Label.enabled = able && !InputMode.IsTouch;
            // read every time, so a rebound key shows straight away
            if (able) Label.text = string.Format(InputMode.IsController ? ControllerFormat : Format, KeyName());
        }

        private void OnEnable() => InputMode.Changed += RefreshNow;
        private void OnDisable() => InputMode.Changed -= RefreshNow;
        private void RefreshNow() => _timer = 0.0f;

        // the same rules PlayerActions goes by
        private bool CanDoIt()
        {
            if (_passOut != null && _passOut.IsOut) return false;

            return Action == Need.Pee
                ? _stats.PeeNeed > Player.PeeStartThreshold || GameMaster.CheatInfinitePee
                : Player.CanPoop;
        }

        private string KeyName()
        {
            PlayerInput input = Player.GetComponent<PlayerInput>();
            return InputMode.Label(input != null ? input.actions : null, Action.ToString(), Action == Need.Pee ? "X" : "CTRL");
        }
    }
}
