using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Serialization;

namespace StarterAssets
{
    /// <summary>
    /// What a critter (a rat for now) decides to do: scurry about, run from the player, go for food and eat it, poop and
    /// leave decals, and die. How it actually moves is up to its CritterMover, so the same brain works for anything that
    /// can walk somewhere. Needs an Item (so the player can pick it up and throw it), a CritterMover, and a MouthSphere
    /// child with a SphereCollider. The critter's front is its +Z axis.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(Item))]
    public class CritterBrain : MonoBehaviour
    {
        [Header("Health")]
        public float MaxHealth = 10.0f;
        [Tooltip("Dies instantly when the player throws it")]
        public bool DiesWhenThrown = true;
        [Tooltip("Any damage kills it outright, so a drop of pee is enough. Off, it takes Max Health worth of damage, like the super rat")]
        public bool DiesInOneHit = false;
        [Tooltip("What replaces the critter when it dies. Poop for now")]
        public GameObject DeadPrefab;
        [Tooltip("Motivation the player gets for killing it themselves: throwing it, peeing on it or biting it. " +
                 "Not for it dying any other way, like eating poop")]
        [FormerlySerializedAs("InspirationForKill")] public float MotivationForKill = 20.0f;

        [Header("Hit By Thrown Items")]
        [Tooltip("Dies when something the player threw hits it at least this fast, in meters per second. 0 to turn this off")]
        [Min(0.0f)] public float ThrownHitKillSpeed = 2.0f;
        [Tooltip("How long after the throw the item still counts, in seconds, so bank shots off walls work too")]
        [Min(0.0f)] public float ThrownHitWindow = 2.0f;
        [Tooltip("The kill's Motivation is multiplied by this when a thrown item kills it. 2 is double")]
        [Min(0.0f)] public float ThrownHitRewardMultiplier = 2.0f;

        [Header("Death Flip")]
        [Tooltip("Upward speed added to the body when it dies, in meters per second, so it hops. 0 for no hop")]
        [Min(0.0f)] public float DeathHopSpeed = 2.5f;
        [Tooltip("The body spins at a random speed between these two when it dies, in full turns per second. 0 and 0 for no spin")]
        [Min(0.0f)] public float DeathSpinMin = 1.5f;
        [Min(0.0f)] public float DeathSpinMax = 3.0f;
        [Tooltip("How much of the spin is a flip (end over end, or rolling sideways) versus spinning flat like a top. 1 is all flip")]
        [Range(0.0f, 1.0f)] public float DeathFlipAmount = 0.85f;

        public float Health { get; private set; }
        public bool IsDead { get; private set; }

        /// <summary>Fires each time it poops (finishes eating with a Poop Prefab set). For CritterSounds.</summary>
        public event System.Action OnPooped;

        [Header("Scurrying")]
        [Tooltip("Normal walking speed, in meters per second")]
        public float MoveSpeed = 0.8f;
        [Tooltip("How far away it picks spots to scurry to")]
        public float WanderRadius = 3.0f;
        [Tooltip("Chance (0 to 1) of picking a spot along a wall rather than out in the open. Real rats hug walls")]
        [Range(0.0f, 1.0f)] public float WallHugChance = 0.7f;
        [Tooltip("Chance (0 to 1) of picking a spot on a different level, like jumping up onto a counter or down off it")]
        [Range(0.0f, 1.0f)] public float ChangeLevelChance = 0.35f;
        [Tooltip("How far up or down it looks for a different level. Around the height of the counters it should jump onto")]
        public float ChangeLevelHeight = 1.0f;
        [Tooltip("After reaching a spot it stops and sniffs for somewhere between these two times, in seconds")]
        public float PauseMin = 0.3f;
        public float PauseMax = 2.0f;
        [Tooltip("It gives up on a spot it hasn't reached after somewhere between these two times, in seconds")]
        public float DirectionChangeMin = 3.0f;
        public float DirectionChangeMax = 6.0f;

        [Header("Fleeing")]
        [Tooltip("Speed while running from the player")]
        public float SprintSpeed = 2.0f;
        [Tooltip("It starts running when the player gets this close")]
        public float FleeDistance = 2.5f;
        [Tooltip("It stops running, and goes back to its normal speed, once the player is this far away")]
        public float SafeDistance = 3.5f;
        [Tooltip("How far it tries to run in one go")]
        public float FleeRunDistance = 3.0f;

