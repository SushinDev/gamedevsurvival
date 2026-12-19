using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// What makes a super rat more than a big rat. Goes next to its CritterBrain.
    /// - Leaps at the player now and then (every Pounce Interval seconds or so) when they're in range and in sight. Landing
    ///   on them hurts them by Pounce Damage.
    /// - Won't stay held: it wriggles in the player's hand and breaks free after Break Free Time, with a sound and a burst,
    ///   biting for the same damage on the way.
    /// Its size and poop (human poop) are set on the prefab itself.
    /// </summary>
    [RequireComponent(typeof(CritterBrain))]
    public class SuperRat : MonoBehaviour
    {
        [Header("Pounce")]
        [Tooltip("Seconds between leaps at the player: a random time between these two each time")]
        public Vector2 PounceInterval = new Vector2(25.0f, 35.0f);
        [Tooltip("It only leaps when the player is between these two distances away, in metres")]
        public Vector2 PounceRange = new Vector2(0.8f, 3.5f);
        [Tooltip("Most the player can be above or below it to leap at them, in metres")]
        [Min(0.0f)] public float PounceMaxHeight = 1.5f;
        [Tooltip("How fast it flies across the ground in a leap, in metres a second")]
        [Min(0.5f)] public float PounceSpeed = 5.0f;
        [Tooltip("Where on the player it aims, in metres above their feet")]
        [Min(0.0f)] public float AimHeight = 0.9f;
        [Tooltip("Health the player loses when it lands on them")]
        [Min(0.0f)] public float PounceDamage = 10.0f;
        [Tooltip("Plays when it leaps")]
        public SoundEvent PounceSound = new SoundEvent();
        [Tooltip("Plays when it lands on the player")]
        public SoundEvent HitSound = new SoundEvent();

        [Header("Breaking Free")]
        [Tooltip("Seconds it stays in the player's hand before breaking free")]
        [Min(0.0f)] public float BreakFreeTime = 1.0f;
        [Tooltip("How fast it springs out of the hand, in metres a second")]
        [Min(0.0f)] public float BreakFreeSpeed = 3.0f;
        [Tooltip("How hard it wriggles while held, in degrees")]
        [Min(0.0f)] public float Wriggle = 12.0f;
        [Tooltip("Plays when it breaks free")]
        public SoundEvent BreakFreeSound = new SoundEvent();
        [Tooltip("Made where it breaks free, like a burst of fur. It should clear itself up")]
        public GameObject BreakFreeEffect;

        private CritterBrain _brain;
        private CritterMover _mover;
        private Item _item;
        private Rigidbody _body;
        private Collider _collider;
        private Transform _wriggler;
        private Quaternion _wrigglerRotation;

        private PlayerStats _player;
        private Collider _playerCollider;
        private PlayerInteraction _hands;

        private float _nextPounce;
        private float _nextLook;
        private float _pounceUntil = -1.0f;
        private float _heldSince = -1.0f;

        private static readonly RaycastHit[] _hits = new RaycastHit[16];

        private void Awake()
        {
            _brain = GetComponent<CritterBrain>();
            _mover = GetComponent<CritterMover>();
            _item = GetComponent<Item>();
            _body = GetComponent<Rigidbody>();
            foreach (Collider c in GetComponentsInChildren<Collider>())
            {
                if (!c.isTrigger) { _collider = c; break; }
            }

            // wriggles the same part that squashes when it jumps
            NavMeshCritterMover navMover = _mover as NavMeshCritterMover;
            _wriggler = navMover != null ? navMover.Body : null;
            if (_wriggler != null) _wrigglerRotation = _wriggler.localRotation;
        }

        private void OnEnable() { _item.OnGrabbed += HandleGrabbed; }
        private void OnDisable() { if (_item != null) _item.OnGrabbed -= HandleGrabbed; }

        private void Start()
        {
            _player = FindFirstObjectByType<PlayerStats>();
            if (_player != null)
            {
                _playerCollider = _player.GetComponent<CharacterController>();
                if (_playerCollider == null) _playerCollider = _player.GetComponentInChildren<Collider>();
                _hands = _player.GetComponent<PlayerInteraction>();
            }
            if (_hands == null) _hands = FindFirstObjectByType<PlayerInteraction>();

            PlanNextPounce();
        }

        private void PlanNextPounce()
        {
            _nextPounce = Time.time + Random.Range(Mathf.Min(PounceInterval.x, PounceInterval.y), Mathf.Max(PounceInterval.x, PounceInterval.y));
        }

        private void FixedUpdate()
        {
            if (_brain.IsDead || _player == null) return;

            if (Time.time < _pounceUntil)
            {
                if (_item.IsHeld) _pounceUntil = -1.0f;
                else if (TouchingPlayer()) HitPlayer();
                return;
            }

            TryPounce();
        }

        // ---------- pouncing ----------

        private void TryPounce()
        {
            if (Time.time < _nextPounce || Time.time < _nextLook) return;
            if (_item.IsHeld || _mover == null || !_mover.CanAct || _mover.IsBusy || _brain.IsEating) return;
            // checked a few times a second, not every step
            _nextLook = Time.time + 0.25f;

            Vector3 target = _player.transform.position + Vector3.up * AimHeight;
            Vector3 from = transform.position;
            Vector3 flat = target - from;
            float height = flat.y;
            flat.y = 0.0f;
            float distance = flat.magnitude;

            if (distance < PounceRange.x || distance > PounceRange.y || Mathf.Abs(height) > PounceMaxHeight) return;
            if (!CanSeePlayer(target)) return;

            // a throw that reaches the player's chest: across at Pounce Speed, and up enough to beat gravity on the way
            float time = distance / PounceSpeed;
            float gravity = -Physics.gravity.y;
            Vector3 velocity = flat / time;
            velocity.y = height / time + 0.5f * gravity * time;

            // face them as it goes
            Quaternion facing = Quaternion.LookRotation(flat.normalized, Vector3.up);
            transform.rotation = facing;
            _body.rotation = facing;

            if (!_mover.Launch(velocity)) return;

            _pounceUntil = Time.time + time + 0.4f;
            PlanNextPounce();
            if (PounceSound != null && PounceSound.IsSet) SoundManager.PlayAt(PounceSound, transform.position, SoundGroup.Items, this, "Super Rat > Pounce Sound");
        }

        private bool CanSeePlayer(Vector3 target)
        {
            Vector3 eye = transform.position + Vector3.up * 0.15f;
            Vector3 toTarget = target - eye;
            int count = Physics.RaycastNonAlloc(eye, toTarget.normalized, _hits, toTarget.magnitude, ~0, QueryTriggerInteraction.Ignore);

            float nearest = float.MaxValue;
            bool player = false;
            for (int i = 0; i < count; i++)
            {
                Collider hit = _hits[i].collider;
                if (hit.transform.IsChildOf(transform) || _hits[i].distance >= nearest) continue;
                nearest = _hits[i].distance;
                player = hit.GetComponentInParent<PlayerStats>() != null;
            }
            // nothing in the way at all also means it can see them
            return count == 0 || nearest == float.MaxValue || player;
        }

        private bool TouchingPlayer()
        {
            if (_collider == null || _playerCollider == null) return false;

            Bounds bounds = _collider.bounds;
            Vector3 centre = bounds.center;
            float reach = Mathf.Min(bounds.extents.x, Mathf.Min(bounds.extents.y, bounds.extents.z)) + 0.08f;
            return (_playerCollider.ClosestPoint(centre) - centre).sqrMagnitude <= reach * reach;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (Time.time < _pounceUntil && collision.collider.GetComponentInParent<PlayerStats>() != null) HitPlayer();
        }

        private void HitPlayer()
        {
            _pounceUntil = -1.0f;

            Hurt();
            if (HitSound != null && HitSound.IsSet) SoundManager.PlayAt(HitSound, transform.position, SoundGroup.Items, this, "Super Rat > Hit Sound");

            // bounces off them
            Vector3 away = transform.position - _player.transform.position;
            away.y = 0.0f;
            away = away.sqrMagnitude > 0.0001f ? away.normalized : -transform.forward;
            if (!_body.isKinematic) _body.linearVelocity = away * 1.5f + Vector3.up * 2.0f;
        }

        private void Hurt()
        {
            float before = _player.Health;
            _player.AddHealth(-PounceDamage);
            StatChangePopup.ShowSince(_player, StatType.Health, before, true);
            PlayerHurt.Hit();
        }

        // ---------- breaking free ----------

        private void HandleGrabbed()
        {
            _heldSince = Time.time;
            _pounceUntil = -1.0f;
        }

        private void Update()
        {
            if (_brain.IsDead) return;

            if (!_item.IsHeld)
            {
                _heldSince = -1.0f;
                return;
            }

            if (_heldSince < 0.0f) _heldSince = Time.time;
            if (Time.time - _heldSince >= BreakFreeTime) BreakFree();
        }

        // wriggles while held, harder as it gets closer to breaking free
        private void LateUpdate()
        {
            if (_wriggler == null) return;

            if (!_item.IsHeld || _brain.IsDead)
            {
                _wriggler.localRotation = _wrigglerRotation;
                return;
            }

            float build = BreakFreeTime > 0.0f ? Mathf.Clamp01((Time.time - _heldSince) / BreakFreeTime) : 1.0f;
            float amount = Wriggle * (0.4f + 0.6f * build);
            float t = Time.time * 22.0f;
            _wriggler.localRotation = _wrigglerRotation * Quaternion.Euler(
                (Mathf.PerlinNoise(t, 0.0f) - 0.5f) * 2.0f * amount,
                (Mathf.PerlinNoise(0.0f, t) - 0.5f) * 2.0f * amount,
                (Mathf.PerlinNoise(t, t) - 0.5f) * 2.0f * amount);
        }

        private void BreakFree()
        {
            _heldSince = -1.0f;
            if (_hands == null || _hands.HeldItem != _item) return;

            _hands.ForceDrop();
            if (_wriggler != null) _wriggler.localRotation = _wrigglerRotation;
            if (_player != null) Hurt();   // it bites on the way out

            // springs out forward and up, away from the player's face, a little to one side
            Transform view = Camera.main != null ? Camera.main.transform : _player.transform;
            Vector3 forward = view.forward;
            forward.y = 0.0f;
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : _player.transform.forward;
            Vector3 side = Vector3.Cross(Vector3.up, forward) * Random.Range(-0.6f, 0.6f);
            if (!_body.isKinematic) _body.linearVelocity = (forward + side).normalized * BreakFreeSpeed + Vector3.up * BreakFreeSpeed * 0.7f;

            if (BreakFreeSound != null && BreakFreeSound.IsSet) SoundManager.PlayAt(BreakFreeSound, transform.position, SoundGroup.Items, this, "Super Rat > Break Free Sound");
            if (BreakFreeEffect != null) Instantiate(BreakFreeEffect, transform.position, Quaternion.identity);
        }
    }
}
