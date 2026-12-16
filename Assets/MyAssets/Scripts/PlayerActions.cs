using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

namespace StarterAssets
{
    /// <summary>
    /// Reads the pee and poop inputs from StarterAssetsInputs and carries out the actions.
    /// Pee: can start with the button once PeeNeed is above PeeStartThreshold, then runs for as long as the button is held
    ///      (until PeeNeed is 0). At 100 PeeNeed it starts on its own and keeps going until the button is pressed again.
    /// Poop: once PoopNeed reaches PoopManualThreshold, hold the key to strain and let go to push one out. More can follow
    ///      while there is a PoopNeedReduction's worth left. At 100 PoopNeed for too long it all comes out on its own.
    /// Sickness event: at full Sickness the player either poops out some Hunger (double the poops) or vomits out some Thirst,
    ///      whichever they have more of, as long as it's at least Sickness Event Min Fuel. With not enough of either, they
    ///      vomit blood and lose health. Both are inspiring.
    /// </summary>
    [RequireComponent(typeof(StarterAssetsInputs))]
    [RequireComponent(typeof(PlayerStats))]
    public class PlayerActions : MonoBehaviour
    {
        [Header("Pee")]
        [Tooltip("Particle system that plays while peeing. Parent it to the player at the spot the pee should come from")]
        public ParticleSystem PeeParticles;
        [Tooltip("Optional. Other particles thrown along with the stream, like loose drips (children of Pee Particles play and stop with it). " +
                 "They get the same speed, spread a little either side by Pee Extra Speed Spread")]
        public ParticleSystem[] PeeExtraParticles = new ParticleSystem[0];
        [Tooltip("How much the extra particles' speed varies either side of the stream's, as a fraction. 0.05 is 5% slower to 5% faster")]
        [Range(0.0f, 0.5f)] public float PeeExtraSpeedSpread = 0.05f;
        [Tooltip("Copies of the pee stream made when the game starts. Peeing again while the last stream is still falling uses a " +
                 "free copy, so a ribbon stream doesn't join the new pee onto the old. 2 is enough unless the pee button gets tapped very fast")]
        [Range(1, 4)] public int PeeStreamCopies = 2;
        [Tooltip("How much PeeNeed is used up per second while peeing")]
        public float PeeDrainPerSecond = 20.0f;
        [Tooltip("The pee button only starts peeing when PeeNeed is above this. Once started, it can continue until PeeNeed is 0")]
        [Range(0.0f, 100.0f)] public float PeeStartThreshold = 50.0f;
        [Tooltip("Particle start speed based on PeeNeed. X axis is PeeNeed from 0 (empty) to 1 (full), Y axis is the particle speed")]
        public AnimationCurve PeeSpeedCurve = AnimationCurve.Linear(0.0f, 0.0f, 1.0f, 8.0f);
        [Tooltip("The position the pee is aimed at. Parent this to the Cinemachine camera target, a few meters in front of it, so it moves up and down as the player looks")]
        public Transform PeeAimTarget;
        [Tooltip("The furthest the stream can wander from where it's aimed, in degrees. It drifts smoothly and randomly, so it never " +
                 "hits the exact same spot for long; most of the time it's within about half of this. 0 turns it off")]
        [Range(0.0f, 30.0f)] public float PeeWobbleAngle = 4.0f;
        [Tooltip("How quickly the wobble drifts. Higher is twitchier, lower is a slow sway")]
        [Min(0.0f)] public float PeeWobbleSpeed = 0.7f;

        [Header("Peeing On Yourself")]
        [Tooltip("Where the pee has to come down to count as landing on the player. The main camera if left empty")]
        public Transform PeeHead;
        [Tooltip("How close the pee has to come to the head sideways, in metres, anywhere from head height up")]
        [Min(0.01f)] public float PeeHeadRadius = 0.3f;
        [Tooltip("Sickness gained per second while pee is landing on the player's head (or going straight up over it, to rain back down)")]
        [Min(0.0f)] public float PeeOnSelfSicknessPerSecond = 25.0f;
        [Tooltip("Motivation gained for every point of Sickness from peeing on yourself. 0.1 is a third of what eating poop gives in Inspiration (30 for 100)")]
        [Min(0.0f)] public float PeeOnSelfMotivationPerSickness = 0.1f;
        [Tooltip("Thirst restored by peeing a whole full bar onto yourself. Less for less pee. 0 turns it off")]
        [Min(0.0f)] public float PeeOnSelfThirstPerFullBar = 10.0f;
        [Tooltip("Seconds it still counts after the last drop hits the head, so a patchy stream doesn't flicker on and off")]
        [Min(0.0f)] public float PeeOnSelfLinger = 0.25f;

        /// <summary>True while pee is coming down on the player's head.</summary>
        public bool IsPeeingOnSelf => _peeOnHeadTimer > 0.0f;
        private float _peeOnHeadTimer;
        private ParticleSystem.Particle[] _peeParticleBuffer = new ParticleSystem.Particle[0];