        [Header("Food")]
        [Tooltip("The critter's mouth. Food has to be inside this sphere to be eaten")]
        public SphereCollider Mouth;
        [Tooltip("How far away (in a straight line) it can smell food")]
        public float FoodSeekDistance = 4.0f;
        [Tooltip("It ignores food it would have to walk further than this to reach, like food on the other side of a wall")]
        public float FoodPathLimit = 10.0f;
        [Tooltip("Seconds spent eating before the food is gone")]
        public float EatTime = 5.0f;
        [Tooltip("Seconds between looking for food")]
        public float FoodScanInterval = 0.5f;
        [Tooltip("If it can't reach food within this many seconds it gives up and wanders for a bit")]
        public float GiveUpTime = 10.0f;

        [Header("Scent")]
        [Tooltip("How far away it can faintly smell food it can get to. It doesn't run for it, but its wandering drifts that way " +
                 "until it's within Food Seek Distance and goes for it")]
        [Min(0.0f)] public float ScentDistance = 15.0f;
        [Tooltip("Chance (0 to 1) that each spot it wanders to is a step toward food it smells. The rest are random as usual")]
        [Range(0.0f, 1.0f)] public float ScentPull = 0.6f;
        [Tooltip("How far a step toward food can land from the direct route, in meters, so it meanders rather than beelines")]
        [Min(0.0f)] public float ScentWobble = 1.0f;

        [Tooltip("Plays while it is eating, and stops when it finishes or is interrupted")]
        public ParticleSystem EatParticles;
        [Tooltip("Eats dead critters (items with Is Dead Critter ticked), like the super rat. Off, it leaves them alone")]
        public bool EatsDeadCritters = false;

        [Header("Necromancy")]
        [Tooltip("A necromancer doesn't eat. It goes to dead critters that have a Resurrectable, the way other critters go for food, and casts on one for Eat Time (the Eat Particles are its spell) before swapping it for its zombie")]
        public bool IsNecromancer = false;

        [Header("Poop")]
        [Tooltip("Where its poop appears. An empty child at the back of the critter")]
        public Transform PoopPoint;
        [Tooltip("Spawned at the Poop Point each time it finishes eating")]
        public GameObject PoopPrefab;

        [Header("Decals")]
        [Tooltip("The decal it leaves behind. The poop decal for now")]
        public GameObject DecalPrefab;
        [Tooltip("Optional. Each decal gets one of these materials at random, for variety. Leave empty to use the prefab's own")]
        public Material[] RandomDecalMaterials = new Material[0];
        [Tooltip("Seconds between decals")]
        public float DecalInterval = 10.0f;
        [Tooltip("Most decals this critter keeps around. The oldest is removed past this. 0 for no limit")]
        public int MaxDecals = 30;

        private Rigidbody _body;
        private Item _item;
        private CritterMover _mover;

        private enum State { Wander, Pause, Approach, Eat, Flee }
        private State _state = State.Wander;

        /// <summary>Stopped at some food, eating it. For the animations.</summary>
        public bool IsEating => !IsDead && _state == State.Eat;
        /// <summary>Running from the player. For the animations.</summary>
        public bool IsFleeing => !IsDead && _state == State.Flee;
        private Transform _player;

        private float _stateTimer;
        private float _stateLength;
        private float _decalTimer;
        private float _scanTimer;
        private float _repathTimer;
        private float _noFoodUntil;
        private Item _target;
        private bool _hasWanderPoint;

        private readonly List<GameObject> _decals = new List<GameObject>();
        private static readonly RaycastHit[] _hits = new RaycastHit[16];

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _item = GetComponent<Item>();
            _mover = GetComponent<CritterMover>();
            Health = MaxHealth;
        }

        private void OnEnable()
        {
            _item = GetComponent<Item>();
            _mover = GetComponent<CritterMover>();
            _item.OnThrown += HandleThrown;
            if (_mover != null) _mover.OnStranded += HandleStranded;
            else Debug.LogError("CritterBrain: '" + name + "' needs a mover, like a Nav Mesh Critter Mover.", this);
        }

