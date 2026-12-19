using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// A trigger volume for throwing things away, like a trash chute. Items lying in it when a day ends (the player wakes up
    /// in bed after sleeping or passing out) are destroyed, and a trash fee for them is added to that morning's rent. The wall
    /// calendar shows the fee while anything is in it. Put it on an object with a trigger collider (box, sphere, capsule or
    /// convex mesh).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class TrashZone : MonoBehaviour
    {
        [Header("Fee")]
        [Tooltip("Charged for each item in the zone at the end of the day. Items stored in a crate in the zone count too")]
        [Min(0.0f)] public float CostPerItem = 5.0f;
        [Tooltip("Charged once on top, whenever there's anything in the zone at all. 0 for none")]
        [Min(0.0f)] public float BaseFee = 0.0f;
        [Tooltip("Live critters (like rats) wandering through the zone count as trash and are thrown away too. " +
                 "Off, only dead ones are")]
        public bool IncludeLiveCritters = false;

        [Header("Checking")]
        [Tooltip("How often (seconds) the zone checks what's in it, for the calendar")]
        [Min(0.02f)] public float CheckInterval = 0.25f;

        /// <summary>Every trash zone in the scene.</summary>
        public static readonly List<TrashZone> All = new List<TrashZone>();

        /// <summary>True if this is, or is part of, something lying in a trash zone. It counts for less dirt there.</summary>
        public static bool Holds(Transform thing)
        {
            for (int i = 0; i < All.Count; i++)
            {
                List<Item> found = All[i]._found;
                for (int j = 0; j < found.Count; j++)
                {
                    if (found[j] != null && thing.IsChildOf(found[j].transform)) return true;
                }
            }

            return false;
        }

        /// <summary>Fires when the fee of any trash zone changes, with the total fee of all of them.</summary>
        public static event Action<float> OnTotalCostChanged;

        /// <summary>The trash fee of every zone together, as it would be charged right now.</summary>
        public static float TotalCost
        {
            get
            {
                float total = 0.0f;
                for (int i = 0; i < All.Count; i++) total += All[i].CurrentCost;
                return total;
            }
        }

        /// <summary>
        /// Destroys what's in every zone and returns the total fee for it. Called by the DayCycle when the player wakes to a
        /// new day.
        /// </summary>
        public static float CollectAll()
        {
            float total = 0.0f;
            // a copy, in case collecting changes the list
            foreach (TrashZone zone in All.ToArray()) total += zone.Collect();
            return total;
        }

        /// <summary>This zone's fee as it would be charged right now. 0 while it's empty.</summary>
        public float CurrentCost { get; private set; }

        /// <summary>How many items are in the zone, counting the ones inside crates.</summary>
        public int ItemCount { get; private set; }

        private Collider _zone;
        private float _checkTimer;
        private readonly List<Item> _found = new List<Item>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
            OnTotalCostChanged = null;
        }

        private void Awake()
        {
            _zone = GetComponent<Collider>();
            if (!_zone.isTrigger) Debug.LogWarning("TrashZone: '" + name + "' has a collider that isn't a trigger, so items will bump off it.", this);
        }

        private void OnEnable()
        {
            All.Add(this);
            Refresh();
        }

        private void OnDisable()
        {
            All.Remove(this);
            SetCost(0, 0.0f);
        }

        private void Update()
        {
            _checkTimer -= Time.deltaTime;
            if (_checkTimer > 0.0f) return;
            _checkTimer = CheckInterval;
            Refresh();
        }

        /// <summary>Checks what's in the zone now, updating the fee.</summary>
        public void Refresh()
        {
            FindItems(_found);

            int count = 0;
            for (int i = 0; i < _found.Count; i++)
            {
                // an empty crate goes for free: it's cleared away overnight anyway
                Crate crate = _found[i].AsCrate;
                if (crate == null) count++;
                else if (crate.Count > 0) count += 1 + crate.Count;
            }

            SetCost(count, count > 0 ? BaseFee + CostPerItem * count : 0.0f);
        }

        /// <summary>Destroys everything in the zone (crates with their contents) and returns the fee for it.</summary>
        public float Collect()
        {
            Refresh();
            float cost = CurrentCost;
            if (_found.Count > 0) PlaytestLog.Event("Trash collected overnight: " + _found.Count + " items");

            foreach (Item item in _found)
            {
                if (item == null) continue;

                // a crate lets go of what's in it when it's destroyed, so those go first
                if (item.AsCrate != null)
                {
                    foreach (Item stored in item.AsCrate.ReleaseAll()) Throw(stored);
                }

                Throw(item);
            }

            _found.Clear();
            SetCost(0, 0.0f);
            return cost;
        }

        private static void Throw(Item item)
        {
            if (item == null) return;
            item.gameObject.SetActive(false);
            Destroy(item.gameObject);
        }

        // items lying in the zone. ones held by the player or stored in a crate don't count by themselves (a crate's
        // contents are counted with it)
        private void FindItems(List<Item> found)
        {
            found.Clear();
            if (_zone == null || !_zone.enabled) return;

            Bounds zoneBounds = _zone.bounds;
            for (int i = 0; i < Item.All.Count; i++)
            {
                Item item = Item.All[i];
                if (item == null || item.IsHeld || item.InContainer) continue;

                if (!IncludeLiveCritters)
                {
                    CritterBrain critter = item.GetComponent<CritterBrain>();
                    if (critter != null && !critter.IsDead) continue;
                }

                Vector3 point = ItemCenter(item);
                if (!zoneBounds.Contains(point)) continue;

                // ClosestPoint gives the point itself when it's inside the collider
                if ((_zone.ClosestPoint(point) - point).sqrMagnitude > 0.0001f) continue;

                found.Add(item);
            }
        }

        private static Vector3 ItemCenter(Item item)
        {
            Rigidbody body = item.GetComponent<Rigidbody>();
            return body != null ? body.worldCenterOfMass : item.transform.position;
        }

        private void SetCost(int count, float cost)
        {
            ItemCount = count;
            if (Mathf.Approximately(cost, CurrentCost)) return;

            CurrentCost = cost;
            OnTotalCostChanged?.Invoke(TotalCost);
        }
    }
}