        [Header("Sickness Event")]
        [Tooltip("When Sickness reaches this the player has a sickness event they can't stop. Whichever of Hunger and Thirst " +
                 "is higher comes out: Hunger as a sick poop, Thirst as vomit. With not enough of either, they vomit blood instead")]
        [FormerlySerializedAs("VomitSicknessThreshold")]
        [Range(0.0f, 100.0f)] public float SicknessEventThreshold = 100.0f;
        [Tooltip("Hunger needed to poop it out, and Thirst needed to vomit it out, in a sickness event. Only the higher one has to be this high")]
        [FormerlySerializedAs("VomitMinFuel")]
        [Range(0.0f, 100.0f)] public float SicknessEventMinFuel = 25.0f;
        [Tooltip("Most Hunger (for a sick poop) or Thirst (for vomit) one sickness event takes. Less if there's less than this left")]
        [Min(0.0f)] public float SicknessEventFuelLoss = 50.0f;
        [Tooltip("Inspiration gained from a sickness event (a sick poop or vomit), with a popup")]
        public float SicknessEventInspiration = 25.0f;
        [Tooltip("Inspiration gained from vomiting blood, with a popup. Given instead of Sickness Event Inspiration")]
        public float BloodVomitInspiration = 100.0f;
        [Tooltip("Motivation lost from a sickness event (a sick poop or vomit), with a popup")]
        public float SicknessEventMotivationLoss = 10.0f;
        [Tooltip("Motivation lost from vomiting blood, with a popup. Taken instead of Sickness Event Motivation Loss")]
        public float BloodVomitMotivationLoss = 25.0f;
        [Tooltip("Sickness removed instantly when a sickness event starts, blood vomit included. 50 takes a full 100 down to 50")]
        [FormerlySerializedAs("VomitSicknessReduction")]
        public float SicknessEventSicknessReduction = 50.0f;

        [Header("Sick Vomit (expels Thirst)")]
        [Tooltip("Particle system that plays while vomiting. Aimed at the Pee Aim Target, like the pee")]
        public ParticleSystem VomitParticles;
        [Tooltip("Thirst used up per second while vomiting. The vomit lasts until Thirst is 0")]
        public float VomitThirstDrainPerSecond = 10.0f;

        [Header("Sick Poop (expels Hunger)")]
        [Tooltip("How fast a sick poop empties the poop meter and then Hunger, per second. It lasts until both are 0")]
        [FormerlySerializedAs("VomitHungerDrainPerSecond")]
        public float SickPoopDrainPerSecond = 10.0f;
        [Tooltip("Poops spawned for every Poop Need Reduction worth that comes out. A normal poop is 1, so 2 is double")]
        [Min(1)] public int SickPoopMultiplier = 2;
        [Tooltip("Impulse that launches each sick poop backwards out of the player. 0 just drops them like a normal poop")]
        [Min(0.0f)] public float SickPoopLaunchImpulse = 3.0f;
        [Tooltip("How much the launch points upwards. 0 is straight back, 1 is a 45 degree arc")]
        [Min(0.0f)] public float SickPoopLaunchUp = 0.4f;
        [Tooltip("Random sideways and up/down scatter on each launch, so the poops don't all land in one spot")]
        [Range(0.0f, 1.0f)] public float SickPoopLaunchSpread = 0.25f;

        [Header("Blood Vomit")]
        [Tooltip("Particle system for the blood vomit. Used when Sickness is full but there is not enough Hunger or Thirst to vomit normally. Aimed at the Pee Aim Target")]
        public ParticleSystem BloodVomitParticles;
        [Tooltip("Health lost each time the player vomits blood")]
        public float BloodVomitHealthLoss = 25.0f;
        [Tooltip("Seconds the blood vomit lasts")]
        public float BloodVomitDuration = 2.0f;

        [Header("Poop")]
        [Tooltip("The game object that gets spawned when pooping")]
        public GameObject PoopPrefab;
        [Tooltip("Where the poop spawns from. Usually an empty child object placed behind the player")]
        public Transform PoopSpawnPoint;
        [Tooltip("The poop button only works when PoopNeed is at or above this")]
        [Range(0.0f, 100.0f)] public float PoopManualThreshold = 75.0f;
        [Tooltip("PoopNeed used up by each poop. One poop is spawned for each full amount that fits in PoopNeed, so 75 PoopNeed makes 3 poops")]
        public float PoopNeedReduction = 22.0f;
        [Tooltip("Seconds between each poop when there is more than one, so they don't spawn inside each other")]
        public float PoopSpawnInterval = 0.15f;
        [Tooltip("Time in seconds after pooping before another poop session can start")]
        public float PoopCooldown = 0.5f;
        [Tooltip("Seconds the player can hold it once PoopNeed is full, before they are forced to poop. The countdown resets if PoopNeed drops below full")]
        public float PoopForcedDelay = 10.0f;

        [Header("Straining (holding the poop key)")]
        [Tooltip("How far the screen vibrates while straining, in meters. 0 turns it off")]
        [Min(0.0f)] public float StrainShakeForce = 0.012f;
        [Tooltip("Degrees the field of view narrows while straining. Negative widens it")]
        public float StrainFovChange = 10.0f;
        [Tooltip("Walking speed while straining, as a share of normal. No sprinting below 1")]
        [Range(0.0f, 1.0f)] public float StrainSpeedMultiplier = 0.4f;
        [Tooltip("Seconds to ease into and out of the strain")]
        [Min(0.01f)] public float StrainEaseTime = 0.25f;

        [Header("Poop Shake")]
        [Tooltip("Sends the camera shake. Its Impulse Definition is set up for you from the settings below. " +
                 "The player camera needs a Cinemachine Impulse Listener to feel it. Added for you if left empty")]
        public CinemachineImpulseSource PoopShake;
        [Tooltip("How far the screen moves in the vibration for each normal poop, in meters. 0 turns it off")]
        [Min(0.0f)] public float PoopShakeForce = 0.04f;
        [Tooltip("How far the screen moves in the vibration for each burst of a sick poop, in meters. 0 turns it off")]
        [Min(0.0f)] public float SickPoopShakeForce = 0.08f;
        [Tooltip("Seconds the vibration lasts. It fades out over this time")]
        [Min(0.01f)] public float ShakeDuration = 0.4f;
        [Tooltip("Back-and-forth shakes per second. Higher buzzes, lower wobbles")]
        [Min(1.0f)] public float ShakeFrequency = 20.0f;