        private void OnDisable()
        {
            if (_item != null) _item.OnThrown -= HandleThrown;
            if (_mover != null) _mover.OnStranded -= HandleStranded;
        }

        private void Start()
        {
            PlayerStats stats = FindFirstObjectByType<PlayerStats>();
            if (stats != null) _player = stats.transform;
        }

        private void HandleThrown(Vector3 velocity)
        {
            // the body that spawns in carries on with the throw
            if (DiesWhenThrown) Die(velocity, true);
        }

        // fell off the NavMesh somewhere it can never get back from
        private void HandleStranded() => Die();

        /// <summary>Hurts the critter. It dies when its health runs out. byPlayer: the player did it (their pee), so the kill earns Motivation</summary>
        public void Damage(float amount, bool byPlayer = true)
        {
            if (IsDead) return;

            Health = DiesInOneHit && amount > 0.0f ? 0.0f : Health - amount;
            if (Health <= 0.0f) Die(CurrentVelocity(), byPlayer);
        }

        /// <summary>Kills the critter, not by the player's hand (poisoned, stranded and so on).</summary>
        public void Die() { Die(CurrentVelocity(), false); }

        private Vector3 CurrentVelocity() => _body != null && !_body.isKinematic ? _body.linearVelocity : Vector3.zero;

        /// <summary>
        /// The player killed it without the usual death, like biting it (the bitten body replaces it). Gives the kill
        /// Motivation and marks it dead, so nothing counts it twice.
        /// </summary>
        public void KilledByPlayer()
        {
            if (IsDead) return;
            IsDead = true;
            RewardKill();
            if (RatSpawning.Instance != null) RatSpawning.Instance.ResetTimer();
        }

        private void RewardKill(float multiplier = 1.0f)
        {
            PlaytestLog.Count("Killed " + (_item != null ? _item.ItemName : "a critter"));
            float amount = MotivationForKill * multiplier;
            if (amount == 0.0f) return;

            PlayerStats stats = FindFirstObjectByType<PlayerStats>();
            if (stats == null) return;

            float before = stats.Motivation;
            stats.AddMotivation(amount);
            // always shown, even when Motivation was nearly full and only went up a little
            StatChangePopup.ShowSince(stats, StatType.Motivation, before, true);
        }

        // something the player threw, still flying (or bouncing) fast enough: a kill worth extra
        private void OnCollisionEnter(Collision collision)
        {
            if (IsDead || ThrownHitKillSpeed <= 0.0f || (_item != null && _item.IsHeld)) return;

            Item thrown = collision.collider.GetComponentInParent<Item>();
            if (thrown == null || thrown == _item || thrown.IsHeld || !thrown.WasThrownWithin(ThrownHitWindow)) return;

            float speed = collision.relativeVelocity.magnitude;
            if (speed < ThrownHitKillSpeed) return;

            // knocked away from whatever hit it
            Vector3 away = transform.position - thrown.transform.position;
            away.y = 0.0f;
            Vector3 knock = away.sqrMagnitude > 0.0001f ? away.normalized * speed * 0.3f : Vector3.zero;
            Die(CurrentVelocity() + knock, true, ThrownHitRewardMultiplier);
        }

        /// <summary>
        /// Kills the critter. The replacement keeps moving at the given velocity. byPlayer: the kill earns Motivation,
        /// times rewardMultiplier
        /// </summary>
        public void Die(Vector3 velocity, bool byPlayer = false, float rewardMultiplier = 1.0f)
        {
            if (IsDead) return;
            IsDead = true;
            if (byPlayer)
            {
                RewardKill(rewardMultiplier);
                // a moment's peace for whoever is cleaning up
                if (RatSpawning.Instance != null) RatSpawning.Instance.ResetTimer();
            }

            if (DeadPrefab != null)
            {
                GameObject dead = Instantiate(DeadPrefab, transform.position, Quaternion.Euler(0.0f, transform.eulerAngles.y, 0.0f));
                Rigidbody deadBody = dead.GetComponent<Rigidbody>();
                FireSystem.Carry(_item, dead.GetComponent<Item>());

                // a thrown rat's body carries on the throw, so it can take out another rat
                if (_item != null && _item.WasThrownWithin(0.1f))
                {
                    Item deadItem = dead.GetComponent<Item>();
                    if (deadItem != null) deadItem.MarkThrown();
                }

                if (deadBody != null && !deadBody.isKinematic)
                {
                    deadBody.linearVelocity = velocity;
                    ApplyDeathFlip(deadBody);
                }
            }

            Destroy(gameObject);
        }

