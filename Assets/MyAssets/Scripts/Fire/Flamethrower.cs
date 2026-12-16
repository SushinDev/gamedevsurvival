using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this next to Item. Holding Use sprays a stream of burning fuel from the barrel toward the crosshair. It never runs
    /// out. Thrown, it goes off for a moment when it lands, wherever the barrel points.
    /// </summary>
    [RequireComponent(typeof(Item))]
    [DefaultExecutionOrder(1000)] // after PlayerInteraction has placed it in the hand
    public class Flamethrower : MonoBehaviour, IUsable, IUseCanMiss, IUseWhileHeld, IPlaysOwnUseSound
    {
        [Header("Stream")]
        [Tooltip("The burning fuel, a particle system at the end of the barrel")]
        public ParticleSystem Stream;
        [Tooltip("How far out it tries to aim when there's nothing under the crosshair, in metres")]
        public float Range = 6.0f;
        [Tooltip("Light at the barrel while it sprays")]
        public Light Glow;

        [Header("Thrown")]
        [Tooltip("Shortest time it goes off for when it lands, in seconds. 0 for both never goes off")]
        [Min(0.0f)] public float DischargeMin = 0.5f;
        [Tooltip("Longest time it goes off for when it lands")]
        [Min(0.0f)] public float DischargeMax = 2.0f;

        [Header("Kick")]
        [Tooltip("How much the gun shudders in the hand while spraying, in metres")]
        public float Shudder = 0.004f;

        [Header("Sounds")]
        [Tooltip("Loops while it sprays")]
        public SoundEvent SprayLoop;

        public bool LastUseWorked { get; private set; }
        public bool CanUseNow => true;
        public bool UseWhileHeld => true;
        public bool PlaysOwnUseSound => true;

        private const int MaxStreams = 8;

        private readonly List<ParticleSystem> _streams = new List<ParticleSystem>();
        private ParticleSystem _current;
        private Item _item;
        private AudioSource _audio;
        private int _useFrame = -10;
        private float _dischargeUntil = -1.0f;
        private bool _armed;
        private bool _spraying;
        private bool _looping;
        private float _glow;

        private void Awake()
        {
            _item = GetComponent<Item>();
            if (Stream != null) { _current = Stream; _streams.Add(Stream); }
            if (Glow != null) { _glow = Glow.intensity; Glow.enabled = false; }
        }

        private void OnEnable()
        {
            _item.OnThrown += HandleThrown;
            _item.OnGrabbed += HandleGrabbed;
        }

        private void OnDisable()
        {
            _item.OnThrown -= HandleThrown;
            _item.OnGrabbed -= HandleGrabbed;
            SetSpraying(false);
        }

        private void HandleThrown(Vector3 velocity) => _armed = DischargeMax > 0.0f;

        private void HandleGrabbed()
        {
            _armed = false;
            _dischargeUntil = -1.0f;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!_armed || _item.IsHeld) return;
            _armed = false;
            _dischargeUntil = Time.time + Random.Range(DischargeMin, Mathf.Max(DischargeMin, DischargeMax));
        }

        public void OnUse(PlayerStats user)
        {
            _useFrame = Time.frameCount;
            LastUseWorked = true;
        }

        private void LateUpdate()
        {
            bool held = _item.IsHeld && _useFrame >= Time.frameCount;
            bool loose = !_item.IsHeld && Time.time < _dischargeUntil;
            SetSpraying((held || loose) && !_item.InContainer && Time.timeScale > 0.0f);

            if (_current == null) return;

            if (held) Aim();
            else if (loose) _current.transform.localRotation = Quaternion.identity;

            if (!_spraying) return;

            if (held && Shudder > 0.0f) transform.localPosition += Random.insideUnitSphere * Shudder;
            if (Glow != null) Glow.intensity = _glow * Random.Range(0.7f, 1.2f);
        }

        // points the barrel at whatever is under the crosshair. no aiming up to make up for gravity: it sags on the way
        private void Aim()
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 eye = cam.transform.position;
            Vector3 forward = cam.transform.forward;
            Vector3 target = eye + forward * Range;
            if (Physics.Raycast(eye, forward, out RaycastHit hit, Range, 1, QueryTriggerInteraction.Ignore)) target = hit.point;

            Vector3 direction = target - _current.transform.position;
            // right up against something, the barrel is past it: just go forward
            if (Vector3.Dot(direction, forward) <= 0.1f) direction = forward;
            _current.transform.rotation = Quaternion.LookRotation(direction);
        }

        // a ribbon joins every drop still in the air, so a new burst on the same system would bridge the gap back to the
        // last one. like the pee, each burst gets a stream with nothing left flying, making another when they're all busy
        private void PickFreeStream()
        {
            if (_current == null || _current.particleCount == 0) return;

            ParticleSystem best = _current;
            foreach (ParticleSystem stream in _streams)
                if (stream.particleCount < best.particleCount) best = stream;

            if (best.particleCount > 0 && _streams.Count < MaxStreams)
            {
                best = Instantiate(Stream, Stream.transform.parent);
                best.name = Stream.name + " (copy " + _streams.Count + ")";
                best.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                _streams.Add(best);
            }

            _current = best;
        }

        private void SetSpraying(bool spray)
        {
            if (spray == _spraying) return;
            _spraying = spray;

            if (spray) PickFreeStream();
            if (_current != null)
            {
                if (spray) _current.Play(true);
                else _current.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            if (Glow != null) Glow.enabled = spray;

            if (spray)
            {
                if (SprayLoop == null || !SprayLoop.IsSet) return;
                if (_audio == null)
                {
                    _audio = gameObject.AddComponent<AudioSource>();
                    _audio.playOnAwake = false;
                    _audio.spatialBlend = 1.0f;
                    SoundManager.Route(_audio, SoundGroup.Items);
                }
                _looping = SoundManager.StartLoop(_audio, SprayLoop, this, "Flamethrower > Spray Loop");
            }
            else if (_looping)
            {
                _looping = false;
                SoundManager.StopLoop(_audio);
            }
        }
    }
}
