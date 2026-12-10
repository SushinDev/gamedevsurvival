using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this on anything that makes the environment dirtier: poop, stains, dirty tissues, and so on.
    /// While it is active, the EnvironmentChecker around the player subtracts EnvironmentPenalty from the player's
    /// Environment if the player is close enough to see it.
    /// </summary>
    public class Dirt : MonoBehaviour
    {
        [Tooltip("Environment lost while this is near the player and visible")]
        public float EnvironmentPenalty = 1.0f;

        private void OnEnable() { EnvironmentChecker.Register(transform, EnvironmentPenalty); }
        private void OnDisable() { EnvironmentChecker.Unregister(transform); }

        private void OnValidate()
        {
            // editing the penalty while playing takes effect straight away
            if (Application.isPlaying && isActiveAndEnabled) EnvironmentChecker.Register(transform, EnvironmentPenalty);
        }
    }
}