        // the death hop: pops the body up and sends it spinning in a random direction
        private void ApplyDeathFlip(Rigidbody body)
        {
            body.AddForce(Vector3.up * DeathHopSpeed, ForceMode.VelocityChange);
            Item.Spin(body, DeathSpinMin, DeathSpinMax, DeathFlipAmount);
        }

        private void FixedUpdate()
        {
            if (IsDead || _mover == null) return;

            // held, flying or tumbling: the mover is dealing with it. start fresh once it's back on its feet
            if (!_mover.CanAct)
            {
                if (_state != State.Wander || _target != null) ResetToWander();
                SetEatEffect(false);
                return;
            }

            if (_mover.IsBusy) return;

            float dt = Time.fixedDeltaTime;

            if (TryGetComponent(out Burning _))
            {
                Panic(dt);
                return;
            }
            UpdateDecal(dt);

            // run from the player, but a critter that is eating finishes its meal first
            if (_state != State.Eat && _state != State.Flee && PlayerDistance() < FleeDistance)
            {
                _state = State.Flee;
                _target = null;
                _repathTimer = 0.0f;
            }

            switch (_state)
            {
                case State.Flee: Flee(dt); break;
                case State.Wander: Wander(dt); break;
                case State.Pause: Pause(dt); break;
                case State.Approach: Approach(dt); break;
                case State.Eat: Eat(dt); break;
            }

            SetEatEffect(_state == State.Eat);
        }

        // on fire: dashes from one spot to the next without stopping, spreading it about
        private void Panic(float dt)
        {
            SetEatEffect(false);
            _state = State.Wander;
            _target = null;
            _hasWanderPoint = false;

            _repathTimer -= dt;
            if (_repathTimer > 0.0f && !_mover.HasArrived) return;
            _repathTimer = Random.Range(0.3f, 0.9f);

            if (_mover.TryGetWanderPoint(WanderRadius, false, 0.0f, out Vector3 point)) _mover.MoveTo(point, SprintSpeed);
        }

        private void ResetToWander()
        {
            _state = State.Wander;
            _target = null;
            _hasWanderPoint = false;
        }

