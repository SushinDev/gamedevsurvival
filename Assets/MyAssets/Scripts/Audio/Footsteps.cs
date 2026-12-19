using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Goes on the player. Plays left and right footsteps in turn as they walk. A step is taken every so many metres
    /// covered, so they speed up when sprinting and stop when the player is stopped, in the air or against a wall.
    /// </summary>
    [RequireComponent(typeof(FirstPersonController), typeof(CharacterController))]
    public class Footsteps : MonoBehaviour
    {
        [Tooltip("Plays the steps. Spatial Blend 0, so they're heard evenly")]
        public AudioSource Source;
        public SoundEvent LeftStep = new SoundEvent();
        public SoundEvent RightStep = new SoundEvent();

        [Header("Pace")]
        [Tooltip("Metres per step when walking. Smaller is faster steps")]
        [Min(0.1f)] public float WalkStride = 1.9f;
        [Tooltip("Metres per step when sprinting. Sprinting already covers ground faster, so this can be longer than the walk")]
        [Min(0.1f)] public float SprintStride = 2.2f;
        [Tooltip("How loud walking steps are compared to sprinting ones")]
        [Range(0.0f, 1.0f)] public float WalkVolume = 0.75f;

        private FirstPersonController _player;
        private CharacterController _controller;
        private float _travelled;   // metres since the last step
        private bool _right;        // which foot is next

        private void Awake()
        {
            _player = GetComponent<FirstPersonController>();
            _controller = GetComponent<CharacterController>();
            SoundManager.Route(Source, SoundGroup.Player);
        }

        private void Update()
        {
            Vector3 velocity = _controller.velocity;
            velocity.y = 0.0f;
            float speed = velocity.magnitude;

            // standing still or in the air. the next step comes half a stride after setting off, not straight away
            // at the computer or writing a letter the movement script is off, and the controller keeps its last velocity
            if (!_player.enabled || !_controller.enabled || !_player.Grounded || speed < 0.5f || Time.timeScale == 0.0f)
            {
                _travelled = WalkStride * 0.5f;
                return;
            }

            bool sprinting = speed > (_player.MoveSpeed + _player.SprintSpeed) * 0.5f;
            float stride = sprinting ? SprintStride : WalkStride;

            _travelled += speed * Time.deltaTime;
            if (_travelled < stride) return;
            _travelled -= stride;

            SoundManager.Play(Source, _right ? RightStep : LeftStep, this, _right ? "Right Step" : "Left Step",
                              sprinting ? 1.0f : WalkVolume);
            _right = !_right;
        }
    }
}
