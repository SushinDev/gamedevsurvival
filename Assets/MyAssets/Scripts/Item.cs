using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace StarterAssets
{
    /// <summary>
    /// Optional. Put a script that implements this next to Item when an item needs custom behaviour
    /// that the Inspector settings can't do. Its OnUse is called whenever the item is used.
    /// </summary>
    public interface IUsable
    {
        void OnUse(PlayerStats user);
    }

    /// <summary>
    /// Optional, next to IUsable, for an item whose use can miss, like paper towels with nothing to clean. Says whether the last
    /// use actually did anything. When it didn't, the item's Use sound isn't played.
    /// </summary>
    public interface IUseCanMiss
    {
        bool LastUseWorked { get; }

        /// <summary>Whether using it right now would do anything, like the paper towels aimed at a stain. The prompt greys Use out when not.</summary>
        bool CanUseNow { get; }
    }

    /// <summary>
    /// Optional, next to IUsable, for an item whose use prompt changes with the situation, like a crate in front of a fridge.
    /// </summary>
    public interface IUsePrompt
    {
        /// <summary>The prompt to show instead of Use Prompt right now, or null to keep Use Prompt.</summary>
        string UsePromptNow { get; }
    }

    /// <summary>
    /// Optional, next to IUseCanMiss, for an item that's used on what the player is aiming at, like paper towels on a stain or
    /// a trash bag on trash. While its CanUseNow says the use would work, the place preview (ghost) is hidden, so it doesn't
    /// get in the way of what's being aimed at.
    /// </summary>
    public interface IUsedOnAimedThing
    {
    }

    /// <summary>
    /// Optional, next to IUsable, for an item that plays its Use sound itself, like an automatic gun whose Use sound is a
    /// loop that runs while it fires.
    /// </summary>
    public interface IPlaysOwnUseSound
    {
        /// <summary>True stops the player playing the item's Use sound each time it's used, as the item plays it itself.</summary>
        bool PlaysOwnUseSound { get; }
    }

    /// <summary>
    /// Optional, next to IUsable, for an item that keeps being used for as long as Use is held down, like an automatic gun.
    /// The item's own OnUse decides how often anything actually happens.
    /// </summary>
    public interface IUseWhileHeld
    {
        /// <summary>Whether holding Use down right now keeps using it.</summary>
        bool UseWhileHeld { get; }
    }

    /// <summary>
    /// Put this on every item that can be picked up. The item needs a Rigidbody and at least one Collider.
    /// PlayerInteraction handles picking it up, using it and throwing it.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Item : MonoBehaviour, ISaveState
    {
        [Header("Info")]
        [Tooltip("Name of the item, for pickup prompts")]
        public string ItemName = "Item";

        [Tooltip("Rats will go for this item and eat it")]
        public bool IsFood = false;
        [Tooltip("A dead rat. Only critters with Eats Dead Critters ticked (the super rat) go for it as food")]
        public bool IsDeadCritter = false;

        [Tooltip("Goes down the toilet when flushed, like poop and dirty tissues. Anything else in the toilet clogs it")]
        public bool Flushable = false;

        [Tooltip("A trash bag can bin this if it's trash (has a Dirt component). Untick it for trash that shouldn't be bagged, " +
                 "like a full trash bag. Crates, empty trash bags and live rats are never bagged either way")]
        public bool CanBeBagged = true;
        [Tooltip("It can be put in crates and on fridge shelves. Untick it for things that shouldn't be, like trash bags")]
        public bool CanGoInCrates = true;

        [Header("Prompts")]
        [Tooltip("What the player can do when looking at the item, shown next to the pickup key. Usually 'Pick up'")]
        public string PickupPrompt = "Pick up";
        [Tooltip("What using the item is called while it is held, e.g. 'Eat', 'Drink', 'Call'. Leave empty to hide the use prompt")]
        public string UsePrompt = "Use";
        [Tooltip("What throwing the item is called while it is held. Leave empty to hide the throw prompt")]
        public string ThrowPrompt = "Throw";
        [Tooltip("What dropping the item is called while it is held. Leave empty to hide the drop prompt")]
        public string DropPrompt = "Drop";

        [Header("Hold To Consume")]
        [Tooltip("For food and drink: holding the use button brings the item to the mouth and eats it bit by bit, instead of using it all at once")]
        public bool HoldToConsume = false;
        [Tooltip("How much of the item there is. The stat changes under Use are spread across all of it")]
        [Min(1.0f)] public float MaxHP = 100.0f;
        [Tooltip("HP eaten per second while the use button is held")]
        public float HPPerSecond = 40.0f;
        [Tooltip("Optional. Replaces this item when its HP runs out, e.g. an empty wrapper. If it has an Item it goes into the player's hand")]
        public GameObject ReplacementPrefab;
        [Tooltip("Optional. The item turns into this as soon as the player starts eating it, and eating carries on with the new one. E.g. a live rat becomes a dead rat")]
        public GameObject BittenPrefab;
        [Tooltip("Extra rotation while at the mouth, e.g. to tip a drink back. Set it with a preview in Tools > Held Item View")]
        public Vector3 MouthRotation = Vector3.zero;
        [Tooltip("Moves this item from the player's Mouth Offset while at the mouth, relative to the camera (X right, Y up, " +
                 "Z forward). e.g. more Z if it clips into the camera. Set it with a preview in Tools > Held Item View")]
        public Vector3 MouthPosition = Vector3.zero;

        /// <summary>Drunk rather than eaten: it does more for Thirst than for Hunger. For the drinking speed upgrade.</summary>
        public bool IsDrink => ThirstChange > 0.0f && ThirstChange > HungerChange;
        /// <summary>Eaten: food, or anything else the player is told they Eat. Not drinks, medicine or bandages.</summary>
        public bool IsEaten => !IsDrink && (HungerChange > 0.0f || string.Equals(UsePrompt, "Eat", System.StringComparison.OrdinalIgnoreCase));

        /// <summary>How much of the item is left. It stays that way if the player stops part way.</summary>
        public float HP { get; private set; }

        [Header("Holding")]
        [Tooltip("Position of the item relative to the player's Hold Point while it is held. Set it with a preview in Tools > Held Item View")]
        public Vector3 HoldPosition = Vector3.zero;
        [Tooltip("Rotation (euler angles) of the item relative to the player's Hold Point while it is held")]
        public Vector3 HoldRotation = Vector3.zero;

        [Header("Placing")]
        [Tooltip("Rotation (euler angles) the item is placed at, on top of standing upright with its front (+Z) facing the player. " +
                 "e.g. (90, 0, 0) lays it on its back. Set it with a preview in Tools > Placement Rotation")]
        public Vector3 PlaceRotation = Vector3.zero;

        [Header("Throwing")]
        [Tooltip("Speed in m/s the item leaves the hand at when thrown. Use a lower number for heavy items")]
        public float ThrowSpeed = 8.0f;
        [Tooltip("Seconds the item ignores the player's colliders after being thrown or dropped, so it doesn't bump the player on the way out")]
        public float IgnorePlayerTime = 0.3f;
        [Tooltip("When thrown (not dropped) it spins at a random speed between these two, in full turns per second. 0 and 0 for no spin")]
        [Min(0.0f)] public float ThrowSpinMin = 0.1f;
        [Min(0.0f)] public float ThrowSpinMax = 0.4f;
        [Tooltip("How much of the throw spin is a flip (end over end, or rolling sideways) versus spinning flat like a top. 1 is all flip")]
        [Range(0.0f, 1.0f)] public float ThrowFlipAmount = 0.85f;

        [Header("Use")]
        [Tooltip("Added to the player's Health when the item is used. Negative values hurt the player")]
        public float HealthChange = 0.0f;
        [Tooltip("Added to the player's PeeNeed when the item is used. Negative values reduce it")]
        public float PeeNeedChange = 0.0f;
        [Tooltip("Added to the player's PoopNeed when the item is used. Negative values reduce it")]
        public float PoopNeedChange = 0.0f;
        [Tooltip("Added to the player's Hunger when the item is used. Positive values feed the player (100 is full)")]
        public float HungerChange = 0.0f;
        [Tooltip("Added to the player's Thirst when the item is used. Positive values quench the player (100 is fully hydrated)")]
        public float ThirstChange = 0.0f;
        [Tooltip("Added to the player's Sickness when the item is used. Positive values make the player sicker, e.g. for bad food")]
        public float SicknessChange = 0.0f;
        [Tooltip("Added to the player's Inspiration when the item is used, e.g. a strange snack. Negative values take it away")]
        public float InspirationChange = 0.0f;
        [Tooltip("Added to the player's Motivation when the item is used, e.g. coffee. Negative values take it away")]
        public float MotivationChange = 0.0f;
        [Tooltip("Added to the player's hidden Drunkenness when the item is used, e.g. 100 for a beer. For Hold To Consume items " +
                 "it's spread across the whole item, like the other changes. Never pops up")]
        public float DrunkennessChange = 0.0f;
        [Tooltip("Sickness gained per second while the item is held, e.g. for poop. 0 for harmless items")]
        public float SicknessWhileHeld = 0.0f;
        [Tooltip("Destroy the item after it is used, e.g. for food. Leave off for things like a phone")]
        public bool ConsumeOnUse = false;
        [Tooltip("Anything extra that should happen when the item is used: play a sound, open a UI, and so on")]
        public UnityEvent OnUsed;

        [Tooltip("Rats will eat this too, but it kills them. Poop is poison food")]
        public bool IsPoisonFood = false;

        [Header("Getting Dirty")]
        [Tooltip("Optional. Pee, poop or a dirty decal (a poop, vomit or pee splat) touching this item swaps it for this prefab, " +
                 "a dirty version of it. Leave empty for items that don't get dirty")]
        public GameObject DirtyPrefab;
        [Tooltip("Optional, for dirty items. Washing it in water (like the sink) swaps it for this prefab, the clean version of it. " +
                 "Leave empty for items that can't be washed")]
        public GameObject CleanPrefab;

        [Header("Getting Shot")]
        [Tooltip("For small things like food, drinks, poop and dead rats. A bullet that hits it turns it into its Bitten Prefab, " +
                 "or its Replacement Prefab if it has none (an apple becomes its core), or destroys it if it has neither. " +
                 "The bullet stops in it and knocks the new one about. Leave off for bigger or valuable things, like crates and bags")]
        public bool BreaksWhenShot = false;

        [Header("Sounds")]
        [Tooltip("The item's sound set (Create > Game > Item Sound Set). Leave empty to use the Default Item Sounds on the Master. " +
                 "Any slot the set leaves empty falls back to the default too")]
        public ItemSoundSet Sounds;
        [Tooltip("Plays the item's impact sounds, so they come from where it hits. Pick up, throw and eating sounds come from the player instead")]
        public AudioSource ImpactAudio;

        private float _lastImpactTime = -10.0f;

        public bool IsHeld { get; private set; }

        /// <summary>The crate this item is stored in, or null. Stored items are frozen and can't be interacted with.</summary>
        public Crate Container { get; private set; }
        public bool InContainer => Container != null;

        /// <summary>The Crate on this item, if it is a crate.</summary>
        public Crate AsCrate { get; private set; }

        /// <summary>Raised after the player throws the item (not when it is just dropped).</summary>
        public event System.Action<Vector3> OnThrown;
        /// <summary>Fires when the player picks the item up, before anything about it changes.</summary>
        public event System.Action OnGrabbed;
        public void NotifyThrown(Vector3 velocity)
        {
            MarkThrown();
            if (_rigidbody != null && !_rigidbody.isKinematic) Spin(_rigidbody, ThrowSpinMin, ThrowSpinMax, ThrowFlipAmount);
            OnThrown?.Invoke(velocity);
        }

        private float _thrownAt = float.NegativeInfinity;

        /// <summary>Counts the item as just thrown by the player, e.g. a body that carries on a throw for the thing it replaced.</summary>
        public void MarkThrown() => _thrownAt = Time.time;

        /// <summary>True if the player threw it within the last this many seconds and it hasn't been picked up since.</summary>
        public bool WasThrownWithin(float seconds) => Time.time - _thrownAt <= seconds;

        /// <summary>
        /// Sends a body spinning in a random direction at between minTurns and maxTurns full turns per second.
        /// flip (0 to 1) is how much of it tumbles end over end or rolls, versus spinning flat like a top.
        /// </summary>
        public static void Spin(Rigidbody body, float minTurns, float maxTurns, float flip)
        {
            float turnsPerSecond = Random.Range(Mathf.Min(minTurns, maxTurns), Mathf.Max(minTurns, maxTurns));
            if (body == null || turnsPerSecond <= 0.0f) return;

            // a flat axis tips it over (a flip or a roll), the up axis spins it like a top
            Vector2 flat = Random.insideUnitCircle.normalized;
            float spinSign = Random.value < 0.5f ? -1.0f : 1.0f;
            Vector3 axis = (new Vector3(flat.x, 0.0f, flat.y) * flip + Vector3.up * spinSign * (1.0f - flip)).normalized;
            float radiansPerSecond = turnsPerSecond * Mathf.PI * 2.0f;

            // Unity caps spin at 7 rad/s (about 1 turn a second) unless this is raised
            body.maxAngularVelocity = Mathf.Max(body.maxAngularVelocity, radiansPerSecond);
            body.AddTorque(axis * radiansPerSecond, ForceMode.VelocityChange);
        }

        /// <summary>The day (days passed) it last burnt and survived. It can't catch fire again until the next one.</summary>
        [System.NonSerialized] public int BurnedOnDay = -1;

        private bool _madeDirty;

        /// <summary>When peeing on this item can give Inspiration again (Time.time). Set by Pee Inspiration, and kept when the item
        /// turns into another one, like its dirty version.</summary>
        [System.NonSerialized] public float PeeInspirationReadyAt;

        /// <summary>
        /// Swaps the item for its Dirty Prefab, where it is and moving the way it was. One held in the player's hand stays in
        /// their hand. Does nothing if it has no Dirty Prefab or is stored in a crate. Returns the dirty item, or null.
        /// </summary>
        public Item MakeDirty()
        {
            if (DirtyPrefab == null || _madeDirty || InContainer || !gameObject.activeInHierarchy) return null;

            Item dirty = SwapFor(DirtyPrefab);
            if (dirty != null) _madeDirty = true;
            return dirty;
        }

        private bool _madeClean;

        /// <summary>
        /// Washes the item: swaps it for its Clean Prefab with a sparkle, where it is and moving the way it was. One held in the
        /// player's hand stays in their hand. Does nothing if it has no Clean Prefab or is stored in a crate. Returns the clean item, or null.
        /// </summary>
        public Item MakeClean()
        {
            if (CleanPrefab == null || _madeClean || InContainer || !gameObject.activeInHierarchy) return null;

            Vector3 at = transform.position;
            Item clean = SwapFor(CleanPrefab);
            if (clean == null) return null;

            _madeClean = true;
            DecalAnchor.Sparkle(at, Vector3.up);
            return clean;
        }

        /// <summary>
        /// Replaces this item with a new one made from prefab, where it is and moving the way it was, like food turning dirty
        /// or a paper towel roll running out. One held in the player's hand stays in their hand. Returns the new item, or null.
        /// </summary>
        public Item SwapFor(GameObject prefab)
        {
            if (prefab == null || !gameObject.activeInHierarchy) return null;

            Item swapped = Instantiate(prefab, transform.position, transform.rotation).GetComponent<Item>();
            if (swapped == null)
            {
                Debug.LogWarning("Item: '" + prefab.name + "' has no Item, so '" + name + "' can't turn into it.", this);
                return null;
            }

            // the new one is the same thing, so it can't be peed on for Inspiration any sooner
            swapped.PeeInspirationReadyAt = PeeInspirationReadyAt;
            // and one that's on fire stays on fire
            FireSystem.Carry(this, swapped);

            PlayerInteraction holder = IsHeld ? FindHolder() : null;
            if (holder != null)
            {
                holder.ReplaceHeldItem(swapped);
                return swapped;
            }

            // carries on falling or rolling as it was
            Rigidbody body = GetComponent<Rigidbody>();
            Rigidbody swappedBody = swapped.GetComponent<Rigidbody>();
            if (body != null && swappedBody != null && !body.isKinematic && !swappedBody.isKinematic)
            {
                swappedBody.linearVelocity = body.linearVelocity;
                swappedBody.angularVelocity = body.angularVelocity;
            }

            gameObject.SetActive(false);
            Destroy(gameObject);
            return swapped;
        }

        /// <summary>
        /// Hit by a bullet: turns into its Bitten Prefab, or its Replacement Prefab, or is destroyed if it has neither.
        /// Returns what it turned into, or null if it's gone (or doesn't break). Uses SwapFor, so the new one keeps moving.
        /// </summary>
        public Item BreakFromShot()
        {
            if (!BreaksWhenShot || IsHeld || InContainer || !gameObject.activeInHierarchy) return null;

            GameObject next = BittenPrefab != null ? BittenPrefab : ReplacementPrefab;
            if (next != null)
            {
                Item broken = SwapFor(next);
                if (broken != null) return broken;
            }

            gameObject.SetActive(false);
            Destroy(gameObject);
            return null;
        }

        // landing on (or sliding through) a dirty decal, like a poop or vomit splat, makes it dirty too. the decals have no
        // colliders (so nothing lands on top of them), so items that can get dirty check a few times a second instead
        private const float DecalCheckInterval = 0.2f;
        private float _decalCheckTimer;

        private void Update()
        {
            if (DirtyPrefab == null || _madeDirty || InContainer) return;

            _decalCheckTimer -= Time.deltaTime;
            if (_decalCheckTimer > 0.0f) return;
            _decalCheckTimer = DecalCheckInterval;

            if (_colliders == null || _colliders.Length == 0) return;

            Bounds bounds = _colliders[0].bounds;
            for (int i = 1; i < _colliders.Length; i++) bounds.Encapsulate(_colliders[i].bounds);

            if (DecalAnchor.TouchesDirtyDecal(bounds)) MakeDirty();
        }

        private PlayerInteraction FindHolder()
        {
            foreach (PlayerInteraction player in FindObjectsByType<PlayerInteraction>(FindObjectsSortMode.None))
            {
                if (player.HeldItem == this) return player;
            }
            return null;
        }

        private Rigidbody _rigidbody;
        private RigidbodyInterpolation _interpolation;
        private Collider[] _colliders;
        private IUsable[] _usables;

        /// <summary>Every active item in the scene, so things like rats can look for food without searching the whole scene.</summary>
        public static readonly List<Item> All = new List<Item>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { All.Clear(); }

        private void OnEnable() { All.Add(this); }
        private void OnDisable() { All.Remove(this); }

        private void Awake()
        {
            HP = MaxHP;
            _rigidbody = GetComponent<Rigidbody>();
            _colliders = GetComponentsInChildren<Collider>();
            _usables = GetComponents<IUsable>();
            AsCrate = GetComponent<Crate>();
        }

        private void Start()
        {
            SoundManager.Route(ImpactAudio, SoundGroup.Items);
        }

        // ---------- saving ----------

        // how much is left, for food that's been partly eaten. empty when it's whole
        string ISaveState.SaveState()
        {
            string hp = HP < MaxHP ? HP.ToString("R", System.Globalization.CultureInfo.InvariantCulture) : "";
            // only worth keeping while it still stops it burning
            return BurnedOnDay >= 0 && BurnedOnDay == FireSystem.Today ? hp + "|" + BurnedOnDay : hp;
        }

        void ISaveState.LoadState(string state)
        {
            string[] parts = state.Split('|');
            if (parts.Length > 1 && int.TryParse(parts[1], out int day)) BurnedOnDay = day;
            if (float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float hp))
                HP = Mathf.Clamp(hp, 0.0f, MaxHP);
        }

        // ---------- sounds ----------

        /// <summary>The sound this item uses for a slot, after falling back through its set and the default set. Null if none.</summary>
        public SoundEvent GetSound(ItemSound sound) => SoundManager.FindItemSound(Sounds, sound);

        /// <summary>Plays one of this item's sounds on the given AudioSource (usually the player's hand or mouth).</summary>
        public void PlaySound(ItemSound sound, AudioSource source, float volumeScale = 1.0f)
        {
            SoundEvent found = FindOrReport(sound);
            if (found != null) SoundManager.Play(source, found, this, "Item Sounds > " + sound, volumeScale);
        }

        /// <summary>Plays one of this item's sounds where it is, from the pool. For when the item is about to be destroyed.</summary>
        public void PlaySoundHere(ItemSound sound)
        {
            SoundEvent found = FindOrReport(sound);
            if (found != null) SoundManager.PlayAt(found, transform.position, SoundGroup.Items, this, "Item Sounds > " + sound);
        }

        /// <summary>Like GetSound, but reports it as missing (once per sound set) when there's nothing.</summary>
        public SoundEvent FindOrReport(ItemSound sound)
        {
            SoundEvent found = GetSound(sound);
            if (found == null) SoundManager.ReportMissingItemSound(this, Sounds, sound);
            return found;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (IsHeld) return;

            ItemSoundSet settings = SoundManager.ImpactSettingsFor(Sounds);
            float minSpeed = settings != null ? settings.ImpactMinSpeed : 1.5f;
            float fullSpeed = settings != null ? settings.ImpactFullVolumeSpeed : 6.0f;
            float cooldown = settings != null ? settings.ImpactCooldown : 0.12f;

            float speed = collision.relativeVelocity.magnitude;
            if (speed < minSpeed || Time.time - _lastImpactTime < cooldown) return;
            _lastImpactTime = Time.time;

            // a light tap is quiet, a hard hit is full volume
            float loudness = fullSpeed > minSpeed ? Mathf.Lerp(0.3f, 1.0f, Mathf.InverseLerp(minSpeed, fullSpeed, speed)) : 1.0f;
            PlaySound(ItemSound.Impact, ImpactAudio, loudness);
        }

        /// <summary>Called by PlayerInteraction when the player picks the item up.</summary>
        public void Grab(Transform holdPoint)
        {
            // first, so things like a walking rat can let go of their own movement before the item is parented
            OnGrabbed?.Invoke();

            StopAllCoroutines();
            IsHeld = true;
            _thrownAt = float.NegativeInfinity;

            // while held the item is moved by its parent, and its colliders are off so it can't push anything around
            _rigidbody.isKinematic = true;

            // interpolation would fight with PlayerInteraction moving the transform every frame, which shows up as lag
            _interpolation = _rigidbody.interpolation;
            _rigidbody.interpolation = RigidbodyInterpolation.None;

            for (int i = 0; i < _colliders.Length; i++)
            {
                _colliders[i].enabled = false;
            }

            // keep the item where it is in the world. PlayerInteraction moves it to HoldPosition / HoldRotation over a short time
            transform.SetParent(holdPoint, true);
        }

        /// <summary>
        /// Called by PlayerInteraction to throw or drop the item.
        /// velocity is the speed it leaves the hand at, and ignoreColliders are the player's colliders.
        /// </summary>
        public void Release(Vector3 velocity, Collider[] ignoreColliders)
        {
            StopAllCoroutines();
            IsHeld = false;

            transform.SetParent(null);

            for (int i = 0; i < _colliders.Length; i++)
            {
                _colliders[i].enabled = true;
            }

            _rigidbody.isKinematic = false;
            _rigidbody.interpolation = _interpolation;

            // VelocityChange sets the speed directly, no matter how heavy the item is
            _rigidbody.AddForce(velocity, ForceMode.VelocityChange);

            if (ignoreColliders != null && IgnorePlayerTime > 0.0f)
            {
                StartCoroutine(IgnoreCollidersTemporarily(ignoreColliders));
            }
        }

        // reused for measuring animated meshes, so it doesn't make a new mesh each time
        private static Mesh _bakedMesh;

        /// <summary>
        /// The box around the item's visible parts, measured from its origin in its own rotation (at world scale).
        /// Used to keep a held item out of walls and to stand items up inside crates.
        /// Parts that are switched off (hidden helpers) don't count, and animated meshes (like a rat's) are measured in the
        /// pose they're in now: their own bounds are padded for animation and came out about twice the size.
        /// </summary>
        public Bounds GetVisualBounds()
        {
            Quaternion toLocal = Quaternion.Inverse(transform.rotation);
            bool found = false;
            Bounds bounds = new Bounds(Vector3.zero, Vector3.one * 0.1f);

            foreach (Renderer part in GetComponentsInChildren<Renderer>())
            {
                if (!part.enabled) continue;

                Bounds local;
                bool scaled;
                if (part is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
                {
                    if (_bakedMesh == null) _bakedMesh = new Mesh { name = "Item bounds" };
                    // without "use scale", the baked vertices come out around the renderer at world scale, only not turned with it
                    // (with it, the scale is applied a second time the wrong way and the rat measures 5 cm)
                    skinned.BakeMesh(_bakedMesh, false);
                    _bakedMesh.RecalculateBounds();
                    local = _bakedMesh.bounds;
                    scaled = true;
                }
                else if (part is MeshRenderer)
                {
                    local = part.localBounds;
                    scaled = false;
                }
                else continue;

                Vector3 min = local.min, max = local.max;

                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 point = new Vector3((corner & 1) == 0 ? min.x : max.x, (corner & 2) == 0 ? min.y : max.y, (corner & 4) == 0 ? min.z : max.z);
                    Vector3 world = scaled ? part.transform.position + part.transform.rotation * point : part.transform.TransformPoint(point);
                    Vector3 offset = toLocal * (world - transform.position);

                    if (!found) { bounds = new Bounds(offset, Vector3.zero); found = true; }
                    else bounds.Encapsulate(offset);
                }
            }

            return bounds;
        }

        /// <summary>Called by a Crate when this item is put in it. The crate positions it from then on.</summary>
        public void EnterContainer(Crate crate)
        {
            Container = crate;
            transform.SetParent(null, true);

            _rigidbody.isKinematic = true;
            _interpolation = _rigidbody.interpolation;
            _rigidbody.interpolation = RigidbodyInterpolation.None;

            for (int i = 0; i < _colliders.Length; i++)
            {
                _colliders[i].enabled = false;
            }
        }

        /// <summary>Called by a Crate when this item comes out of it, or the crate is destroyed. It wakes up where it is.</summary>
        public void LeaveContainer(Vector3 velocity)
        {
            Container = null;

            for (int i = 0; i < _colliders.Length; i++)
            {
                if (_colliders[i] != null) _colliders[i].enabled = true;
            }

            _rigidbody.isKinematic = false;
            _rigidbody.interpolation = _interpolation;
            if (velocity != Vector3.zero) _rigidbody.AddForce(velocity, ForceMode.VelocityChange);
        }

        /// <summary>
        /// Called by PlayerInteraction when the player uses the item.
        /// Returns true if the item should be destroyed afterwards.
        /// </summary>
        public bool Use(PlayerStats user)
        {
            // something used in one go that isn't food or drink, like a pill, pops up what it did to the stats
            bool popups = user != null && !IsFood && !HoldToConsume;
            float[] before = popups ? StatsNow(user) : null;

            ApplyStats(user, 1.0f);

            if (popups)
            {
                for (int i = 0; i < before.Length; i++) StatChangePopup.ShowSince(user, (StatType)i, before[i]);
            }

            RunUseActions(user);

            // things that can miss, like paper towels, report their own successes
            if (GetComponent<IUseCanMiss>() == null)
            {
                PlaytestLog.Count((IsDrink ? "Drank " : IsFood ? "Ate " : "Used ") + ItemName);
                if (IsDrink) PlaytestLog.First("drink");
                else if (IsFood) PlaytestLog.First("meal");
            }

            return ConsumeOnUse;
        }

        /// <summary>The use prompt to show right now: Use Prompt, unless an IUsePrompt script on it says otherwise.</summary>
        public string CurrentUsePrompt
        {
            get
            {
                foreach (IUsePrompt part in GetComponents<IUsePrompt>())
                {
                    string prompt = part.UsePromptNow;
                    if (prompt != null) return prompt;
                }
                return UsePrompt;
            }
        }

        /// <summary>Whether using it right now would do anything. Always true unless an IUseCanMiss script on it says otherwise.</summary>
        public bool CanUseNow
        {
            get
            {
                foreach (IUseCanMiss part in GetComponents<IUseCanMiss>())
                {
                    if (!part.CanUseNow) return false;
                }
                return true;
            }
        }

        /// <summary>True while it's aimed at something it would be used on right now, like paper towels at a stain (see IUsedOnAimedThing).</summary>
        public bool IsAimedAtUseTarget => GetComponent<IUsedOnAimedThing>() != null && CanUseNow;

        /// <summary>False if the last use missed (an IUseCanMiss script on the item says it did nothing), so it shouldn't sound like it worked.</summary>
        public bool LastUseWorked
        {
            get
            {
                foreach (IUseCanMiss part in GetComponents<IUseCanMiss>())
                {
                    if (!part.LastUseWorked) return false;
                }
                return true;
            }
        }

        /// <summary>
        /// Called by PlayerInteraction every frame while a Hold To Consume item is being eaten.
        /// The player gets the matching share of the stat changes. Returns true once there is nothing left.
        /// </summary>
        public bool ConsumeTick(PlayerStats user, float seconds)
        {
            float eaten = Mathf.Min(HP, HPPerSecond * seconds);
            PlaytestLog.Count((IsDrink ? "Drank " : IsEaten ? "Ate " : "Used ") + ItemName, eaten / MaxHP);
            if (IsDrink) PlaytestLog.First("drink");
            else if (IsEaten) PlaytestLog.First("meal");
            HP -= eaten;
            ApplyStats(user, eaten / MaxHP);

            if (HP > 0.0f) return false;

            // custom behaviour runs once, when the item is finished
            RunUseActions(user);
            return true;
        }

        /// <summary>
        /// Gives the player this share of the item's stat changes without using any of it up, for things that work like
        /// this item, like drinking from the sink. withoutInspiration leaves its Inspiration out.
        /// </summary>
        public void ApplyShare(PlayerStats user, float share, bool withoutInspiration) => ApplyStats(user, share, !withoutInspiration);

        private static float[] StatsNow(PlayerStats user)
        {
            float[] values = new float[System.Enum.GetValues(typeof(StatType)).Length];
            for (int i = 0; i < values.Length; i++) values[i] = user.Get((StatType)i);
            return values;
        }

        private void ApplyStats(PlayerStats user, float share, bool inspiration = true)
        {
            if (user == null) return;

            user.AddHealth(HealthChange * share);
            user.AddPeeNeed(PeeNeedChange * share);
            user.AddPoopNeed(PoopNeedChange * share);
            // an upgrade gets more out of food. only what fills: anything that makes you hungrier or thirstier stays as it is
            float fill = IsFood ? user.Nourishment : 1.0f;
            user.ChangeHunger(HungerChange * share * (HungerChange > 0.0f ? fill : 1.0f));
            user.ChangeThirst(ThirstChange * share * (ThirstChange > 0.0f ? fill : 1.0f));
            user.AddSickness(SicknessChange * share);
            if (inspiration) user.AddInspiration(InspirationChange * share);
            user.AddMotivation(MotivationChange * share);
            user.AddDrunkenness(DrunkennessChange * share);
        }

        private void RunUseActions(PlayerStats user)
        {
            for (int i = 0; i < _usables.Length; i++)
            {
                _usables[i].OnUse(user);
            }

            OnUsed?.Invoke();
        }

        private IEnumerator IgnoreCollidersTemporarily(Collider[] others)
        {
            SetIgnoreCollision(others, true);
            yield return new WaitForSeconds(IgnorePlayerTime);
            SetIgnoreCollision(others, false);
        }

        private void SetIgnoreCollision(Collider[] others, bool ignore)
        {
            for (int i = 0; i < _colliders.Length; i++)
            {
                for (int j = 0; j < others.Length; j++)
                {
                    if (_colliders[i] != null && others[j] != null)
                    {
                        Physics.IgnoreCollision(_colliders[i], others[j], ignore);
                    }
                }
            }
        }
    }
}