        private void SetEatEffect(bool eating)
        {
            if (EatParticles == null) return;

            if (eating && !EatParticles.isPlaying) EatParticles.Play();
            else if (!eating && EatParticles.isEmitting) EatParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        // ---------- states ----------

        // scurry to a spot, often along a wall, then pause there
        private void Wander(float dt)
        {
            if (LookForFood(dt)) return;

            _stateTimer += dt;

            if (!_hasWanderPoint || _stateTimer > _stateLength)
            {
                // smelling food somewhere: often the next spot is a step that way instead of a random one
                if (Random.value < ScentPull && TryGetScentPoint(out Vector3 sniffed))
                {
                    _mover.MoveTo(sniffed, MoveSpeed);
                    _hasWanderPoint = true;
                    _stateTimer = 0.0f;
                    _stateLength = Random.Range(DirectionChangeMin, DirectionChangeMax);
                    return;
                }

                bool nearWall = Random.value < WallHugChance;

                // now and then go up onto something or down off it. if there's nothing that way, try the other way,
                // and if there's nothing at all, stay on this level
                float height = 0.0f;
                if (Random.value < ChangeLevelChance) height = (Random.value < 0.5f ? 1.0f : -1.0f) * ChangeLevelHeight;

                if (_mover.TryGetWanderPoint(WanderRadius, nearWall, height, out Vector3 point) ||
                    (height != 0.0f && _mover.TryGetWanderPoint(WanderRadius, nearWall, -height, out point)) ||
                    (height != 0.0f && _mover.TryGetWanderPoint(WanderRadius, nearWall, 0.0f, out point)))
                {
                    _mover.MoveTo(point, MoveSpeed);
                    _hasWanderPoint = true;
                }

                _stateTimer = 0.0f;
                _stateLength = Random.Range(DirectionChangeMin, DirectionChangeMax);
                return;
            }

            if (_mover.HasArrived)
            {
                _mover.Stop();
                _state = State.Pause;
                _stateTimer = 0.0f;
                _stateLength = Random.Range(PauseMin, PauseMax);
            }
        }

        private void Pause(float dt)
        {
            if (LookForFood(dt)) return;

            _stateTimer += dt;
            if (_stateTimer < _stateLength) return;

            _state = State.Wander;
            _hasWanderPoint = false;
        }

        // looks for food now and then. true if it found some and is heading for it
        private bool LookForFood(float dt)
        {
            _scanTimer -= dt;
            if (_scanTimer > 0.0f || Time.time < _noFoodUntil) return false;

            _scanTimer = FoodScanInterval;
            _target = FindFood();
            if (_target == null) return false;

            _state = State.Approach;
            _stateTimer = 0.0f;
            _repathTimer = 0.0f;
            return true;
        }

        private void Approach(float dt)
        {
            if (!IsFoodStillValid(_target) || (_stateTimer += dt) > GiveUpTime)
            {
                GiveUp();
                return;
            }

            if (IsInMouth(_target))
            {
                _state = State.Eat;
                _stateTimer = 0.0f;
                _mover.Stop();
                return;
            }

            Vector3 food = FoodPoint(_target);

            // close enough: stop walking and turn the mouth onto it
            Vector3 flat = food - transform.position;
            flat.y = 0.0f;
            if (flat.magnitude <= MouthReach() + 0.05f && Mathf.Abs(food.y - transform.position.y) < 0.5f)
            {
                _mover.Stop();
                _mover.FaceTowards(food);
            }

            // food can roll about, so keep updating the route
            _repathTimer -= dt;
            if (_repathTimer > 0.0f) return;
            _repathTimer = 0.3f;

            // stand so the mouth, not the middle of the body, ends up on the food
            Vector3 stand = food - (flat.sqrMagnitude > 0.0001f ? flat.normalized : transform.forward) * MouthReach();

            if (_mover.TryGetStandPoint(stand, 0.5f, out Vector3 point) || _mover.TryGetStandPoint(food, 0.5f, out point))
            {
                _mover.MoveTo(point, MoveSpeed);
            }
            else
            {
                GiveUp();
            }
        }

        private void Eat(float dt)
        {
            _mover.Stop();

            // the food has to stay in the mouth. if it is picked up or knocked away it goes back to looking for it
            if (!IsFoodStillValid(_target) || !IsInMouth(_target))
            {
                if (_target != null && IsFoodStillValid(_target))
                {
                    _state = State.Approach;
                    _repathTimer = 0.0f;
                }
                else
                {
                    ResetToWander();
                }

                _stateTimer = 0.0f;
                return;
            }

            _mover.FaceTowards(FoodPoint(_target));
            _stateTimer += dt;

            if (_stateTimer >= EatTime)
            {
                if (PoopPrefab != null)
                {
                    Transform point = PoopPoint != null ? PoopPoint : transform;
                    Instantiate(PoopPrefab, point.position, point.rotation);
                    OnPooped?.Invoke();
                }

                if (IsNecromancer)
                {
                    Resurrect(_target);
                    return;
                }

                bool poisoned = _target.IsPoisonFood;
                Destroy(_target.gameObject);
                ResetToWander();

                if (poisoned) Die();
            }
        }

        // the corpse is swapped for its zombie, facing the same way. no poop: nothing was eaten
        private void Resurrect(Item corpse)
        {
            Resurrectable raise = corpse.GetComponent<Resurrectable>();
            ResetToWander();
            if (raise == null || raise.Zombie == null) return;

            NavMeshQueryFilter filter = new NavMeshQueryFilter { areaMask = NavMesh.AllAreas };
            NavMeshAgent agent = raise.Zombie.GetComponent<NavMeshAgent>();
            if (agent != null) filter.agentTypeID = agent.agentTypeID;

            // the corpse may have landed off the floor the zombie can walk on, so it gets up on the nearest bit of it
            Vector3 at = NavMesh.SamplePosition(corpse.transform.position, out NavMeshHit hit, 1.5f, filter) ? hit.position : transform.position;
            Quaternion facing = Quaternion.Euler(0.0f, corpse.transform.eulerAngles.y, 0.0f);

            Destroy(corpse.gameObject);
            GameObject zombie = Instantiate(raise.Zombie, at, facing);
            zombie.name = raise.Zombie.name;
        }

        // run to a reachable spot that ends up as far from the player as possible
        private void Flee(float dt)
        {
            if (PlayerDistance() >= SafeDistance)
            {
                ResetToWander();
                return;
            }

            _repathTimer -= dt;
            if (_repathTimer > 0.0f && !_mover.HasArrived) return;
            _repathTimer = 0.5f;

            Vector3 away = transform.position - _player.position;
            away.y = 0.0f;
            float awayAngle = away.sqrMagnitude > 0.0001f ? Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg : Random.Range(0.0f, 360.0f);

            float[] offsets = { 0.0f, 35.0f, -35.0f, 70.0f, -70.0f, 110.0f, -110.0f, 180.0f };
            float bestScore = float.MinValue;
            Vector3 best = default;
            bool found = false;

            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 direction = Quaternion.Euler(0.0f, awayAngle + offsets[i], 0.0f) * Vector3.forward;
                // a wide search, so a critter up on a counter can find the floor and jump down to get away
                if (!_mover.TryGetStandPoint(transform.position + direction * FleeRunDistance, 1.5f, out Vector3 point)) continue;
                if (!_mover.CanReach(point, out float length) || length > FleeRunDistance * 2.5f) continue;

                // further from the player is better, and a long detour is worse
                float score = Vector3.Distance(point, _player.position) - length * 0.25f;

                if (score > bestScore)
                {
                    bestScore = score;
                    best = point;
                    found = true;
                }
            }

            if (found) _mover.MoveTo(best, SprintSpeed);
        }

