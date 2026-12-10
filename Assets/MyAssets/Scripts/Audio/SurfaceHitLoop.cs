using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this on a particle system (pee, vomit) next to its decal spawner. While its particles are hitting something,
    /// a loop plays from where they hit: every hit moves the sound to the newest contact point and puts it back to full
    /// volume, then it fades out over Fade Time. So a steady stream sounds continuous, and it dies away soon after the
    /// stream stops or misses.
    /// Needs the particle system's Collision module on with "Send Collision Messages" ticked (the decal spawner needs that too).
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class SurfaceHitLoop : MonoBehaviour
    {
        [Tooltip("Loops while the particles are hitting a surface")]
        public SoundEvent HitLoop = new SoundEvent();
        [Tooltip("The AudioSource that plays the loop. Keep it on its own child object: it's taken out of the player when the game starts " +
                 "so it can sit at the contact point")]
        public AudioSource HitAudio;
        [Tooltip("Seconds the loop takes to fade from full volume to silent after the last hit")]
        [Min(0.01f)] public float FadeTime = 1.0f;

        private ParticleSystem _particleSystem;
        private readonly List<ParticleCollisionEvent> _events = new List<ParticleCollisionEvent>();
        private float _loudness;

        private void Awake()
        {
            _particleSystem = GetComponent<ParticleSystem>();

            // free the source from the player, so it stays where the stream lands instead of moving with them
            if (HitAudio != null && HitAudio.transform.IsChildOf(transform) && HitAudio.gameObject != gameObject)
            {
                HitAudio.transform.SetParent(null, true);
            }
        }

        private void Start()
        {
            if (HitAudio == null) Debug.LogError("SurfaceHitLoop: no Hit Audio assigned on " + name + ", so the hit loop can't play.", this);
            SoundManager.Route(HitAudio, SoundGroup.Player);
        }

        private void OnDestroy()
        {
            // it was taken out of the hierarchy, so it has to be cleaned up by hand
            if (HitAudio != null && !HitAudio.transform.IsChildOf(transform)) Destroy(HitAudio.gameObject);
        }

        private void OnParticleCollision(GameObject other)
        {
            int count = _particleSystem.GetCollisionEvents(other, _events);
            if (count == 0 || HitAudio == null) return;

            HitAudio.transform.position = _events[count - 1].intersection;
            _loudness = 1.0f;

            if (!HitAudio.isPlaying) SoundManager.StartLoop(HitAudio, HitLoop, this, "Hit Loop");
            ApplyVolume();
        }

        private void Update()
        {
            if (HitAudio == null || !HitAudio.isPlaying) return;

            _loudness -= Time.deltaTime / FadeTime;

            if (_loudness <= 0.0f)
            {
                _loudness = 0.0f;
                SoundManager.StopLoop(HitAudio);
                return;
            }

            ApplyVolume();
        }

        private void ApplyVolume()
        {
            HitAudio.volume = HitLoop.Volume * _loudness;
        }
    }
}