        [Header("Sounds")]
        [Tooltip("Plays the pee loop. Put it on the pee particle object")]
        public AudioSource PeeAudio;
        [Tooltip("Plays the vomit loop and the blood vomit. Put it on the vomit particle object")]
        public AudioSource VomitAudio;
        [Tooltip("Plays the poop sounds. Put it on the Poop Spawn Point")]
        public AudioSource PoopAudio;
        [Tooltip("Plays body sounds like the start of a sickness event. Put it on the player")]
        public AudioSource BodyAudio;
        [Tooltip("Loops while peeing")]
        public SoundEvent PeeLoop = new SoundEvent();
        [Tooltip("Plays once for every poop that comes out, normal or sick")]
        public SoundEvent PoopSpawned = new SoundEvent();
        [Tooltip("Plays once when the poop key goes down and the straining starts")]
        public SoundEvent PoopPrepare = new SoundEvent();
        [Tooltip("Plays once when a sickness event starts, before the vomiting and pooping (a groan, a stomach gurgle)")]
        public SoundEvent SicknessEventStart = new SoundEvent();
        [Tooltip("Loops while vomiting, blood vomit included")]
        public SoundEvent VomitLoop = new SoundEvent();

        /// <summary>Seconds left before a forced poop while PoopNeed is full, or -1 when there is no countdown running.</summary>
        public float PoopForcedCountdown => _poopFullTimer > 0.0f || _stats.PoopNeed >= _stats.PoopCapacity
            ? Mathf.Max(0.0f, PoopForcedDelay - _poopFullTimer)
            : -1.0f;

        /// <summary>True during either kind of vomit. PlayerInteraction uses it to keep the player's hands out of action.</summary>
        public bool IsVomiting => _isVomiting || _isBloodVomiting;

        /// <summary>True during the uncontrolled poop of a sickness event.</summary>
        public bool IsSickPooping => _isSickPooping;

        /// <summary>True during any part of a sickness event: vomit, blood vomit or sick poop. Gets the player off the computer.</summary>
        public bool IsInSicknessEvent => IsVomiting || _isSickPooping;

        private StarterAssetsInputs _input;
        private PlayerStats _stats;
        private PassOut _passOut;

        // pee
        private bool _isPeeing;
        private bool _isAutoPeeing;
        private bool _autoPeeSuppressed;
        private bool _peeWasHeld;

        // vomit
        private bool _isVomiting;
        private bool _isBloodVomiting;
        private float _bloodVomitTimer;
        private float _vomitLeft;   // Thirst this vomit still has to bring up

        // poop
        private bool _isPooping;
        private bool _isSickPooping;
        private float _poopCooldownTimer;
        private float _poopFullTimer;
        private bool _poopSession;       // one has been pushed out, so more can follow below the threshold
        private bool _isStraining;
        private float _strain;           // 0 to 1, how far into the strain the view and speed are
        private float _strainShakeTimer;
        private FirstPersonController _controller;
        private PlayerInput _playerInput;

        private void Awake()
        {
            _input = GetComponent<StarterAssetsInputs>();
            _stats = GetComponent<PlayerStats>();
            _passOut = GetComponent<PassOut>();
            _controller = GetComponent<FirstPersonController>();
            _playerInput = GetComponent<PlayerInput>();
        }

