using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this on the phone. While the player is using it, the handset lifts off its holder and comes up beside their
    /// view, as if held to the ear for the call. It goes back when they get up.
    /// </summary>
    // after Cinemachine has moved the view for the frame, so the handset doesn't trail behind it
    [DefaultExecutionOrder(1000)]
    public class PhoneHandset : MonoBehaviour
    {
        [Tooltip("The phone's terminal. The handset is picked up while somebody is using it")]
        public ComputerTerminal Terminal;
        [Tooltip("The handset. Where it is when the game starts is where it goes back to")]
        public Transform Handset;

        [Header("Held")]
        [Tooltip("Where the middle of the handset sits in the view. 0,0 is the bottom left corner and 1,1 the top right")]
        public Vector2 ViewPosition = new Vector2(0.07f, 0.45f);
        [Tooltip("How far in front of the eyes it is held, in metres. Closer looks bigger")]
        [Min(0.05f)] public float Distance = 0.55f;
        [Tooltip("How it is turned, as seen from the player")]
        public Vector3 Rotation = new Vector3(20.0f, 35.0f, 108.0f);

        [Header("Movement")]
        [Tooltip("Seconds to lift it to the ear")]
        [Min(0.0f)] public float PickUpTime = 0.55f;
        [Tooltip("Seconds to hang it up")]
        [Min(0.0f)] public float PutDownTime = 0.4f;
        [Tooltip("How high it swings on the way, so it clears the holder. In metres")]
        [Min(0.0f)] public float Lift = 0.1f;

        private Vector3 _restPosition;
        private Quaternion _restRotation;
        private Vector3 _middle; // the middle of the mesh, from the handset's pivot
        private Vector3 _fromMiddle;
        private Quaternion _fromRotation;
        private float _timer;
        private bool _held;
        private bool _moving;

        private void Awake()
        {
            if (Terminal == null) Terminal = GetComponent<ComputerTerminal>();
            if (Handset == null || Terminal == null)
            {
                Debug.LogError("PhoneHandset: needs a Terminal and a Handset.", this);
                enabled = false;
                return;
            }

            _restPosition = Handset.localPosition;
            _restRotation = Handset.localRotation;

            MeshFilter filter = Handset.GetComponent<MeshFilter>();
            _middle = filter != null && filter.sharedMesh != null ? filter.sharedMesh.bounds.center : Vector3.zero;
        }

        private void LateUpdate()
        {
            Camera view = Camera.main;
            bool held = Terminal.User != null && view != null;

            if (held != _held)
            {
                _held = held;
                _moving = true;
                _timer = 0.0f;
                _fromRotation = Handset.rotation;
                _fromMiddle = Handset.TransformPoint(_middle);
            }

            if (!_held && !_moving) return;

            Vector3 middle;
            Quaternion rotation;
            if (_held)
            {
                middle = view.ViewportToWorldPoint(new Vector3(ViewPosition.x, ViewPosition.y, Distance));
                rotation = view.transform.rotation * Quaternion.Euler(Rotation);
            }
            else
            {
                rotation = Handset.parent.rotation * _restRotation;
                middle = Handset.parent.TransformPoint(_restPosition + _restRotation * Vector3.Scale(Handset.localScale, _middle));
            }

            if (_moving)
            {
                _timer += Time.deltaTime;
                float time = _held ? PickUpTime : PutDownTime;
                float t = time > 0.0f ? Mathf.Clamp01(_timer / time) : 1.0f;
                float eased = Mathf.SmoothStep(0.0f, 1.0f, t);

                middle = Vector3.Lerp(_fromMiddle, middle, eased) + Vector3.up * (Mathf.Sin(eased * Mathf.PI) * Lift);
                rotation = Quaternion.Slerp(_fromRotation, rotation, eased);
                if (t >= 1.0f) _moving = false;
            }

            if (!_held && !_moving)
            {
                // exactly back where it was
                Handset.localPosition = _restPosition;
                Handset.localRotation = _restRotation;
                return;
            }

            Handset.rotation = rotation;
            Handset.position = middle - Handset.TransformVector(_middle);
        }

        private void OnDisable()
        {
            if (Handset == null || (!_held && !_moving)) return;

            Handset.localPosition = _restPosition;
            Handset.localRotation = _restRotation;
            _held = false;
            _moving = false;
        }
    }
}
