using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this next to an AudioSource to keep its own 3D settings (spatial blend, rolloff, distances and so on) instead of
    /// the Sound Manager's 3D Sound settings, e.g. a buzzing light that should only be heard up close.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class KeepOwnSoundSettings : MonoBehaviour
    {
    }
}
