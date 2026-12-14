using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Water the player can drink from, like the water in the sink: with empty hands, hold Use while looking at it. It works
    /// like drinking the Drink item, only weaker and with no Inspiration, and it never runs out. Put it on the water object.
    /// </summary>
    public class DrinkableWater : MonoBehaviour
    {
        /// <summary>Every switched on water, for PlayerInteraction to look for.</summary>
        public static readonly List<DrinkableWater> All = new List<DrinkableWater>();

        public string DisplayName = "Water";
        public string Prompt = "Drink";

        [Tooltip("The drink this works like. Its stat changes and drinking sound are used")]
        public Item Drink;
        [Tooltip("How strong the water is next to that drink, per second of drinking. 0.25 quenches a quarter as fast")]
        [Range(0.0f, 1.0f)] public float Strength = 0.25f;
        [Tooltip("Splashes where the player is drinking from, while they drink")]
        public ParticleSystem Splash;

        private Renderer _renderer;

        private void Awake()
        {
            _renderer = GetComponent<Renderer>();
            if (Drink == null) Debug.LogWarning("DrinkableWater: no Drink set, so drinking it does nothing.", this);
        }

        private void OnEnable() => All.Add(this);

        private void OnDisable()
        {
            All.Remove(this);
            StopSplash();
        }

        /// <summary>Where a ray from above crosses the water's surface, if it does within maxDistance.</summary>
        public bool TryHit(Ray ray, float maxDistance, out float distance)
        {
            distance = 0.0f;
            if (_renderer == null || ray.direction.y >= -0.0001f) return false;

            Bounds bounds = _renderer.bounds;
            distance = (bounds.max.y - ray.origin.y) / ray.direction.y;
            if (distance <= 0.0f || distance > maxDistance) return false;

            Vector3 point = ray.GetPoint(distance);
            return point.x >= bounds.min.x && point.x <= bounds.max.x && point.z >= bounds.min.z && point.z <= bounds.max.z;
        }

        /// <summary>Gives the player a moment's worth of drinking.</summary>
        public void DrinkFor(PlayerStats user, float seconds)
        {
            if (Drink == null) return;
            PlaytestLog.Count("Drank from the sink (seconds)", seconds);
            PlaytestLog.First("drink");

            // the share of a whole drink that would go down in this time, weakened
            float share = Drink.HPPerSecond * seconds / Drink.MaxHP * Strength;
            Drink.ApplyShare(user, share, true);
        }

        public void SplashAt(Vector3 point)
        {
            if (Splash == null) return;

            Splash.transform.position = point;
            if (!Splash.isEmitting) Splash.Play(true);
        }

        public void StopSplash()
        {
            if (Splash != null && Splash.isEmitting) Splash.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