        private float PlayerDistance()
        {
            if (_player == null) return float.MaxValue;
            return Vector3.Distance(_player.position, transform.position);
        }

        private void GiveUp()
        {
            ResetToWander();
            _noFoodUntil = Time.time + 5.0f;
        }

        // ---------- food ----------

        private static readonly List<Item> _scentCandidates = new List<Item>();

        // a spot part of the way toward the nearest food it can smell and get to, a little off the direct route
        private bool TryGetScentPoint(out Vector3 point)
        {
            point = default;
            if (ScentDistance <= 0.0f || Time.time < _noFoodUntil) return false;

            // the few nearest by straight line, then the nearest of those by the walk
            _scentCandidates.Clear();
            float scentSqr = ScentDistance * ScentDistance;
            for (int i = 0; i < Item.All.Count; i++)
            {
                Item candidate = Item.All[i];
                if (IsFoodStillValid(candidate) && (FoodPoint(candidate) - transform.position).sqrMagnitude <= scentSqr) _scentCandidates.Add(candidate);
            }
            if (_scentCandidates.Count == 0) return false;

            _scentCandidates.Sort((a, b) => (FoodPoint(a) - transform.position).sqrMagnitude.CompareTo((FoodPoint(b) - transform.position).sqrMagnitude));

            float step = Random.Range(0.4f, 1.0f) * WanderRadius;
            float bestLength = ScentDistance * 2.0f;
            bool found = false;

            for (int i = 0; i < Mathf.Min(3, _scentCandidates.Count); i++)
            {
                if (!_mover.TryGetPointToward(FoodPoint(_scentCandidates[i]), step, out Vector3 along, out float length)) continue;
                if (length > bestLength) continue;

                bestLength = length;
                point = along;
                found = true;
            }
            if (!found) return false;

            // wobble off the route a little, keeping the straight step if the wobble lands nowhere it can go
            Vector2 wobble = Random.insideUnitCircle * ScentWobble;
            if (_mover.TryGetStandPoint(point + new Vector3(wobble.x, 0.0f, wobble.y), 0.5f, out Vector3 wobbled) &&
                _mover.CanReach(wobbled, out float wobbleLength) && wobbleLength <= step * 2.0f + ScentWobble)
            {
                point = wobbled;
            }

            return true;
        }

