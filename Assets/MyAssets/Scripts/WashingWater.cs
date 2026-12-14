using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Water that washes dirty things, like the water in the sink. Any item with a Clean Prefab that touches it (dropped in,
    /// placed on it, or dipped in while held) is swapped for its clean version, with a sparkle. Put it on the water object.
    /// The water's area is its renderer (or collider) bounds, reaching Depth below the surface and a little above it.
    /// </summary>
    public class WashingWater : MonoBehaviour
    {
        [Tooltip("How far below the water's surface still counts as in the water, in metres")]
        [Min(0.0f)] public float Depth = 0.3f;
        [Tooltip("How far above the surface counts as touching it, in metres, so something resting on top is washed too")]
        [Min(0.0f)] public float Above = 0.03f;
        [Tooltip("Seconds between checks for dirty things in the water")]
        [Min(0.02f)] public float CheckInterval = 0.1f;

        [Header("Sounds")]
        [Tooltip("Optional. Played where something is washed clean")]
        public SoundEvent WashSound = new SoundEvent();

        private Renderer _renderer;
        private Collider _collider;
        private float _timer;
        private readonly List<Item> _toWash = new List<Item>();

        private void Awake()
        {
            _renderer = GetComponent<Renderer>();
            _collider = GetComponent<Collider>();
        }

        private void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer > 0.0f) return;
            _timer = CheckInterval;

            if (!TryGetArea(out Bounds area)) return;

            // gathered first, as washing swaps items and changes the list being looked through
            _toWash.Clear();
            foreach (Item item in Item.All)
            {
                if (item == null || item.CleanPrefab == null || item.InContainer || !item.gameObject.activeInHierarchy) continue;
                if (TryGetItemBounds(item, out Bounds bounds) && bounds.Intersects(area)) _toWash.Add(item);
            }

            foreach (Item item in _toWash)
            {
                Vector3 at = item.transform.position;
                if (item.MakeClean() == null) continue;
                PlaytestLog.Count("Washed dirty items");
                if (WashSound != null && WashSound.IsSet)
                    SoundManager.PlayAt(WashSound, at, SoundGroup.Items, this, "Wash Sound");
            }
        }

        // the water's surface spread out flat, from Depth below it to Above over it
        private bool TryGetArea(out Bounds area)
        {
            area = default;
            if (_renderer != null) area = _renderer.bounds;
            else if (_collider != null) area = _collider.bounds;
            else return false;

            float surface = area.max.y;
            Vector3 min = new Vector3(area.min.x, surface - Depth, area.min.z);
            Vector3 max = new Vector3(area.max.x, surface + Above, area.max.z);
            area.SetMinMax(min, max);
            return true;
        }

        // what the item looks like, so held items count too (their colliders are off while held)
        private static bool TryGetItemBounds(Item item, out Bounds bounds)
        {
            bounds = default;
            bool found = false;

            foreach (Renderer shape in item.GetComponentsInChildren<Renderer>())
            {
                if (!shape.enabled || shape is ParticleSystemRenderer) continue;
                if (!found) { bounds = shape.bounds; found = true; }
                else bounds.Encapsulate(shape.bounds);
            }

            return found;
        }

        private void OnDrawGizmosSelected()
        {
            if (_renderer == null) _renderer = GetComponent<Renderer>();
            if (_collider == null) _collider = GetComponent<Collider>();
            if (!TryGetArea(out Bounds area)) return;

            Gizmos.color = new Color(0.3f, 0.7f, 1.0f, 0.8f);
            Gizmos.DrawWireCube(area.center, area.size);
        }
    }
}
