using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this next to the Item on a crate. The crate holds up to Capacity other items, laid out in a grid inside it.
    /// Stored items are frozen in place: visible, but they can't be picked up, collided with or eaten on their own.
    ///   - Pickup while looking at it with empty hands takes out the last item put in. Throw picks up the crate itself.
    ///     An empty crate is picked up with Pickup like anything else.
    ///   - Pickup while looking at it holding an item puts the item in (Use still uses the item).
    ///   - Use while holding the crate puts the item being aimed at into it, scooping it up from where it is.
    ///   - Items dropped or thrown into the Opening trigger are caught and stored.
    ///   - Rats treat it as food while it holds anything edible, and eat it. When the crate is destroyed for any reason
    ///     the items inside wake up where they are, rather than being spawned.
    ///   - Use while holding it in front of an open Fridge moves everything inside onto the fridge's shelves instead.
    /// It also works without an Item, as a fixed part of the scene like a fridge shelf. Then it can't be picked up, rats never
    /// go for it, and it needs a Save Key so its contents are saved. Its Opening must be on the same object as the Crate.
    /// </summary>
    [DefaultExecutionOrder(1000)] // after PlayerInteraction has moved a held crate, so the contents never lag behind it
    public class Crate : MonoBehaviour, IUsable, IUseCanMiss, IUsePrompt
    {
        [Header("Fixed Crates")]
        [Tooltip("Only for a crate that isn't an item, like a fridge shelf: the name shown while looking at it")]
        public string DisplayName = "";
        [Tooltip("Only for a crate that isn't an item: a name no other crate in the scene has, so the save file knows which crate its items were in")]
        public string SaveKey = "";

        private static readonly Dictionary<string, Crate> Fixed = new Dictionary<string, Crate>();

        /// <summary>The fixed (non-item) crate with this Save Key, or null.</summary>
        public static Crate FindFixed(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            return Fixed.TryGetValue(key, out Crate crate) && crate != null ? crate : null;
        }

        /// <summary>True if this crate is a fixed part of the scene rather than an item that can be carried.</summary>
        public bool IsFixed => _item == null;

        [Header("Contents")]
        [Tooltip("Most items the crate can hold")]
        [Min(1)] public int Capacity = 10;

        [Header("Inside")]
        [Tooltip("Middle of the space inside the crate, relative to the crate. The items sit on the bottom of this box")]
        public Vector3 InsideCenter = new Vector3(0.0f, 0.25f, 0.0f);
        [Tooltip("Size of the space inside the crate. Items are spread out in a grid across its floor")]
        public Vector3 InsideSize = new Vector3(0.9f, 0.4f, 0.9f);
        [Tooltip("Items laid out per layer before starting another layer on top. 0 puts them all in one layer")]
        [Min(0)] public int ItemsPerLayer = 0;
        [Tooltip("How far up each extra layer sits")]
        [Min(0.0f)] public float LayerHeight = 0.12f;
        [Tooltip("Random turn given to each item, in degrees, so they don't look too perfectly lined up")]
        [Range(0.0f, 45.0f)] public float TurnJitter = 10.0f;

        [Header("Catching")]
        [Tooltip("Store items that are dropped or thrown into the Opening")]
        public bool CatchDroppedItems = true;
        [Tooltip("A trigger collider over the top of the crate. Items that land in it are stored")]
        public Collider Opening;
        [Tooltip("Only catches items, or lets them be put in, while tipped less than this many degrees from upright")]
        [Range(0.0f, 180.0f)] public float CatchAngle = 45.0f;

        [Header("Spilling")]
        [Tooltip("Tipped further than this many degrees from upright, everything inside falls out. 90 is on its side, 180 upside down. " +
                 "Above 90 so it doesn't spill while carried and looking straight down")]
        [Range(0.0f, 180.0f)] public float SpillAngle = 100.0f;

        /// <summary>How far the crate is tipped from upright, in degrees.</summary>
        public float TipAngle => Vector3.Angle(transform.up, Vector3.up);

        [Header("Prompts")]
        [Tooltip("Shown next to the pickup key when looking at a crate with something in it, with empty hands. {0} is the item's name")]
        public string TakePrompt = "Take {0}";
        [Tooltip("Shown next to the pickup key when looking at the crate while holding something that fits")]
        public string PutInPrompt = "Put in crate";

        /// <summary>Raised whenever an item goes in or comes out of any crate.</summary>
        public static event Action<Crate> ContentsChanged;

        public int Count => _slots.Count;
        public bool IsFull => _slots.Count >= Capacity;
        /// <summary>The item Use would take out next (the last one put in), or null if empty.</summary>
        public Item Last => _slots.Count > 0 ? _slots[_slots.Count - 1].Item : null;

        /// <summary>True if anything inside is something a rat would eat.</summary>
        public bool ContainsEdible
        {
            get
            {
                for (int i = 0; i < _slots.Count; i++)
                {
                    Item item = _slots[i].Item;
                    if (item != null && (item.IsFood || item.IsPoisonFood)) return true;
                }

                return false;
            }
        }

        private struct Slot
        {
            public Item Item;
            public Vector3 Offset;      // the item's bottom middle, from its origin, in its own rotation
            public float Turn;
            public Vector3 LocalPosition;
            public Quaternion LocalRotation;
        }

        private readonly List<Slot> _slots = new List<Slot>();
        private Item _item;
        private Rigidbody _body;
        private Collider[] _walls;

        // items that just spilled out, falling through the crate. not caught again until they're clear of it
        private readonly HashSet<Item> _spilling = new HashSet<Item>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { ContentsChanged = null; Fixed.Clear(); }

        private void Awake()
        {
            _item = GetComponent<Item>();
            _body = GetComponent<Rigidbody>();

            if (_item == null)
            {
                if (string.IsNullOrEmpty(SaveKey)) Debug.LogWarning("Crate: " + name + " isn't an item and has no Save Key, so what's in it won't be saved.", this);
                else if (Fixed.TryGetValue(SaveKey, out Crate other) && other != null && other != this) Debug.LogWarning("Crate: " + name + " has the same Save Key as " + other.name + ".", this);
                else Fixed[SaveKey] = this;
            }

            var walls = new List<Collider>();
            foreach (Collider c in GetComponentsInChildren<Collider>(true))
            {
                if (!c.isTrigger && c != Opening) walls.Add(c);
            }
            _walls = walls.ToArray();

            if (Opening != null && !Opening.isTrigger)
            {
                Debug.LogWarning("Crate: the Opening on " + name + " isn't a trigger, so it was made one.", this);
                Opening.isTrigger = true;
            }
        }

        // ---------- putting in and taking out ----------

        /// <summary>True if this item can go in the crate right now.</summary>
        [Header("Scooping")]
        [Tooltip("How far away an item can be for Use, while holding the crate, to put it in")]
        [Min(0.1f)] public float ScoopReach = 3.0f;

        /// <summary>Whether the last Use scooped anything up.</summary>
        public bool LastUseWorked { get; private set; }

        /// <summary>Whether it's being held and aimed at an item that would fit in it right now, or could be emptied into a fridge.</summary>
        public bool CanUseNow
        {
            get
            {
                if (_item == null) return false;

                Fridge fridge = FridgeToEmptyInto();
                if (fridge != null) return fridge.HasRoom;

                Item target = AimedItem.Find(_item, ScoopReach);
                return target != null && CanStore(target);
            }
        }

        /// <summary>The use prompt changes to emptying into the fridge while standing at one.</summary>
        public string UsePromptNow
        {
            get
            {
                Fridge fridge = FridgeToEmptyInto();
                return fridge != null ? fridge.MoveAllPrompt : null;
            }
        }

        /// <summary>
        /// Use while holding the crate: in front of an open fridge, everything inside goes onto the shelves. Otherwise the item
        /// being aimed at goes in, if it fits.
        /// </summary>
        public void OnUse(PlayerStats user)
        {
            LastUseWorked = false;
            if (_item == null) return;

            Fridge fridge = FridgeToEmptyInto();
            if (fridge != null)
            {
                // the shelf being looked at fills first
                PlayerInteraction player = user != null ? user.GetComponent<PlayerInteraction>() : null;
                Crate preferred = player != null ? player.LookedAtCrate : null;
                LastUseWorked = fridge.TakeAllFrom(this, preferred) > 0;
                return;
            }

            Item target = AimedItem.Find(_item, ScoopReach);
            LastUseWorked = target != null && CanStore(target) && Store(target);
        }

        // the fridge the player is standing at, while this crate is in their hands with something in it
        private Fridge FridgeToEmptyInto()
        {
            if (_item == null || !_item.IsHeld || _slots.Count == 0) return null;
            return Fridge.PlayerIsAt;
        }

        /// <summary>Where an item sits in the crate's order, 0 being the first put in, or -1 if it isn't in this crate.</summary>
        public int IndexOf(Item item)
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].Item == item) return i;
            }

            return -1;
        }

        public bool CanStore(Item item)
        {
            if (item == null || item == _item || IsFull || item.InContainer || !item.CanGoInCrates) return false;

            // tipped over, it would only fall straight back out. a crate in the player's hands tilts as they look about, but
            // they're holding it, so that doesn't count
            if (TipAngle > CatchAngle && (_item == null || !_item.IsHeld)) return false;

            // crates don't go in crates, and live critters would carry on walking about inside
            if (item.AsCrate != null || item.GetComponent<CritterBrain>() != null) return false;

            return true;
        }

        /// <summary>Puts an item in the crate. Returns false if it can't go in.</summary>
        public bool Store(Item item)
        {
            if (!CanStore(item)) return false;

            item.EnterContainer(this);

            _slots.Add(new Slot
            {
                Item = item,
                Offset = BottomMiddle(item),
                Turn = UnityEngine.Random.Range(-TurnJitter, TurnJitter),
            });

            Layout();
            PlaceContents();
            ContentsChanged?.Invoke(this);
            return true;
        }

        /// <summary>Takes out the last item put in, awake and free to be picked up. Null if the crate is empty.</summary>
        public Item TakeLast()
        {
            Prune();
            if (_slots.Count == 0) return null;

            Item item = _slots[_slots.Count - 1].Item;
            _slots.RemoveAt(_slots.Count - 1);
            item.LeaveContainer(Vector3.zero);

            ContentsChanged?.Invoke(this);
            return item;
        }

        /// <summary>Takes everything out, first put in first, awake and where it is. For moving it all somewhere else straight away.</summary>
        public List<Item> TakeAllInOrder()
        {
            Prune();
            var taken = new List<Item>();

            for (int i = 0; i < _slots.Count; i++)
            {
                Item item = _slots[i].Item;
                item.LeaveContainer(Vector3.zero);
                taken.Add(item);
            }

            _slots.Clear();
            if (taken.Count > 0) ContentsChanged?.Invoke(this);
            return taken;
        }

        /// <summary>Wakes everything inside, moving at the crate's speed. Returns what came out.</summary>
        public List<Item> ReleaseAll()
        {
            Vector3 velocity = _body != null && !_body.isKinematic ? _body.linearVelocity : Vector3.zero;
            var released = new List<Item>();

            for (int i = 0; i < _slots.Count; i++)
            {
                Item item = _slots[i].Item;
                if (item == null) continue;

                item.LeaveContainer(velocity);
                released.Add(item);
            }

            _slots.Clear();
            if (released.Count > 0) ContentsChanged?.Invoke(this);
            return released;
        }

        /// <summary>
        /// Tips everything out. The items start inside the crate's own collider, so they pass through it until they've
        /// fallen clear, instead of being shoved out of it.
        /// </summary>
        public void Spill()
        {
            foreach (Item item in ReleaseAll())
            {
                StartCoroutine(FallClear(item));
            }
        }

        private System.Collections.IEnumerator FallClear(Item item)
        {
            Collider[] parts = item.GetComponentsInChildren<Collider>();
            SetIgnoreWalls(parts, true);
            _spilling.Add(item);

            // until it's no longer touching the crate. if the crate landed upside down on top of it, it just stays
            // trapped underneath, like under an upturned box, until the crate is lifted off it
            yield return new WaitForFixedUpdate();

            while (item != null && !item.IsHeld && !item.InContainer && TouchesWalls(parts))
            {
                yield return new WaitForFixedUpdate();
            }

            _spilling.Remove(item);
            if (item != null) SetIgnoreWalls(parts, false);
        }

        private void SetIgnoreWalls(Collider[] parts, bool ignore)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                for (int j = 0; j < _walls.Length; j++)
                {
                    if (parts[i] != null && _walls[j] != null) Physics.IgnoreCollision(parts[i], _walls[j], ignore);
                }
            }
        }

        private bool TouchesWalls(Collider[] parts)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                for (int j = 0; j < _walls.Length; j++)
                {
                    if (parts[i] != null && _walls[j] != null && parts[i].bounds.Intersects(_walls[j].bounds)) return true;
                }
            }

            return false;
        }

        private void OnDestroy()
        {
            if (_item == null && !string.IsNullOrEmpty(SaveKey) && Fixed.TryGetValue(SaveKey, out Crate me) && me == this) Fixed.Remove(SaveKey);

            // eaten, or deleted some other way: the contents carry on as normal items.
            // not when the whole scene is going away, as they're being destroyed too
            if (gameObject.scene.isLoaded) ReleaseAll();
        }

        // things dropped or thrown into the top of the crate
        private void OnTriggerStay(Collider other)
        {
            if (!CatchDroppedItems || IsFull) return;

            Rigidbody body = other.attachedRigidbody;
            if (body == null || body == _body || body.isKinematic) return;

            Item item = body.GetComponent<Item>();
            if (item == null || item.IsHeld || _spilling.Contains(item)) return;

            Store(item);
        }

        // ---------- layout ----------

        private void LateUpdate()
        {
            if (_slots.Count == 0) return;

            if (TipAngle > SpillAngle)
            {
                Spill();
                return;
            }

            if (Prune())
            {
                Layout();
                ContentsChanged?.Invoke(this);
            }

            PlaceContents();
        }

        /// <summary>
        /// Gets rid of every empty crate item, as there's no other way to. The Day Cycle does it each night. Fixed crates and
        /// one in the player's hands stay.
        /// </summary>
        public static void RemoveEmpty()
        {
            // a copy, as switching one off takes it out of the list
            foreach (Item item in new List<Item>(Item.All))
            {
                if (item == null || item.IsHeld || item.InContainer) continue;

                Crate crate = item.AsCrate;
                if (crate == null) continue;

                crate.Prune();
                if (crate.Count > 0) continue;

                item.gameObject.SetActive(false);
                Destroy(item.gameObject);
            }
        }

        // forgets items destroyed by something else. true if any were
        private bool Prune()
        {
            return _slots.RemoveAll(slot => slot.Item == null) > 0;
        }

        // works out where each item sits: a grid across the floor of the inside, filling layer by layer
        private void Layout()
        {
            int perLayer = ItemsPerLayer > 0 ? Mathf.Min(ItemsPerLayer, Capacity) : Capacity;
            float width = Mathf.Max(0.01f, InsideSize.x);
            float depth = Mathf.Max(0.01f, InsideSize.z);

            // as square a grid as the inside allows
            int columns = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(perLayer * width / depth)), 1, perLayer);
            int rows = Mathf.CeilToInt((float)perLayer / columns);
            float floor = InsideCenter.y - InsideSize.y * 0.5f;

            for (int i = 0; i < _slots.Count; i++)
            {
                int layer = i / perLayer;
                int inLayer = i % perLayer;
                int column = inLayer % columns;
                int row = inLayer / columns;

                Vector3 spot = new Vector3(
                    InsideCenter.x - width * 0.5f + (column + 0.5f) * width / columns,
                    floor + layer * LayerHeight,
                    InsideCenter.z - depth * 0.5f + (row + 0.5f) * depth / rows);

                Slot slot = _slots[i];
                slot.LocalRotation = Quaternion.Euler(0.0f, slot.Turn, 0.0f);
                slot.LocalPosition = spot - slot.LocalRotation * slot.Offset;
                _slots[i] = slot;
            }
        }

        private void PlaceContents()
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                Slot slot = _slots[i];
                if (slot.Item == null) continue;

                slot.Item.transform.SetPositionAndRotation(transform.TransformPoint(slot.LocalPosition), transform.rotation * slot.LocalRotation);
            }
        }

        // the middle of the bottom of the item's visible parts, relative to its origin, so it can be stood on the floor
        private static Vector3 BottomMiddle(Item item)
        {
            Bounds bounds = item.GetVisualBounds();
            return new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1.0f, 0.8f, 0.2f, 0.8f);
            Gizmos.DrawWireCube(InsideCenter, InsideSize);
        }
    }
}