        private Item FindFood()
        {
            Item best = null;
            float bestLength = FoodPathLimit;
            float seekSqr = FoodSeekDistance * FoodSeekDistance;

            for (int i = 0; i < Item.All.Count; i++)
            {
                Item candidate = Item.All[i];
                if (!IsFoodStillValid(candidate)) continue;

                Vector3 food = FoodPoint(candidate);
                if ((food - transform.position).sqrMagnitude > seekSqr) continue;

                // only food it can actually walk (or jump) to, like food up on a counter or down the stairs
                if (!_mover.TryGetStandPoint(food, 0.5f, out Vector3 point)) continue;
                if (!_mover.CanReach(point, out float length) || length > bestLength) continue;

                best = candidate;
                bestLength = length;
            }

            return best;
        }

        private bool IsFoodStillValid(Item food)
        {
            if (food == null || food == _item || food.IsHeld || food.InContainer) return false;
            // a necromancer wants dead critters it can bring back, and nothing else
            if (IsNecromancer) return food.IsDeadCritter && food.GetComponent<Resurrectable>() != null;
            if (food.IsDeadCritter && !EatsDeadCritters) return false;

            // a crate with something edible inside counts as food: it gets eaten and the contents spill out
            return food.IsFood || food.IsPoisonFood || (food.AsCrate != null && food.AsCrate.ContainsEdible);
        }

        // the middle of the food's collider, because the item's origin is often at its base.
        // a crate is too big for that, so it's the nearest point on its side to the critter instead
        private Vector3 FoodPoint(Item food) => FoodPoint(food, transform.position);

        private static Vector3 FoodPoint(Item food, Vector3 from)
        {
            if (food.AsCrate == null)
            {
                Collider c = food.GetComponentInChildren<Collider>();
                return c != null && c.enabled ? c.bounds.center : food.transform.position;
            }

            foreach (Collider c in food.GetComponentsInChildren<Collider>())
            {
                if (!c.enabled || c.isTrigger) continue;
                return c is MeshCollider mesh && !mesh.convex ? c.bounds.ClosestPoint(from) : c.ClosestPoint(from);
            }

            return food.transform.position;
        }

        // how far in front of the critter's middle its mouth is
        private float MouthReach()
        {
            if (Mouth == null) return 0.1f;
            Vector3 local = transform.InverseTransformPoint(Mouth.transform.TransformPoint(Mouth.center));
            return Mathf.Max(0.0f, local.z);
        }

        private bool IsInMouth(Item food)
        {
            if (Mouth == null) return false;

            Transform t = Mouth.transform;
            float radius = Mouth.radius * Mathf.Max(t.lossyScale.x, Mathf.Max(t.lossyScale.y, t.lossyScale.z));
            Vector3 center = t.TransformPoint(Mouth.center);

            return (FoodPoint(food, center) - center).sqrMagnitude <= radius * radius;
        }

        // ---------- decals ----------

        private void UpdateDecal(float dt)
        {
            if (DecalPrefab == null) return;

            _decalTimer += dt;
            if (_decalTimer < DecalInterval) return;
            _decalTimer = 0.0f;

            Vector3 origin = transform.position + transform.up * 0.1f;
            int count = Physics.RaycastNonAlloc(origin, -transform.up, _hits, 1.0f, ~0, QueryTriggerInteraction.Ignore);
            RaycastHit best = default;
            float bestDistance = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                if (_hits[i].collider.transform.IsChildOf(transform)) continue;

                if (_hits[i].distance < bestDistance)
                {
                    best = _hits[i];
                    bestDistance = _hits[i].distance;
                }
            }

            if (best.collider == null || !DecalAnchor.IsStaticSurface(best.collider)) return;

            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, best.normal) * Quaternion.Euler(0.0f, Random.Range(0.0f, 360.0f), 0.0f);
            GameObject decal = Instantiate(DecalPrefab, best.point, rotation);
            DecalAnchor.PickMaterial(decal, RandomDecalMaterials);
            DecalAnchor.Attach(decal, best.collider, best.normal);
            _decals.Add(decal);

            _decals.RemoveAll(d => d == null);

            if (MaxDecals > 0 && _decals.Count > MaxDecals)
            {
                Destroy(_decals[0]);
                _decals.RemoveAt(0);
            }
        }
    }
}
