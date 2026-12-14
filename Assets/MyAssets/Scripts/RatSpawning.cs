using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Goes on the Master. Decides how often rats appear, for the whole game.
    /// Every RatSpawner in the scene signs up here, and whenever a rat is due one of them, picked at random, spawns it.
    /// So the rate is the total for the house, however many spawners there are.
    ///
    /// The rate goes up with how much there is to attract rats. Every few seconds the scene is scanned:
    ///   attraction = (things rats can eat x Food Multiplier) + (things with a Dirt component x Dirt Multiplier)
    ///   rats per minute = Base Rats Per Minute x attraction, never below Min Rats Per Minute (or above Max, if set)
    /// Something that is both edible and dirt, like poop, counts in both.
    /// </summary>
    [DisallowMultipleComponent]
    public class RatSpawning : MonoBehaviour
    {
        public static RatSpawning Instance { get; private set; }

        [Tooltip("Off, no rats spawn at all")]
        public bool SpawningEnabled = true;
        [Tooltip("No new rats while there are this many alive in the scene. 0 means no limit")]
        [Min(0)] public int MaxRats = 20;

        [Header("Rate")]
        [Tooltip("Rats per minute when the attraction is exactly 1, counting all spawners together. The attraction scales it up or down")]
        [Min(0.0f)] public float BaseRatsPerMinute = 1.0f;
        [Tooltip("Added to the attraction for every thing rats can eat: food, poop, and the food inside crates")]
        [Min(0.0f)] public float FoodMultiplier = 0.05f;
        [Tooltip("Added to the attraction for every thing with a Dirt component: poop, splats, stains, tissues, old bills, dead rats")]
        [Min(0.0f)] public float DirtMultiplier = 0.05f;
        [Tooltip("The slowest rats ever come, however clean the house is. 0.05 is one every 20 minutes. 0 lets a spotless house have no rats")]
        [Min(0.0f)] public float MinRatsPerMinute = 0.05f;
        [Tooltip("The fastest rats ever come, however filthy the house is. 0 means no limit")]
        [Min(0.0f)] public float MaxRatsPerMinute = 0.0f;
        [Tooltip("Seconds between scans of the scene for food and dirt")]
        [Min(0.1f)] public float ScanInterval = 2.0f;

        [Header("Live (read only)")]
        [SerializeField] private int _foodCount;
        [SerializeField] private int _dirtCount;
        [SerializeField] private float _attraction;
        [SerializeField] private float _ratsPerMinute;
        [Tooltip("Seconds until the next rat, at the current rate")]
        [SerializeField] private float _secondsUntilNextRat;

        /// <summary>How many rats come a minute right now.</summary>
        public float RatsPerMinute => _ratsPerMinute;
        public int FoodCount => _foodCount;
        public int DirtCount => _dirtCount;

        // how close the next rat is: 0 just after one, 1 when it's due. kept as progress rather than a countdown so a change in
        // the rate takes effect straight away, without waiting out the old timer
        private float _progress;
        private float _scanTimer;
        // a rat that's due but has only watched spawners waits this long before trying again
        private float _retryTimer;
        private const float RetrySeconds = 0.5f;
        // the last SpawnRat failed only because the player was looking
        private bool _watched;

        private static readonly List<RatSpawner> Spawners = new List<RatSpawner>();

        public float SecondsUntilNextRat => _secondsUntilNextRat;

        public static void Register(RatSpawner spawner)
        {
            if (!Spawners.Contains(spawner)) Spawners.Add(spawner);
        }

        public static void Unregister(RatSpawner spawner) => Spawners.Remove(spawner);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[RatSpawning] There's more than one RatSpawning in the scene. Only the first one is used.", this);
                enabled = false;
                return;
            }

            Instance = this;
        }

        private void Start()
        {
            Scan();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnValidate()
        {
            // settings changed while playing show up straight away
            if (Application.isPlaying && Instance == this) Scan();
        }

        private void Update()
        {
            _scanTimer -= Time.deltaTime;
            if (_scanTimer <= 0.0f) Scan();

            if (!SpawningEnabled || _ratsPerMinute <= 0.0f) return;

            _progress += _ratsPerMinute / 60.0f * Time.deltaTime;
            _secondsUntilNextRat = Mathf.Max(0.0f, (1.0f - _progress) * 60.0f / _ratsPerMinute);
            if (_progress < 1.0f) return;

            // only ever one at a time, even after a long frame
            _progress = 1.0f;
            _retryTimer -= Time.deltaTime;
            if (_retryTimer > 0.0f) return;

            // the player looking only puts it off: it comes as soon as they look away
            if (!SpawnRat() && _watched) _retryTimer = RetrySeconds;
            else _progress = 0.0f;
        }

        /// <summary>Counts the food and dirt in the scene and works out the rate from them.</summary>
        public void Scan()
        {
            _scanTimer = ScanInterval;

            _foodCount = 0;
            foreach (Item item in Item.All)
            {
                if (item != null && (item.IsFood || item.IsPoisonFood)) _foodCount++;
            }

            _dirtCount = FindObjectsByType<Dirt>(FindObjectsSortMode.None).Length;

            _attraction = _foodCount * FoodMultiplier + _dirtCount * DirtMultiplier;
            float rate = BaseRatsPerMinute * _attraction;
            if (MaxRatsPerMinute > 0.0f) rate = Mathf.Min(rate, MaxRatsPerMinute);
            _ratsPerMinute = Mathf.Max(MinRatsPerMinute, rate);
        }

        /// <summary>Spawns one rat at a random spawner right now, if the rat limit allows it.</summary>
        [ContextMenu("Spawn Rat Now")]
        public bool SpawnRat()
        {
            _watched = false;

            if (MaxRats > 0 && CountRats() >= MaxRats) return false;

            // try spawners in a random order so one that can't spawn doesn't block the rest
            List<RatSpawner> order = new List<RatSpawner>(Spawners);
            for (int i = 0; i < order.Count; i++)
            {
                int j = Random.Range(i, order.Count);
                (order[i], order[j]) = (order[j], order[i]);
            }

            foreach (RatSpawner spawner in order)
            {
                if (spawner == null || !spawner.isActiveAndEnabled) continue;
                if (spawner.Spawn() != null) return true;
                if (spawner.WasWatched) _watched = true;
            }

            if (Spawners.Count == 0) Debug.LogWarning("[RatSpawning] Time for a rat, but there are no Rat Spawners in the scene.", this);
            return false;
        }

        private static int CountRats()
        {
            int alive = 0;
            foreach (CritterBrain critter in FindObjectsByType<CritterBrain>(FindObjectsSortMode.None))
            {
                if (!critter.IsDead) alive++;
            }
            return alive;
        }
    }
}
