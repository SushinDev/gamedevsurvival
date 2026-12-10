using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Plays a critter's model animations (idle, walk, run, eat) from what its CritterBrain and CritterMover are doing.
    /// Put it on the critter (next to the brain) and point Animator at the model's Animator. The Animator Controller needs
    /// states named like the State Names below; this script cross-fades between them, so no transitions are needed.
    /// Walking and running play faster or slower to match how fast the critter is really going, so the feet don't slide.
    /// </summary>
    public class CritterAnimator : MonoBehaviour
    {
        [Tooltip("The model's Animator. Found in the children if left empty")]
        public Animator Animator;

        [Header("State Names")]
        public string IdleState = "Idle";
        public string WalkState = "Walk";
        public string RunState = "Run";
        public string EatState = "Eat";
        [Tooltip("Played while picked up, thrown or tumbling")]
        public string HeldState = "Eat";

        [Header("Choosing")]
        [Tooltip("Slower than this (meters per second) counts as standing still")]
        [Min(0.0f)] public float MoveThreshold = 0.08f;
        [Tooltip("Faster than this runs instead of walks. 0 uses halfway between the brain's Move Speed and Sprint Speed")]
        [Min(0.0f)] public float RunThreshold = 0.0f;
        [Tooltip("How quickly the measured speed follows the real speed. Higher reacts faster, lower is steadier")]
        [Min(0.1f)] public float SpeedSmoothing = 8.0f;
        [Tooltip("Seconds to blend from one animation to the next")]
        [Min(0.0f)] public float FadeTime = 0.15f;
        [Tooltip("Keeps eating this many seconds after the brain stops, so food nudged in and out of the mouth doesn't flicker it")]
        [Min(0.0f)] public float EatHoldTime = 0.5f;
        [Tooltip("An animation plays at least this long before changing to another (fleeing and being picked up change straight away)")]
        [Min(0.0f)] public float MinStateTime = 0.2f;

        [Header("Playback Speed")]
        [Tooltip("Moving at this speed plays the walk at its normal rate. 0 uses the brain's Move Speed")]
        [Min(0.0f)] public float WalkClipSpeed = 0.0f;
        [Tooltip("Moving at this speed plays the run at its normal rate. 0 uses the brain's Sprint Speed")]
        [Min(0.0f)] public float RunClipSpeed = 0.0f;
        [Tooltip("Slowest and fastest the walk and run can play, as a multiple of their normal rate")]
        [Min(0.0f)] public float MinPlayRate = 0.5f;
        [Min(0.0f)] public float MaxPlayRate = 2.0f;
        [Tooltip("The Animator float parameter that sets the walk and run states' speed (their Multiplier)")]
        public string PlayRateParameter = "PlayRate";

        private CritterBrain _brain;
        private CritterMover _mover;
        private Vector3 _lastPosition;
        private float _speed;
        private string _current;
        private float _currentSince;
        private float _lastEating = -999.0f;
        private int _playRateHash;
        private bool _hasPlayRate;

        private void Awake()
        {
            _brain = GetComponent<CritterBrain>();
            _mover = GetComponent<CritterMover>();
            if (Animator == null) Animator = GetComponentInChildren<Animator>(true);
            if (Animator == null)
            {
                Debug.LogWarning("CritterAnimator: '" + name + "' has no Animator in its children, so it won't animate.", this);
                enabled = false;
                return;
            }

            _playRateHash = Animator.StringToHash(PlayRateParameter);
            foreach (AnimatorControllerParameter p in Animator.parameters)
                if (p.nameHash == _playRateHash && p.type == AnimatorControllerParameterType.Float) _hasPlayRate = true;
        }

        private void OnEnable()
        {
            _lastPosition = transform.position;
            _speed = 0.0f;
            _current = null;
        }

        // movement happens in FixedUpdate, so it's measured there too (Update would see steps of zero between them)
        private void FixedUpdate()
        {
            Vector3 moved = transform.position - _lastPosition;
            _lastPosition = transform.position;
            moved.y = 0.0f;

            float dt = Time.fixedDeltaTime;
            float speed = dt > 0.0f ? moved.magnitude / dt : 0.0f;
            _speed = Mathf.Lerp(_speed, speed, 1.0f - Mathf.Exp(-SpeedSmoothing * dt));
        }

        private void Update()
        {
            if (Animator == null || Animator.runtimeAnimatorController == null) return;

            float walkSpeed = WalkClipSpeed > 0.0f ? WalkClipSpeed : (_brain != null ? _brain.MoveSpeed : 0.8f);
            float runSpeed = RunClipSpeed > 0.0f ? RunClipSpeed : (_brain != null ? _brain.SprintSpeed : 2.0f);
            float runThreshold = RunThreshold > 0.0f ? RunThreshold : (walkSpeed + runSpeed) * 0.5f;

            string state;
            float rate = 1.0f;
            bool urgent = false;

            if (_brain != null && _brain.IsEating) _lastEating = Time.time;
            bool fleeing = _brain != null && _brain.IsFleeing;

            if (_mover != null && !_mover.CanAct && !_mover.IsBusy)
            {
                state = HeldState;
                urgent = true;
                _lastEating = -999.0f;
            }
            else if (fleeing)
            {
                state = RunState;
                rate = _speed / Mathf.Max(0.01f, runSpeed);
                urgent = true;
                _lastEating = -999.0f;
            }
            else if (Time.time - _lastEating <= EatHoldTime)
            {
                state = EatState;
            }
            else if ((_mover != null && _mover.IsBusy) || _speed > runThreshold)
            {
                // jumping counts as running
                state = RunState;
                if (_mover == null || !_mover.IsBusy) rate = _speed / Mathf.Max(0.01f, runSpeed);
            }
            else if (_speed > MoveThreshold)
            {
                state = WalkState;
                rate = _speed / Mathf.Max(0.01f, walkSpeed);
            }
            else
            {
                state = IdleState;
            }

            if (_hasPlayRate) Animator.SetFloat(_playRateHash, Mathf.Clamp(rate, MinPlayRate, Mathf.Max(MinPlayRate, MaxPlayRate)));
            Play(state, urgent);
        }

        private void Play(string state, bool urgent)
        {
            if (state == _current || string.IsNullOrEmpty(state)) return;
            if (!urgent && _current != null && Time.time - _currentSince < MinStateTime) return;

            if (_current == null) Animator.Play(state, 0, Random.value); // start at a random point, so rats aren't in step
            else Animator.CrossFadeInFixedTime(state, FadeTime, 0);
            _current = state;
            _currentSince = Time.time;
        }
    }
}
