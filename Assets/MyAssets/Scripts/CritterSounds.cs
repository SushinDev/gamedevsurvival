using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// A critter's sounds. Put it on a rat, a dead rat, or anything else that should make a noise when it appears.
    /// - Spawn Sound plays when it appears (a rat sneaking in, or a dead rat left behind when one dies). Things already in
    ///   the room when the game starts or loads stay quiet.
    /// The rest only play on a living critter with a CritterBrain, and are simply never used on one without:
    /// - Idle Sound every so often (Idle Interval Min to Max seconds), while it's alive.
    /// - Poop Sound each time it poops.
    /// - Eat Loop while it's eating.
    /// - Run Loop while it's on its feet and moving.
    /// It makes its own AudioSources if none are assigned, so it works as soon as it's added. Those only carry as far as Range
    /// says (10 m by default), unlike most sounds, which follow the Sound Manager's 3D Sound settings.
    /// </summary>
    public class CritterSounds : MonoBehaviour
    {
        [Header("Sounds")]
        [Tooltip("Plays when it appears")]
        public SoundEvent SpawnSound = new SoundEvent();
        [Tooltip("Plays now and then while it's alive")]
        public SoundEvent IdleSound = new SoundEvent();
        [Tooltip("Plays each time it poops")]
        public SoundEvent PoopSound = new SoundEvent();
        [Tooltip("Loops while it's eating")]
        public SoundEvent EatLoop = new SoundEvent();
        [Tooltip("Loops while it's moving")]
        public SoundEvent RunLoop = new SoundEvent();

        [Header("Timing")]
        [Tooltip("Seconds between idle sounds: a random time between these two each time")]
        [Min(0.1f)] public float IdleIntervalMin = 5.0f;
        [Min(0.1f)] public float IdleIntervalMax = 10.0f;
        [Tooltip("Anything that appears within this many seconds of the scene starting (or a save loading) doesn't play its Spawn Sound, " +
                 "so a room full of rats isn't one big squeak")]
        [Min(0.0f)] public float QuietAtStart = 1.0f;
        [Tooltip("Slower than this (meters per second) counts as standing still, so the Run Loop stops")]
        [Min(0.0f)] public float MoveThreshold = 0.08f;
        [Tooltip("Keeps the Eat Loop going this many seconds after it stops eating, so food nudged in and out of the mouth doesn't stutter it")]
        [Min(0.0f)] public float EatHoldTime = 0.5f;

        [Header("Range")]
        [Tooltip("How far its sounds carry. Used by the AudioSources it makes itself, instead of the Sound Manager's 3D Sound " +
                 "settings, so a rat across the house isn't heard. For a source you assign yourself, put a Sound Range next to it instead")]
        public SoundRangeSettings Range = new SoundRangeSettings();

        [Header("Audio Sources")]
        [Tooltip("Optional. Plays the spawn, idle and poop sounds. Made automatically if left empty")]
        public AudioSource OneShotAudio;
        [Tooltip("Optional. Plays the Eat Loop. Made automatically if left empty")]
        public AudioSource EatAudio;
        [Tooltip("Optional. Plays the Run Loop. Made automatically if left empty")]
        public AudioSource RunAudio;

        private CritterBrain _brain;
        private CritterMover _mover;
        private float _idleTimer;
        private float _lastEating = -999.0f;
        private Vector3 _lastPosition;
        private float _speed;

        private bool Alive => _brain != null && !_brain.IsDead;

        private void Awake()
        {
            _brain = GetComponent<CritterBrain>();
            _mover = GetComponent<CritterMover>();

            if (OneShotAudio == null) OneShotAudio = MakeSource();
            if (_brain != null)
            {
                if (EatAudio == null) EatAudio = MakeSource();
                if (RunAudio == null) RunAudio = MakeSource();
            }
        }

        private GameObject _audioHolder;

        // made on a child of their own, so the Sound Range only touches these and not the critter's other sources (like its item sounds)
        private AudioSource MakeSource()
        {
            if (_audioHolder == null)
            {
                _audioHolder = new GameObject("Critter Audio");
                _audioHolder.transform.SetParent(transform, false);
                // shares this component's Range, so changing it during play takes effect on the next sound
                _audioHolder.AddComponent<SoundRange>().Range = Range;
            }

            AudioSource source = _audioHolder.AddComponent<AudioSource>();
            source.playOnAwake = false;
            Range.ApplyTo(source);
            return source;
        }

        private void OnEnable()
        {
            if (_brain != null) _brain.OnPooped += HandlePooped;
            _lastPosition = transform.position;
            _speed = 0.0f;
            PickIdleTime();
        }

        private void OnDisable()
        {
            if (_brain != null) _brain.OnPooped -= HandlePooped;
            SoundManager.StopLoop(EatAudio);
            SoundManager.StopLoop(RunAudio);
        }

        private void Start()
        {
            SoundManager.Route(OneShotAudio, SoundGroup.Items);
            SoundManager.Route(EatAudio, SoundGroup.Items);
            SoundManager.Route(RunAudio, SoundGroup.Items);

            if (Time.timeSinceLevelLoad >= QuietAtStart) SoundManager.Play(OneShotAudio, SpawnSound, this, "Spawn Sound");
        }

        private void HandlePooped()
        {
            SoundManager.Play(OneShotAudio, PoopSound, this, "Poop Sound");
        }

        private void PickIdleTime()
        {
            _idleTimer = Random.Range(Mathf.Min(IdleIntervalMin, IdleIntervalMax), Mathf.Max(IdleIntervalMin, IdleIntervalMax));
        }

        // movement happens in FixedUpdate, so it's measured there too (Update would see steps of zero between them)
        private void FixedUpdate()
        {
            Vector3 moved = transform.position - _lastPosition;
            _lastPosition = transform.position;
            moved.y = 0.0f;

            float measured = moved.magnitude / Time.fixedDeltaTime;
            _speed = Mathf.Lerp(_speed, measured, 1.0f - Mathf.Exp(-8.0f * Time.fixedDeltaTime));
        }

        private void Update()
        {
            if (!Alive)
            {
                SoundManager.StopLoop(EatAudio);
                SoundManager.StopLoop(RunAudio);
                return;
            }

            _idleTimer -= Time.deltaTime;
            if (_idleTimer <= 0.0f)
            {
                SoundManager.Play(OneShotAudio, IdleSound, this, "Idle Sound");
                PickIdleTime();
            }

            if (_brain.IsEating) _lastEating = Time.time;
            bool eating = Time.time - _lastEating <= EatHoldTime;
            if (eating) SoundManager.StartLoop(EatAudio, EatLoop, this, "Eat Loop");
            else SoundManager.StopLoop(EatAudio);

            // only while it's walking or running by itself, not while carried or flying through the air
            bool running = !eating && _speed > MoveThreshold && (_mover == null || _mover.CanAct);
            if (running) SoundManager.StartLoop(RunAudio, RunLoop, this, "Run Loop");
            else SoundManager.StopLoop(RunAudio);
        }
    }
}