        private void Start()
        {
            if (PeeParticles == null) Debug.LogWarning("PlayerActions: no Pee Particles assigned.", this);
            if (PeeAimTarget == null) Debug.LogWarning("PlayerActions: no Pee Aim Target assigned, the pee won't be aimed.", this);
            if (PoopPrefab == null) Debug.LogWarning("PlayerActions: no Poop Prefab assigned.", this);
            if (PoopSpawnPoint == null) Debug.LogWarning("PlayerActions: no Poop Spawn Point assigned.", this);

            if (PeeAudio == null) Debug.LogError("PlayerActions: no Pee Audio assigned, so the pee loop can't play.", this);
            if (VomitAudio == null) Debug.LogError("PlayerActions: no Vomit Audio assigned, so vomit sounds can't play.", this);
            if (PoopAudio == null) Debug.LogError("PlayerActions: no Poop Audio assigned, so poop sounds play from the pool instead.", this);
            if (BodyAudio == null) Debug.LogError("PlayerActions: no Body Audio assigned, so body sounds play from the pool instead.", this);
            SoundManager.Route(PeeAudio, SoundGroup.Player);
            SoundManager.Route(VomitAudio, SoundGroup.Player);
            SoundManager.Route(PoopAudio, SoundGroup.Player);
            SoundManager.Route(BodyAudio, SoundGroup.Player);

            // make sure the particles start off
            MakePeeStreams();
            foreach (PeeStream stream in _peeStreams) stream.Particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            if (VomitParticles == null)
            {
                Debug.LogWarning("PlayerActions: no Vomit Particles assigned.", this);
            }
            else
            {
                VomitParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            if (BloodVomitParticles == null)
            {
                Debug.LogWarning("PlayerActions: no Blood Vomit Particles assigned.", this);
            }
            else
            {
                BloodVomitParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void Update()
        {
            // passed out: nothing happens until they wake up
            if (_passOut != null && _passOut.IsOut) return;

#if UNITY_EDITOR
            HandleCheatKeys();
#endif
            HandlePee();
            HandlePoop();
            HandleVomit();
            UpdateStrainEffects();
        }

        /// <summary>Stops any pee, poop, vomit or blood vomit straight away. Used when the player passes out.</summary>
        public void StopEverything()
        {
            SetPeeing(false);
            _autoPeeSuppressed = false;

            // the particles and loops are stopped whether or not they seem to be running, so nothing can be left going
            _isVomiting = false;
            _isBloodVomiting = false;
            foreach (PeeStream stream in _peeStreams) stream.Particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (VomitParticles != null) VomitParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (BloodVomitParticles != null) BloodVomitParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            SoundManager.StopLoop(PeeAudio);
            SoundManager.StopLoop(VomitAudio);

            // the poop routines
            StopAllCoroutines();
            _isPooping = false;
            _isSickPooping = false;
            _poopCooldownTimer = 0.0f;
            _poopFullTimer = 0.0f;
            _poopSession = false;
            StopStraining();
            _strain = 0.0f;
            ApplyStrain();
        }

        // -------------------------------------
        // Editor cheat keys. None of this is in a build

        // true while the M cheat key is held: pees however empty they are, without using any up
        private bool _cheatPee;

#if UNITY_EDITOR
        // P vomit, L vomit blood, M (hold) pee, O poop
        private void HandleCheatKeys()
        {
            _cheatPee = false;

            // not while paused, or while the keys are being typed into something
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || Time.timeScale == 0.0f || ComputerTextField.KeyboardCaptured || LetterWriter.IsOpen) return;

            _cheatPee = keyboard.mKey.isPressed;

            if (keyboard.oKey.wasPressedThisFrame)
            {
                Shake(PoopShakeForce);
                SpawnPoopPrefab();
            }

            if (IsVomiting) return;

            if (keyboard.pKey.wasPressedThisFrame)
            {
                // the vomit comes out of Thirst and stops when that runs out, so make sure there's enough for a full one
                _stats.Thirst = Mathf.Max(_stats.Thirst, SicknessEventFuelLoss);
                SoundManager.Play(BodyAudio, SicknessEventStart, this, "Sickness Event Start");
                _stats.AddSickness(-SicknessEventSicknessReduction);
                ChangeInspirationAndMotivation(SicknessEventInspiration, -SicknessEventMotivationLoss);
                StartVomit();
            }
            else if (keyboard.lKey.wasPressedThisFrame)
            {
                // the same as the real thing, health loss included
                SoundManager.Play(BodyAudio, SicknessEventStart, this, "Sickness Event Start");
                StartBloodVomit();
            }
        }
#endif

        // -------------------------------------
        // Vomit

        private void HandleVomit()
        {
            // there's no input to stop any part of a sickness event. it has to finish before another can start
            if (_isBloodVomiting)
            {
                UpdateBloodVomit();
                return;
            }

            if (_isVomiting) UpdateVomit();

            // still part of an event (or a normal poop that only takes a moment)
            if (_isVomiting || _isPooping) return;

            if (_stats.Sickness >= SicknessEventThreshold && _stats.Sickness > 0.0f) StartSicknessEvent();
        }

        private void StartSicknessEvent()
        {
            // only one comes out: hunger as poop or thirst as vomit, whichever there's more of, if there's enough of it
            PlaytestLog.Snapshot beforeSick = PlaytestLog.Now();
            bool poop = _stats.Hunger > _stats.Thirst;
            float fuel = poop ? _stats.Hunger : _stats.Thirst;
            bool enough = fuel >= SicknessEventMinFuel && fuel > 0.0f;
            PlaytestLog.SicknessEvent(!enough ? "threw up blood (nothing to bring up)" : poop ? "sick poop" : "vomit", beforeSick);

            SoundManager.Play(BodyAudio, SicknessEventStart, this, "Sickness Event Start");

            if (!enough)
            {
                StartBloodVomit();
                return;
            }

            _stats.AddSickness(-SicknessEventSicknessReduction);
            ChangeInspirationAndMotivation(SicknessEventInspiration, -SicknessEventMotivationLoss);

            if (poop)
            {
                StartCoroutine(SickPoopRoutine(SicknessEventFuelLoss));
                return;
            }

            StartVomit();
        }

        private void StartVomit()
        {
            _isVomiting = true;
            _vomitLeft = SicknessEventFuelLoss;
            if (VomitParticles != null) VomitParticles.Play();
            SoundManager.StartLoop(VomitAudio, VomitLoop, this, "Vomit Loop");
        }

        // getting sick is inspiring, but demotivating. both changes pop up, but only the bigger one plays its sound,
        // so the two don't play over each other
        private void ChangeInspirationAndMotivation(float inspiration, float motivation)
        {
            float inspirationBefore = _stats.Inspiration, motivationBefore = _stats.Motivation;
            _stats.AddInspiration(inspiration);
            _stats.AddMotivation(motivation);

            float inspirationChange = _stats.Inspiration - inspirationBefore;
            float motivationChange = _stats.Motivation - motivationBefore;
            bool inspirationLouder = Mathf.Abs(inspirationChange) >= Mathf.Abs(motivationChange);
            StatChangePopup.Show(StatType.Inspiration, inspirationChange, true, !inspirationLouder);
            StatChangePopup.Show(StatType.Motivation, motivationChange, true, inspirationLouder);
        }

        private void UpdateVomit()
        {
            AimAtTarget(VomitParticles);

            // the vomit expels thirst, and lasts until Sickness Event Fuel Loss has come out, or there's none left
            float amount = Mathf.Min(VomitThirstDrainPerSecond * Time.deltaTime, _vomitLeft);
            _stats.AddThirst(-amount);
            _vomitLeft -= amount;

            if (_stats.Thirst <= 0.0f || _vomitLeft <= 0.0f || VomitThirstDrainPerSecond <= 0.0f)
            {
                _stats.Thirst = Mathf.Max(0.0f, _stats.Thirst);
                _isVomiting = false;
                if (VomitParticles != null) VomitParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                SoundManager.StopLoop(VomitAudio);
            }
        }

        private void StartBloodVomit()
        {
            _isBloodVomiting = true;
            _bloodVomitTimer = Mathf.Max(0.01f, BloodVomitDuration);

            if (BloodVomitParticles != null) BloodVomitParticles.Play();
            SoundManager.StartLoop(VomitAudio, VomitLoop, this, "Vomit Loop");

            // it hurts, but it does clear the sickness just like a normal sickness event.
            // the health goes last: if it knocks the player out, passing out stops everything started above
            _stats.AddSickness(-SicknessEventSicknessReduction);
            ChangeInspirationAndMotivation(BloodVomitInspiration, -BloodVomitMotivationLoss);
            _stats.AddHealth(-BloodVomitHealthLoss);
        }

        private void UpdateBloodVomit()
        {
            AimAtTarget(BloodVomitParticles);

            _bloodVomitTimer -= Time.deltaTime;

            if (_bloodVomitTimer <= 0.0f)
            {
                _isBloodVomiting = false;
                if (BloodVomitParticles != null) BloodVomitParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                SoundManager.StopLoop(VomitAudio);
            }
        }

        private void AimAtTarget(ParticleSystem particles)
        {
            if (particles == null || PeeAimTarget == null) return;

            Vector3 aimDirection = PeeAimTarget.position - particles.transform.position;

            if (aimDirection.sqrMagnitude > 0.0001f)
            {
                particles.transform.rotation = Quaternion.LookRotation(aimDirection);
            }
        }

        // -------------------------------------
        // Pee

        private void HandlePee()
        {
            // only react to the frame the button goes down for starting, and for stopping an automatic pee
            // the pee key is ignored while typing on the computer
            bool peeHeld = (_input.pee && !ComputerTextField.KeyboardCaptured) || _cheatPee;
            bool pressedThisFrame = peeHeld && !_peeWasHeld;
            _peeWasHeld = peeHeld;

            float need = _stats.PeeNeed;

            // after the player cancels an automatic pee at 100, don't restart it until PeeNeed has dropped below 100 and filled up again
            if (need < _stats.PeeCapacity) _autoPeeSuppressed = false;

            if (_isPeeing)
            {
                if (_isAutoPeeing)
                {
                    // an automatic pee only stops when the button is pressed again
                    if (pressedThisFrame)
                    {
                        _autoPeeSuppressed = need >= _stats.PeeCapacity;
                        SetPeeing(false);
                    }
                }
                else if (!peeHeld)
                {
                    // a manual pee runs for as long as the button is held
                    SetPeeing(false);
                }
            }
            else if (pressedThisFrame && (need > PeeStartThreshold || GameMaster.CheatInfinitePee || _cheatPee))
            {
                SetPeeing(true);
            }
            else if (need >= _stats.PeeCapacity && !_autoPeeSuppressed)
            {
                SetPeeing(true, true);
            }

            UpdatePeeOnSelf();

            if (_isPeeing)
            {
                UpdatePeeParticles();

                // the Infinite Pee cheat never runs dry
                if (!GameMaster.CheatInfinitePee && !_cheatPee)
                {
                    _stats.AddPeeNeed(-PeeDrainPerSecond * Time.deltaTime);

                    // nothing left to pee out
                    if (_stats.PeeNeed <= 0.0f) SetPeeing(false);
                }
            }
        }

        // peeing straight up comes back down on the player, which makes them sick fast. the pee can't actually hit the player's
        // own collider, so it's judged by how steeply it's aimed
        private void UpdatePeeOnSelf()
        {
            if (PeeHead == null && Camera.main != null) PeeHead = Camera.main.transform;

            if (PeeHead != null && PeeLandsOnHead(PeeHead.position)) _peeOnHeadTimer = Mathf.Max(PeeOnSelfLinger, 0.0001f);
            else _peeOnHeadTimer -= Time.deltaTime;

            if (!IsPeeingOnSelf) return;

            float sickness = PeeOnSelfSicknessPerSecond * Time.deltaTime;
            _stats.AddSickness(sickness);
            _stats.AddMotivation(sickness * PeeOnSelfMotivationPerSickness);
            // by the time spent under it, at the rate the stream empties the bar
            _stats.AddThirst(PeeDrainPerSecond * Time.deltaTime * PeeOnSelfThirstPerFullBar / PlayerStats.MaxValue);
        }

        // the pee passes straight through the player (it doesn't collide with them), so any drop at or above the head and
        // within reach of it sideways counts as landing on it. every stream is checked, since pee from one that's just
        // stopped can still be coming down
        private bool PeeLandsOnHead(Vector3 head)
        {
            float reach = PeeHeadRadius * PeeHeadRadius;

            foreach (PeeStream stream in _peeStreams)
            {
                ParticleSystem particles = stream.Particles;
                int count = particles.particleCount;
                if (count == 0) continue;

                if (_peeParticleBuffer.Length < count) _peeParticleBuffer = new ParticleSystem.Particle[particles.main.maxParticles];
                count = particles.GetParticles(_peeParticleBuffer);

                for (int i = 0; i < count; i++)
                {
                    // right over the head counts too: going up, it hits the ceiling and rains straight back down
                    Vector3 offset = _peeParticleBuffer[i].position - head;
                    bool overHead = offset.x * offset.x + offset.z * offset.z <= reach && offset.y >= -PeeHeadRadius;
                    if (overHead) return true;
                }
            }

            return false;
        }

        // -------------------------------------
        // Pee streams

        // one copy of the pee particles, with its own copies of the extra particles
        private class PeeStream
        {
            public ParticleSystem Particles;
            public ParticleSystem[] Extras;
        }

        private readonly List<PeeStream> _peeStreams = new List<PeeStream>();
        private int _activePeeStream;

        private PeeStream ActivePee => _peeStreams.Count > 0 ? _peeStreams[_activePeeStream] : null;

        private void MakePeeStreams()
        {
            _peeStreams.Clear();
            if (PeeParticles == null) return;

            _peeStreams.Add(new PeeStream { Particles = PeeParticles, Extras = PeeExtraParticles });

            for (int i = 1; i < PeeStreamCopies; i++)
            {
                GameObject copy = Instantiate(PeeParticles.gameObject, PeeParticles.transform.parent);
                copy.name = PeeParticles.name + " (copy " + i + ")";
                copy.transform.SetLocalPositionAndRotation(PeeParticles.transform.localPosition, PeeParticles.transform.localRotation);

                // the pee loop plays on the first stream's AudioSource, so the copies' own are left quiet
                foreach (AudioSource unused in copy.GetComponents<AudioSource>()) unused.enabled = false;

                // the hit loop's sound was moved out of the original when the game started, so the copy came without one
                // and would be sharing (and switching off) the original's. it gets its own
                SurfaceHitLoop originalLoop = PeeParticles.GetComponent<SurfaceHitLoop>();
                SurfaceHitLoop copyLoop = copy.GetComponent<SurfaceHitLoop>();
                if (originalLoop != null && copyLoop != null && originalLoop.HitAudio != null && copyLoop.HitAudio == originalLoop.HitAudio)
                {
                    GameObject hitAudio = Instantiate(originalLoop.HitAudio.gameObject, originalLoop.HitAudio.transform.position, Quaternion.identity);
                    hitAudio.name = originalLoop.HitAudio.name + " (copy " + i + ")";
                    copyLoop.HitAudio = hitAudio.GetComponent<AudioSource>();
                }

                ParticleSystem[] extras = new ParticleSystem[PeeExtraParticles.Length];
                for (int e = 0; e < extras.Length; e++) extras[e] = FindCopy(PeeExtraParticles[e], PeeParticles.transform, copy.transform);
                _peeStreams.Add(new PeeStream { Particles = copy.GetComponent<ParticleSystem>(), Extras = extras });
            }

            _activePeeStream = 0;
        }

        // the object in the copy that sits where original sits under source
        private static ParticleSystem FindCopy(ParticleSystem original, Transform source, Transform copy)
        {
            if (original == null) return null;
            if (original.transform == source) return copy.GetComponent<ParticleSystem>();
            if (!original.transform.IsChildOf(source)) return original;

            string path = original.name;
            for (Transform t = original.transform.parent; t != source; t = t.parent) path = t.name + "/" + path;
            Transform found = copy.Find(path);
            return found != null ? found.GetComponent<ParticleSystem>() : null;
        }

        // starting again while the last stream is still falling: switch to a stream that's finished, or the emptiest one
        private void PickFreePeeStream()
        {
            if (_peeStreams.Count < 2 || ActivePee.Particles.particleCount == 0) return;

            int best = _activePeeStream;
            for (int i = 0; i < _peeStreams.Count; i++)
            {
                if (_peeStreams[i].Particles.particleCount < _peeStreams[best].Particles.particleCount) best = i;
            }

            if (best == _activePeeStream) best = (_activePeeStream + 1) % _peeStreams.Count;
            _activePeeStream = best;
            ActivePee.Particles.Clear(true);
        }

        private void UpdatePeeParticles()
        {
            PeeStream stream = ActivePee;
            if (stream == null) return;
            ParticleSystem particles = stream.Particles;

            // strength: read the particle speed off the curve, using PeeNeed as a 0-1 value
            float peeNeed01 = GameMaster.CheatInfinitePee || _cheatPee ? 1.0f : _stats.PeeNeed / PlayerStats.MaxValue;
            ParticleSystem.MainModule main = particles.main;
            float speed = PeeSpeedCurve.Evaluate(peeNeed01);
            main.startSpeed = speed;

            foreach (ParticleSystem extra in stream.Extras)
            {
                if (extra == null) continue;
                ParticleSystem.MainModule extraMain = extra.main;
                extraMain.startSpeed = new ParticleSystem.MinMaxCurve(speed * (1.0f - PeeExtraSpeedSpread), speed * (1.0f + PeeExtraSpeedSpread));
            }

            // aim: point the particle system (its forward / Z axis) at the aim target
            if (PeeAimTarget != null)
            {
                Vector3 aimDirection = PeeAimTarget.position - particles.transform.position;

                if (aimDirection.sqrMagnitude > 0.0001f)
                {
                    particles.transform.rotation = Quaternion.LookRotation(aimDirection) * PeeWobble();
                }
            }
        }

        // a slow, smooth, random sway off the aim, side to side and up and down separately so it wanders in a loose loop
        private Quaternion PeeWobble()
        {
            if (PeeWobbleAngle <= 0.0f) return Quaternion.identity;

            float t = Time.time * PeeWobbleSpeed;
            float side = (Mathf.PerlinNoise(t, 17.3f) * 2.0f - 1.0f) * PeeWobbleAngle;
            float up = (Mathf.PerlinNoise(t, 91.7f) * 2.0f - 1.0f) * PeeWobbleAngle;
            return Quaternion.Euler(up, side, 0.0f);
        }

        private void SetPeeing(bool peeing, bool automatic = false)
        {
            _isAutoPeeing = peeing && automatic;

            // only start or stop the particles when the state changes
            if (peeing == _isPeeing) return;
            _isPeeing = peeing;
            if (peeing) PlaytestLog.Count(automatic ? "Accident: wet themselves" : "Peed");

            if (peeing) SoundManager.StartLoop(PeeAudio, PeeLoop, this, "Pee Loop");
            else SoundManager.StopLoop(PeeAudio);

            if (ActivePee == null) return;

            if (peeing)
            {
                PickFreePeeStream();
                UpdatePeeParticles();   // aimed and at the right speed before the first drop leaves
                ActivePee.Particles.Play();
            }
            else
            {
                // stop emitting but let the existing particles finish falling
                ActivePee.Particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        // -------------------------------------
        // Poop

        /// <summary>
        /// True when a press of the poop key will do something. It takes Poop Manual Threshold to get going, then more can be
        /// pushed out one press at a time while there's a whole poop's worth left.
        /// </summary>
        public bool CanPoop => GameMaster.CheatInfinitePoop || _stats.PoopNeed >= PoopManualThreshold ||
                               (_poopSession && _stats.PoopNeed >= PoopNeedReduction);

        private void HandlePoop()
        {
            if (_poopCooldownTimer > 0.0f)
            {
                _poopCooldownTimer -= Time.deltaTime;
            }

            if (_stats.PoopNeed < PoopNeedReduction) _poopSession = false;

            // count down while PoopNeed is full. dropping below full lets the player off the hook
            if (_stats.PoopNeed >= _stats.PoopCapacity)
            {
                _poopFullTimer += Time.deltaTime;
            }
            else
            {
                _poopFullTimer = 0.0f;
            }

            HandleStrain();

            if (_isPooping || _poopCooldownTimer > 0.0f) return;

            // holding it too long: it all comes out on its own. only while full, so a delay of 0 (poop the moment it
            // fills) doesn't fire when it isn't
            if (_stats.PoopNeed >= _stats.PoopCapacity && _poopFullTimer >= PoopForcedDelay)
            {
                StopStraining();
                _poopSession = false;
                PlaytestLog.Count("Accident: couldn't hold their poop");
                StartCoroutine(PoopRoutine());
            }
        }

        // holding the poop key strains: the screen vibrates, the view narrows and the player slows down. letting go poops.
        // the action is read directly, because the input messages only report the press of a button and not its release
        private void HandleStrain()
        {
            InputAction action = _playerInput != null && _playerInput.inputIsActive ? _playerInput.actions["Poop"] : null;

            // pausing, typing, leaving the window or getting sick calls it off, and nothing comes out
            if (action == null || Time.timeScale == 0.0f || !Application.isFocused && !Application.isEditor ||
                ComputerTextField.KeyboardCaptured || LetterWriter.IsOpen || IsInSicknessEvent)
            {
                StopStraining();
                return;
            }

            if (!_isStraining)
            {
                if (!action.WasPressedThisFrame() || _isPooping || _poopCooldownTimer > 0.0f || !CanPoop) return;

                _isStraining = true;
                _strainShakeTimer = 0.0f;
                SoundManager.Play(PoopAudio, PoopPrepare, this, "Poop Prepare");
            }

            if (action.IsPressed())
            {
                _strainShakeTimer -= Time.deltaTime;
                if (_strainShakeTimer <= 0.0f)
                {
                    // each shake fades out, so the next one starts before it's gone
                    Shake(StrainShakeForce);
                    _strainShakeTimer = Mathf.Max(0.05f, ShakeDuration * 0.5f);
                }
                return;
            }

            StopStraining();
            if (CanPoop) PushOutPoop();
        }

        private void StopStraining() => _isStraining = false;

        private void PushOutPoop()
        {
            bool atToilet = Toilet.Near(transform.position) != null;
            PlaytestLog.Count(atToilet ? "Pooped in the toilet" : "Pooped outside the toilet");
            if (atToilet) PlaytestLog.First("toilet use");

            // the Infinite Poop cheat makes one out of nowhere when there isn't a whole one in there
            if (_stats.PoopNeed >= PoopNeedReduction)
            {
                SpawnPoop();
                _poopSession = true;
            }
            else
            {
                Shake(PoopShakeForce);
                SpawnPoopPrefab();
            }

            _poopCooldownTimer = PoopCooldown;
        }

        // eases the view and walking speed into and out of the strain
        private void UpdateStrainEffects()
        {
            float target = _isStraining ? 1.0f : 0.0f;
            if (_strain == target) return;

            _strain = Mathf.MoveTowards(_strain, target, Time.deltaTime / Mathf.Max(0.01f, StrainEaseTime));
            ApplyStrain();
        }

        private void ApplyStrain()
        {
            float eased = Mathf.SmoothStep(0.0f, 1.0f, _strain);
            if (_controller != null) _controller.SpeedMultiplier = Mathf.Lerp(1.0f, StrainSpeedMultiplier, eased);

            CinemachineCamera view = SettingsApplier.PlayerCamera;
            if (view == null) return;

            LensSettings lens = view.Lens;
            float normal = GameSettings.FieldOfView > 0.0f ? GameSettings.FieldOfView : SettingsApplier.SceneFieldOfView;
            lens.FieldOfView = normal - StrainFovChange * eased;
            view.Lens = lens;
        }

        private IEnumerator PoopRoutine()
        {
            _isPooping = true;

            // one poop for every full PoopNeedReduction that fits in PoopNeed. PoopNeed is never taken below 0
            while (PoopNeedReduction > 0.0f && _stats.PoopNeed >= PoopNeedReduction)
            {
                SpawnPoop();

                if (PoopSpawnInterval > 0.0f)
                {
                    yield return new WaitForSeconds(PoopSpawnInterval);
                }
                else
                {
                    yield return null;
                }
            }

            _isPooping = false;
            _poopCooldownTimer = PoopCooldown;
        }

        // a sickness event's uncontrolled poop. empties the poop meter and then Hunger, spawning SickPoopMultiplier poops
        // for every PoopNeedReduction that comes out. anything under a full poop's worth at the end goes back on the poop meter
        // empties PoopNeed, then takes up to hungerToTake of Hunger
        private IEnumerator SickPoopRoutine(float hungerToTake)
        {
            _isPooping = true;
            _isSickPooping = true;
            float expelled = 0.0f;
            float hungerLeft = Mathf.Max(0.0f, hungerToTake);

            while (_stats.PoopNeed > 0.0f || (_stats.Hunger > 0.0f && hungerLeft > 0.0f))
            {
                float budget = SickPoopDrainPerSecond > 0.0f ? SickPoopDrainPerSecond * Time.deltaTime : float.MaxValue;

                float fromPoopNeed = Mathf.Min(budget, _stats.PoopNeed);
                _stats.AddPoopNeed(-fromPoopNeed);
                float fromHunger = Mathf.Min(budget - fromPoopNeed, Mathf.Min(_stats.Hunger, hungerLeft));
                _stats.AddHunger(-fromHunger);
                hungerLeft -= fromHunger;
                expelled += fromPoopNeed + fromHunger;

                // the small allowance stops rounding from turning a full 25 into 24.999 and losing a poop
                while (PoopNeedReduction > 0.0f && expelled >= PoopNeedReduction - 0.01f)
                {
                    expelled -= PoopNeedReduction;
                    // one sound per burst, not one per poop in it
                    for (int i = 0; i < SickPoopMultiplier; i++)
                    {
                        if (i == 0) Shake(SickPoopShakeForce);
                        LaunchPoop(SpawnPoopPrefab(i == 0));
                        if (PoopSpawnInterval > 0.0f) yield return new WaitForSeconds(PoopSpawnInterval);
                    }
                }

                yield return null;
            }

            _stats.AddPoopNeed(Mathf.Max(0.0f, expelled));
            _isSickPooping = false;
            _isPooping = false;
            _poopCooldownTimer = PoopCooldown;
        }

        private void SpawnPoop()
        {
            // still take the need off if the prefab is missing, otherwise the loop in PoopRoutine would never end
            _stats.AddPoopNeed(-PoopNeedReduction);
            Shake(PoopShakeForce);
            SpawnPoopPrefab();
        }

        private float _builtShake = float.NaN;

        // a fading back-and-forth vibration, in a random direction across the screen
        private void Shake(float force)
        {
            if (force <= 0.0f) return;
            if (PoopShake == null && !TryGetComponent(out PoopShake)) PoopShake = gameObject.AddComponent<CinemachineImpulseSource>();

            Transform view = Camera.main != null ? Camera.main.transform : transform;
            Vector2 across = Random.insideUnitCircle.normalized;
            Vector3 direction = view.right * across.x + view.up * across.y;

            ImpulseShake.Send(PoopShake, () => ImpulseShake.Vibration(ShakeDuration * ShakeFrequency), ShakeDuration,
                              ref _builtShake, ShakeDuration * 1000.0f + ShakeFrequency, direction * force);
        }

        private GameObject SpawnPoopPrefab(bool playSound = true)
        {
            if (playSound) SoundManager.Play(PoopAudio, PoopSpawned, this, "Poop Spawned");

            if (PoopPrefab == null || PoopSpawnPoint == null) return null;

            GameObject poop = Instantiate(PoopPrefab, PoopSpawnPoint.position, PoopSpawnPoint.rotation);

            // at the toilet, it goes in the bowl
            Toilet toilet = Toilet.Near(PoopSpawnPoint.position);
            _lastPoopInToilet = toilet != null;
            if (toilet != null) toilet.DropIn(poop);

            return poop;
        }

        // whether the last poop made went into a toilet, so a sick poop isn't fired back out of it
        private bool _lastPoopInToilet;

        // fires a sick poop out behind the player, a little up and with some scatter
        private void LaunchPoop(GameObject poop)
        {
            if (poop == null || SickPoopLaunchImpulse <= 0.0f || _lastPoopInToilet) return;
            if (!poop.TryGetComponent(out Rigidbody body) || body.isKinematic) return;

            Vector3 back = -transform.forward;
            Vector3 side = transform.right;
            Vector3 direction = back + Vector3.up * SickPoopLaunchUp +
                                side * Random.Range(-SickPoopLaunchSpread, SickPoopLaunchSpread) +
                                Vector3.up * Random.Range(-SickPoopLaunchSpread, SickPoopLaunchSpread) * 0.5f;

            body.AddForce(direction.normalized * SickPoopLaunchImpulse, ForceMode.Impulse);
        }
    }
}
