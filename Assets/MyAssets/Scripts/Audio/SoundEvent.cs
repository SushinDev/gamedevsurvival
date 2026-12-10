using System;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// One sound slot in the Inspector: a few clips to pick from at random, plus volume and pitch ranges so repeats
    /// don't sound the same. Empty (no clips) means "not assigned yet", which SoundManager reports as an error when it
    /// tries to play it.
    /// </summary>
    [Serializable]
    public class SoundEvent
    {
        [Tooltip("One of these is picked at random each time. Leave empty to fall back (where there is a fallback) or get a missing sound error")]
        public AudioClip[] Clips = new AudioClip[0];
        [Range(0.0f, 1.0f)] public float Volume = 1.0f;
        [Tooltip("Each play picks a random pitch between these. 1 is normal")]
        [Range(0.1f, 3.0f)] public float MinPitch = 0.95f;
        [Range(0.1f, 3.0f)] public float MaxPitch = 1.05f;

        private int _last = -1;

        /// <summary>True once at least one clip is assigned.</summary>
        public bool IsSet
        {
            get
            {
                if (Clips == null) return false;
                for (int i = 0; i < Clips.Length; i++) if (Clips[i] != null) return true;
                return false;
            }
        }

        /// <summary>A random assigned clip, trying not to pick the same one twice in a row. Null if none are assigned.</summary>
        public AudioClip PickClip()
        {
            if (!IsSet) return null;

            int count = 0;
            for (int i = 0; i < Clips.Length; i++) if (Clips[i] != null) count++;

            int pick = UnityEngine.Random.Range(0, count);
            if (count > 1 && pick == _last) pick = (pick + 1) % count;
            _last = pick;

            for (int i = 0, n = 0; i < Clips.Length; i++)
            {
                if (Clips[i] == null) continue;
                if (n == pick) return Clips[i];
                n++;
            }

            return null;
        }

        public float PickPitch() => UnityEngine.Random.Range(Mathf.Min(MinPitch, MaxPitch), Mathf.Max(MinPitch, MaxPitch));
    }
}
