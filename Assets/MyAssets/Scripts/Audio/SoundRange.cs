using System;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// How far a sound carries: fully 3D and gone by Max Distance, instead of the Sound Manager's 3D Sound settings (which
    /// are made for sounds in front of the player and can be heard faintly from anywhere).
    /// </summary>
    [Serializable]
    public class SoundRangeSettings
    {
        [Tooltip("How 3D it is. 1 is fully 3D: it's only heard near where it is, never from across the house")]
        [Range(0.0f, 1.0f)] public float SpatialBlend = 1.0f;
        [Tooltip("Linear fades evenly down to silent at Max Distance. Logarithmic is more natural but never quite goes silent")]
        public AudioRolloffMode Rolloff = AudioRolloffMode.Linear;
        [Tooltip("Full volume within this distance (meters)")]
        [Min(0.01f)] public float MinDistance = 1.0f;
        [Tooltip("Silent by this distance (meters), with Linear rolloff")]
        [Min(0.1f)] public float MaxDistance = 10.0f;
        [Tooltip("Degrees it's spread across the speakers. 0 is a pinpoint")]
        [Range(0.0f, 360.0f)] public float Spread = 0.0f;

        public void ApplyTo(AudioSource source)
        {
            if (source == null) return;
            source.spatialBlend = Mathf.Max(0.001f, SpatialBlend); // never quite 0, or it would count as a UI sound
            source.rolloffMode = Rolloff;
            source.minDistance = MinDistance;
            source.maxDistance = Mathf.Max(MinDistance + 0.01f, MaxDistance);
            source.spread = Spread;
            source.dopplerLevel = 0.0f;
        }
    }

    /// <summary>
    /// Put this next to an AudioSource for a sound the player didn't cause and doesn't need to hear from far away, like a rat
    /// squeaking or a fridge humming. That source uses the range here instead of the Sound Manager's 3D Sound settings,
    /// so it's only heard nearby. Changes here take effect on the next sound it plays.
    /// </summary>
    public class SoundRange : MonoBehaviour
    {
        public SoundRangeSettings Range = new SoundRangeSettings();
    }
}
