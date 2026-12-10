using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace StarterAssets
{
    /// <summary>Which mixer group a sound goes through.</summary>
    public enum SoundGroup
    {
        Player,
        Items,
        Computer,
        Ambience,
        Music,
    }

    /// <summary>
    /// Goes on the Master. Holds the mixer groups and the Default Item Sounds, and plays sounds for everything else:
    ///   SoundManager.Play(source, sound, ...)   plays a one-shot on an object's own AudioSource
    ///   SoundManager.PlayAt(sound, position, ...) plays a one-shot from a pool, for things about to be destroyed or with no AudioSource
    ///   SoundManager.StartLoop / StopLoop       for loops like peeing
    /// Anything that tries to play an empty sound gets a missing sound error, once per object type and slot,
    /// while Report Missing Sounds is ticked.
    /// The 3D Sound settings are used by every 3D sound in the game: the pool, and any AudioSource in the scene or played
    /// through here. 2D sources (Spatial Blend 0, like UI sounds) and sources with a Keep Own Sound Settings are left alone.
    /// </summary>
    [DisallowMultipleComponent]
    public class SoundManager : MonoBehaviour
    {
        public static SoundManager Instance { get; private set; }

        [Header("Item Sounds")]
        [Tooltip("Used by any item with no Sound Set, and for any slot an item's set leaves empty")]
        public ItemSoundSet DefaultItemSounds;

        [Header("Mixer")]
        public AudioMixer Mixer;
        public AudioMixerGroup PlayerGroup;
        public AudioMixerGroup ItemsGroup;
        public AudioMixerGroup ComputerGroup;
        public AudioMixerGroup AmbienceGroup;
        public AudioMixerGroup MusicGroup;

        [Header("3D Sound")]
        [Tooltip("How 3D every sound is. 1 is fully 3D: it comes from where it is and fades out with distance. Below 1, " +
                 "that much of it is heard everywhere at full volume, without direction. 0.9 keeps sounds placed in the " +
                 "room but still faintly heard from anywhere")]
        [Range(0.0f, 1.0f)] public float SpatialBlend = 0.9f;
        [Tooltip("How the 3D part fades with distance. Logarithmic is natural (drops fast close up, then slowly). " +
                 "Linear fades evenly down to nothing at Max Distance")]
        public AudioRolloffMode Rolloff = AudioRolloffMode.Logarithmic;
        [Tooltip("Sounds are at full volume within this distance")]
        [Min(0.01f)] public float MinDistance = 1.0f;
        [Tooltip("Sounds stop getting quieter past this distance (Logarithmic), or are silent by it (Linear)")]
        [Min(0.1f)] public float MaxDistance = 25.0f;
        [Tooltip("Degrees a sound is spread across the speakers. 0 is a pinpoint; larger feels wider and less one-sided up close")]
        [Range(0.0f, 360.0f)] public float Spread = 0.0f;
        [Tooltip("Pitch shift for moving sounds. 0 for none, which avoids wobbly sounds while turning or walking")]
        [Range(0.0f, 5.0f)] public float DopplerLevel = 0.0f;

        [Header("Pooled One-Shots")]
        [Tooltip("How many PlayAt sounds can play at once. The oldest is cut off when they're all busy")]
        [Min(1)] public int PoolSize = 16;

        [Header("Debug")]
        [Tooltip("Logs an error the first time each empty sound slot tries to play. Untick to silence them while working on other things")]
        public bool ReportMissingSounds = true;

        private readonly List<AudioSource> _pool = new List<AudioSource>();
        private int _next;
        private static readonly HashSet<string> Reported = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Reported.Clear(); Instance = null; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[Sound] There's more than one Sound Manager in the scene. Only the first one is used.", this);
                enabled = false;
                return;
            }

            Instance = this;

            // every 3D source already in the scene, like doors and lights that play their own sounds
            foreach (AudioSource source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Apply3D(source);

            if (DefaultItemSounds == null) Debug.LogError("[Sound] The Sound Manager has no Default Item Sounds set, so items without their own set can't make sounds.", this);
            if (Mixer == null) Debug.LogWarning("[Sound] The Sound Manager has no Mixer set. Sounds will still play, just not through the mixer.", this);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ---------- playing ----------

        /// <summary>
        /// Plays a one-shot on this AudioSource. If the source is missing, plays it from the pool at fallbackPosition instead.
        /// label says which slot it is in the missing sound error, e.g. "Poop Spawned".
        /// </summary>
        public static bool Play(AudioSource source, SoundEvent sound, Object context, string label, float volumeScale = 1.0f)
        {
            if (!Check(sound, context, label)) return false;

            if (source == null)
            {
                Vector3 where = context is Component c ? c.transform.position : Vector3.zero;
                return PlayAt(sound, where, SoundGroup.Items, context, label, volumeScale);
            }

            AudioClip clip = sound.PickClip();
            Apply3D(source);
            source.pitch = sound.PickPitch();
            source.PlayOneShot(clip, sound.Volume * volumeScale);
            return true;
        }

        /// <summary>Plays a one-shot at a point in the world from the pool. Keeps playing even if whatever made it is destroyed.</summary>
        public static bool PlayAt(SoundEvent sound, Vector3 position, SoundGroup group, Object context, string label, float volumeScale = 1.0f)
        {
            if (!Check(sound, context, label)) return false;

            AudioClip clip = sound.PickClip();

            if (Instance == null)
            {
                AudioSource.PlayClipAtPoint(clip, position, sound.Volume * volumeScale);
                return true;
            }

            AudioSource source = Instance.NextPooled();
            Apply3D(source);
            source.transform.position = position;
            source.outputAudioMixerGroup = Instance.GetGroup(group);
            source.pitch = sound.PickPitch();
            source.volume = 1.0f;
            source.PlayOneShot(clip, sound.Volume * volumeScale);
            return true;
        }

        /// <summary>Starts a looping sound on this AudioSource, if it isn't already playing it.</summary>
        public static bool StartLoop(AudioSource source, SoundEvent sound, Object context, string label)
        {
            if (!Check(sound, context, label)) return false;

            if (source == null)
            {
                ReportOnce(context, label + " (AudioSource)", "has no AudioSource for its " + label + " loop, so it can't play. Assign one in the Inspector.");
                return false;
            }

            if (source.isPlaying && source.loop) return true;

            Apply3D(source);
            source.clip = sound.PickClip();
            source.loop = true;
            source.pitch = sound.PickPitch();
            source.volume = sound.Volume;
            source.Play();
            return true;
        }

        /// <summary>
        /// Stops a loop started with StartLoop. Safe to call every frame: once stopped, the source is no longer marked as
        /// looping, so later calls leave alone any one-shots playing on the same source (like the Consumed sound on the mouth).
        /// </summary>
        public static void StopLoop(AudioSource source)
        {
            if (source == null || !source.loop) return;

            source.Stop();
            source.loop = false;
            source.clip = null;
        }

        // ---------- item sounds ----------

        /// <summary>
        /// The sound for this item slot: the item's own set first, then the Default Item Sounds. Null if nothing is assigned anywhere.
        /// </summary>
        public static SoundEvent FindItemSound(ItemSoundSet set, ItemSound sound)
        {
            SoundEvent found = set != null ? set.Find(sound) : null;
            if (found != null) return found;

            ItemSoundSet fallback = Instance != null ? Instance.DefaultItemSounds : null;
            return fallback != null && fallback != set ? fallback.Find(sound) : null;
        }

        /// <summary>The set whose impact settings an item uses: its own, or the default.</summary>
        public static ItemSoundSet ImpactSettingsFor(ItemSoundSet set)
        {
            if (set != null) return set;
            return Instance != null ? Instance.DefaultItemSounds : null;
        }

        // ---------- setup helpers ----------

        public AudioMixerGroup GetGroup(SoundGroup group)
        {
            switch (group)
            {
                case SoundGroup.Player: return PlayerGroup;
                case SoundGroup.Items: return ItemsGroup;
                case SoundGroup.Computer: return ComputerGroup;
                case SoundGroup.Ambience: return AmbienceGroup;
                case SoundGroup.Music: return MusicGroup;
                default: return null;
            }
        }

        /// <summary>Puts an AudioSource through the right mixer group if it isn't routed anywhere yet, and gives it the 3D Sound settings.</summary>
        public static void Route(AudioSource source, SoundGroup group)
        {
            if (source == null || Instance == null) return;
            Apply3D(source);
            if (source.outputAudioMixerGroup == null) source.outputAudioMixerGroup = Instance.GetGroup(group);
        }

        /// <summary>
        /// Gives a source the 3D Sound settings. Left alone: 2D sources (Spatial Blend 0, like UI sounds) and any with a
        /// Keep Own Sound Settings. One with a Sound Range gets that range instead. Called on every play, so changing the settings during play takes effect on the next sound.
        /// </summary>
        public static void Apply3D(AudioSource source)
        {
            if (source == null || Instance == null) return;
            if (source.spatialBlend <= 0.0f && !Instance.IsPooled(source)) return;
            if (source.GetComponent<KeepOwnSoundSettings>() != null) return;

            // a sound that should only be heard nearby
            SoundRange range = source.GetComponent<SoundRange>();
            if (range != null)
            {
                range.Range.ApplyTo(source);
                return;
            }

            SoundManager s = Instance;
            source.spatialBlend = Mathf.Max(0.001f, s.SpatialBlend); // never quite 0, or it would count as a UI sound next time
            source.rolloffMode = s.Rolloff;
            source.minDistance = s.MinDistance;
            source.maxDistance = Mathf.Max(s.MinDistance + 0.01f, s.MaxDistance);
            source.spread = s.Spread;
            source.dopplerLevel = s.DopplerLevel;
        }

        private bool IsPooled(AudioSource source) => source.transform.parent == transform && _pool.Contains(source);

        // ---------- internals ----------

        private static bool Check(SoundEvent sound, Object context, string label)
        {
            if (sound != null && sound.IsSet) return true;
            ReportOnce(context, label, "has no sound assigned for '" + label + "'. Assign one in the Inspector.");
            return false;
        }

        // one report per kind of object and slot, so 30 spawned poops don't log 30 errors
        private static void ReportOnce(Object context, string label, string message)
        {
            if (Instance != null && !Instance.ReportMissingSounds) return;

            string owner = context != null ? CleanName(context.name) : "Something";
            string key = owner + "|" + (context != null ? context.GetType().Name : "") + "|" + label;
            if (!Reported.Add(key)) return;

            Debug.LogError("[Sound] " + owner + " " + message, context);
        }

        /// <summary>
        /// Item version of the missing sound report: once per sound set and slot, since every item using that set is
        /// missing the same thing. The message says which set to fill in.
        /// </summary>
        public static void ReportMissingItemSound(Item item, ItemSoundSet set, ItemSound sound)
        {
            if (Instance != null && !Instance.ReportMissingSounds) return;

            ItemSoundSet defaults = Instance != null ? Instance.DefaultItemSounds : null;
            string setName = set != null ? set.name : "(none)";
            if (!Reported.Add("item|" + setName + "|" + sound)) return;

            string where = set != null
                ? "its sound set '" + set.name + "'" + (defaults != null ? " or the default set '" + defaults.name + "'" : "")
                : (defaults != null ? "the default set '" + defaults.name + "' (it has no set of its own)" : "a sound set (there's no Default Item Sounds on the Sound Manager either)");

            Debug.LogError("[Sound] " + CleanName(item.name) + " has no '" + sound + "' sound. Fill in the " + sound + " slot of " + where +
                           ". Other items using the same set won't report it again.", item);
        }

        // "Food (3)(Clone)" -> "Food"
        private static string CleanName(string name)
        {
            name = name.Replace("(Clone)", "").Trim();
            return System.Text.RegularExpressions.Regex.Replace(name, @"\s*\(\d+\)$", "");
        }

        private AudioSource NextPooled()
        {
            // a free one if there is one
            for (int i = 0; i < _pool.Count; i++)
            {
                if (_pool[i] != null && !_pool[i].isPlaying) return _pool[i];
            }

            if (_pool.Count < PoolSize)
            {
                GameObject go = new GameObject("PooledSound " + _pool.Count);
                go.transform.SetParent(transform, false);
                AudioSource source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1.0f;
                _pool.Add(source);
                return source;
            }

            // all busy: cut off the oldest
            AudioSource oldest = _pool[_next];
            _next = (_next + 1) % _pool.Count;
            oldest.Stop();
            return oldest;
        }
    }
}
