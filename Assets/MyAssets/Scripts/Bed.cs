using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this on the bed (or a parent of its collider). Using it puts the player to sleep until the next morning,
    /// through the player's PassOut, which also wakes them here after passing out. Only once they're tired (Rest at or below
    /// Max Rest To Sleep on PassOut): until then the prompt says Not Tired, greyed out.
    /// </summary>
    public class Bed : MonoBehaviour, IInteractable, IInteractableNow
    {
        public string Name = "Bed";
        public string Prompt = "Sleep";
        [Tooltip("Shown instead of the prompt while the player isn't tired enough to sleep (Rest above Max Rest To Sleep on PassOut)")]
        public string NotTiredPrompt = "Not tired";

        private PassOut _player;

        public string InteractName => Name;

        public string InteractPrompt => CanInteractNow ? Prompt : NotTiredPrompt;

        public bool CanInteractNow
        {
            get
            {
                if (_player == null) _player = FindFirstObjectByType<PassOut>();
                return _player == null || _player.CanSleep;
            }
        }

        public void Interact(PlayerInteraction player)
        {
            PassOut sleeper = player != null ? player.GetComponent<PassOut>() : null;
            if (sleeper != null) sleeper.Sleep();
        }
    }
}
