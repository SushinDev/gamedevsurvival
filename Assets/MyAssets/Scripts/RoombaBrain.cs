using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Drives a roomba around the house on the NavMesh, like a slow rat that can't jump. It wanders about, and when what
    /// it's after is close and it can get there, it heads for it:
    /// Clean Stains: floor stains. Any it rolls over are cleaned away.
    /// Hunt Rats: live rats on the ground it can reach. Killing them is the Roomba Knife's job.
    /// Needs a mover (Nav Mesh Critter Mover, with Can Jump off) and an Item, like a rat.
    /// </summary>
    [RequireComponent(typeof(Item))]
    public class RoombaBrain : MonoBehaviour
    {
        public enum RoombaJob { CleanStains, HuntRats }

        [Tooltip("What it goes looking for")]
        public RoombaJob Job = RoombaJob.CleanStains;

        [Header("Moving")]
        [Tooltip("Meters per second. A rat wanders at 0.8")]
        [Min(0.05f)] public float MoveSpeed = 0.3f;
        [Tooltip("How far away the spots it wanders to are")]
        [Min(0.5f)] public float WanderRadius = 3.0f;
        [Tooltip("Chance a wander spot is along a wall")]
        [Range(0.0f, 1.0f)] public float WallHugChance = 0.5f;
        [Tooltip("Seconds it waits at a spot before moving on")]
        public float PauseMin = 0.5f;
        public float PauseMax = 2.0f;
        [Tooltip("Seconds before it picks a new spot even if it hasn't got there")]
        public float DirectionChangeMin = 5.0f;
        public float DirectionChangeMax = 9.0f;

        [Header("Seeking")]
        [Tooltip("How close (straight line) a stain or rat has to be before it goes for it")]
        [Min(0.5f)] public float SeekDistance = 4.0f;
        [Tooltip("Seconds between looks around for something to go for")]
        [Min(0.1f)] public float ScanInterval = 0.5f;
        [Tooltip("Seconds it tries to reach one thing before giving up on it for a while")]
        [Min(1.0f)] public float GiveUpTime = 15.0f;

        [Header("Cleaning")]
        [Tooltip("Floor stains whose middle is this close to the roomba's middle are cleaned. About the roomba's radius")]
        [Min(0.05f)] public float CleanRadius = 0.22f;
        [Tooltip("How flat a stain has to be to count as on the floor (1 is perfectly flat). Others are left for the sprayer")]
        [Range(0.0f, 1.0f)] public float FloorFlatness = 0.7f;

        private enum State { Wander, Pause, Seek }
        private State _state = State.Wander;

        private Item _item;
        private CritterMover _mover;
        private float _stateTimer, _stateLength, _scanTimer, _repathTimer;
        private bool _hasWanderPoint;

        private DecalAnchor _stain;
        private CritterBrain _rat;
        private readonly Dictionary<Object, float> _ignoreUntil = new Dictionary<Object, float>();
        private readonly List<Object> _expired = new List<Object>();

        /// <summary>A floor stain this brain would go for (and clean by rolling over it).</summary>
        public bool IsFloorStain(DecalAnchor stain) => stain != null && stain.Normal.y >= FloorFlatness;

        private void Awake()
        {
            _item = GetComponent<Item>();
            _mover = GetComponent<CritterMover>();
            if (_mover == null) Debug.LogError("RoombaBrain: '" + name + "' needs a mover, like a Nav Mesh Critter Mover.", this);
        }

        private void FixedUpdate()
        {
            if (_mover == null) return;

            // held, flying or tumbling: the mover is dealing with it. start fresh once it's back on its wheels
            if (!_mover.CanAct || _item.IsHeld)
            {
                ResetToWander();
                return;
            }
            if (_mover.IsBusy) return;

            float dt = Time.fixedDeltaTime;
            if (Job == RoombaJob.CleanStains) CleanUnder();

            switch (_state)
            {
                case State.Wander: Wander(dt); break;
                case State.Pause: Pause(dt); break;
                case State.Seek: Seek(dt); break;
            }
        }

        private void ResetToWander()
        {
            _state = State.Wander;
            _hasWanderPoint = false;
            _stain = null;
            _rat = null;
        }

        // ---------- cleaning ----------

        // the roomba's pivot sits on the floor (Base Offset 0)
        private Vector3 Ground => transform.position;

        private void CleanUnder()
        {
            if (DecalAnchor.AnyNear(Ground, Vector3.up, CleanRadius)) DecalAnchor.CleanNear(Ground, Vector3.up, CleanRadius);
        }

        // ---------- wandering ----------

        private void Wander(float dt)
        {
            if (LookForTarget(dt)) return;

            _stateTimer += dt;
            if (!_hasWanderPoint || _stateTimer > _stateLength)
            {
                if (_mover.TryGetWanderPoint(WanderRadius, Random.value < WallHugChance, 0.0f, out Vector3 point))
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
            if (LookForTarget(dt)) return;

            _stateTimer += dt;
            if (_stateTimer < _stateLength) return;
            _state = State.Wander;
            _hasWanderPoint = false;
        }

        // ---------- seeking ----------

        private bool LookForTarget(float dt)
        {
            _scanTimer -= dt;
            if (_scanTimer > 0.0f) return false;
            _scanTimer = ScanInterval;
            ForgetOldIgnores();

            bool found = Job == RoombaJob.CleanStains ? FindStain() : FindRat();
            if (!found) return false;

            _state = State.Seek;
            _stateTimer = 0.0f;
            _repathTimer = 0.0f;
            return true;
        }

        private bool FindStain()
        {
            _stain = null;
            float best = SeekDistance * SeekDistance;
            IReadOnlyList<DecalAnchor> all = DecalAnchor.All;
            // nearest first, checking the route only for ones that are closer than the best so far
            for (int i = 0; i < all.Count; i++)
            {
                DecalAnchor stain = all[i];
                if (!IsFloorStain(stain) || Ignored(stain)) continue;
                float d = (stain.transform.position - transform.position).sqrMagnitude;
                if (d >= best || !Reachable(stain.transform.position)) continue;
                best = d;
                _stain = stain;
            }
            return _stain != null;
        }

        private bool FindRat()
        {
            _rat = null;
            float best = SeekDistance * SeekDistance;
            CritterBrain[] rats = FindObjectsByType<CritterBrain>(FindObjectsSortMode.None);
            for (int i = 0; i < rats.Length; i++)
            {
                if (!IsHuntable(rats[i]) || Ignored(rats[i])) continue;
                float d = (rats[i].transform.position - transform.position).sqrMagnitude;
                if (d >= best || !Reachable(rats[i].transform.position)) continue;
                best = d;
                _rat = rats[i];
            }
            return _rat != null;
        }

        // a live rat walking about on the NavMesh: not held, flying or tumbling
        private static bool IsHuntable(CritterBrain rat)
        {
            if (rat == null || rat.IsDead) return false;
            Item item = rat.GetComponent<Item>();
            if (item != null && item.IsHeld) return false;
            CritterMover mover = rat.GetComponent<CritterMover>();
            return mover != null && mover.CanAct;
        }

        private bool Reachable(Vector3 point)
        {
            return _mover.TryGetStandPoint(point, 0.5f, out Vector3 stand) && _mover.CanReach(stand, out _);
        }

        private void Seek(float dt)
        {
            bool valid = Job == RoombaJob.CleanStains ? _stain != null : IsHuntable(_rat);
            if (!valid)
            {
                // cleaned, killed or gone: back to wandering
                _mover.Stop();
                ResetToWander();
                return;
            }

            Object target = Job == RoombaJob.CleanStains ? (Object)_stain : _rat;
            if ((_stateTimer += dt) > GiveUpTime)
            {
                _ignoreUntil[target] = Time.time + GiveUpTime;
                _mover.Stop();
                ResetToWander();
                return;
            }

            // rats keep moving, so the route is kept up to date
            _repathTimer -= dt;
            if (_repathTimer > 0.0f) return;
            _repathTimer = 0.3f;

            Vector3 goal = Job == RoombaJob.CleanStains ? _stain.transform.position : _rat.transform.position;
            if (_mover.TryGetStandPoint(goal, 0.5f, out Vector3 stand) && _mover.CanReach(stand, out _))
            {
                _mover.MoveTo(stand, MoveSpeed);
            }
            else
            {
                _ignoreUntil[target] = Time.time + GiveUpTime;
                _mover.Stop();
                ResetToWander();
            }
        }

        private bool Ignored(Object thing) => _ignoreUntil.TryGetValue(thing, out float until) && Time.time < until;

        private void ForgetOldIgnores()
        {
            if (_ignoreUntil.Count == 0) return;
            _expired.Clear();
            foreach (var pair in _ignoreUntil) if (pair.Key == null || Time.time >= pair.Value) _expired.Add(pair.Key);
            for (int i = 0; i < _expired.Count; i++) _ignoreUntil.Remove(_expired[i]);
        }
    }
}
