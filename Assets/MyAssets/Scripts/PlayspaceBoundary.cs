using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// The playspace: trigger colliders on this object (and its children) that everything is meant to stay inside. Any
    /// item or the player that ends up outside all of them (thrown out a window, fallen through the floor) is put back at
    /// Reset Position. Leaving a trigger is noticed straight away; a check every Check Interval also catches anything
    /// that never set the trigger off, like an item spawned or teleported outside. Held items and items in a crate are
    /// left alone, as they go wherever their holder goes.
    /// </summary>
    public class PlayspaceBoundary : MonoBehaviour
    {
        [Header("Putting Back")]
        [Tooltip("Where items and the player that leave the playspace are put back (world position). Shown as a yellow sphere when selected")]
        public Vector3 ResetPosition = new Vector3(0.0f, 1.0f, 0.0f);
        [Tooltip("Items put back are scattered up to this far (metres) around Reset Position, so several at once don't land inside each other")]
        public float ItemSpread = 0.3f;

        [Header("What's Checked")]
        public bool CheckItems = true;
        public bool CheckPlayer = true;
        [Tooltip("Seconds between checks of everything, on top of the triggers. 0 = only when something leaves a trigger")]
        public float CheckInterval = 1.0f;

        [Header("Debug")]
        public bool DebugLogging = false;

        private Collider[] _bounds;
        private FirstPersonController _player;
        private CharacterController _playerController;
        private float _lastCheck = float.NegativeInfinity;

        private void Awake()
        {
            _bounds = GetComponentsInChildren<Collider>();
            foreach (Collider bound in _bounds)
            {
                if (!bound.isTrigger) Debug.LogWarning("PlayspaceBoundary: '" + bound.name + "' isn't a trigger, so things will bump into it. Tick Is Trigger.", bound);
            }

            _player = FindFirstObjectByType<FirstPersonController>();
            if (_player != null) _playerController = _player.GetComponent<CharacterController>();
        }

        private void OnTriggerExit(Collider other)
        {
            // leaving one trigger can mean stepping into the next one over, or just a collider being switched off (an item
            // being picked up), so it only counts if it's really outside all of them
            if (CheckPlayer && _player != null && other.transform.IsChildOf(_player.transform))
            {
                CheckPlayerNow();
                return;
            }

            Item item = other.GetComponentInParent<Item>();
            if (CheckItems && item != null) CheckItem(item);
        }

        private void Update()
        {
            // timed from the last check, so changing Check Interval while playing takes effect straight away
            if (CheckInterval <= 0.0f || Time.time - _lastCheck < CheckInterval) return;
            _lastCheck = Time.time;

            if (CheckPlayer) CheckPlayerNow();
            if (!CheckItems) return;

            // backwards and re-checking the count, in case moving an item sets off something that adds or removes items
            for (int i = Item.All.Count - 1; i >= 0; i--)
            {
                if (i < Item.All.Count && Item.All[i] != null) CheckItem(Item.All[i]);
            }
        }

        /// <summary>True if the point is inside any of the playspace's triggers.</summary>
        public bool Contains(Vector3 point)
        {
            if (_bounds == null) _bounds = GetComponentsInChildren<Collider>();

            foreach (Collider bound in _bounds)
            {
                if (bound == null || !bound.enabled || !bound.gameObject.activeInHierarchy) continue;
                if ((bound.ClosestPoint(point) - point).sqrMagnitude < 0.0001f) return true;
            }
            return false;
        }

        private void CheckPlayerNow()
        {
            if (_player == null || !_player.isActiveAndEnabled) return;

            Vector3 middle = _playerController != null ? _player.transform.TransformPoint(_playerController.center) : _player.transform.position;
            if (Contains(middle)) return;

            if (DebugLogging) Debug.Log("PlayspaceBoundary: the player left the playspace at " + middle.ToString("F1") + ", putting them back.", this);

            // the character controller has to be off to be moved, or it snaps back to where it was
            bool wasEnabled = _playerController != null && _playerController.enabled;
            if (wasEnabled) _playerController.enabled = false;
            _player.transform.position = ResetPosition;
            if (wasEnabled) _playerController.enabled = true;
            Physics.SyncTransforms();
        }

        private void CheckItem(Item item)
        {
            if (item == null || !item.isActiveAndEnabled || item.IsHeld || item.InContainer) return;
            if (Contains(ItemMiddle(item))) return;

            Vector2 scatter = Random.insideUnitCircle * ItemSpread;
            Vector3 position = ResetPosition + new Vector3(scatter.x, 0.0f, scatter.y);
            if (DebugLogging) Debug.Log("PlayspaceBoundary: '" + item.name + "' left the playspace at " + item.transform.position.ToString("F1") + ", putting it back.", item);

            item.transform.position = position;
            Rigidbody body = item.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.position = position;
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
            }
        }

        // the middle of its colliders, so an item resting with its pivot just under the edge isn't counted as gone
        private static Vector3 ItemMiddle(Item item)
        {
            Rigidbody body = item.GetComponent<Rigidbody>();
            return body != null ? body.worldCenterOfMass : item.transform.position;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1.0f, 0.85f, 0.1f, 0.8f);
            Gizmos.DrawSphere(ResetPosition, 0.15f);
            Gizmos.DrawWireSphere(ResetPosition, Mathf.Max(ItemSpread, 0.15f));

            Gizmos.color = new Color(0.3f, 0.9f, 1.0f, 0.6f);
            foreach (BoxCollider box in GetComponentsInChildren<BoxCollider>())
            {
                Gizmos.matrix = box.transform.localToWorldMatrix;
                Gizmos.DrawWireCube(box.center, box.size);
            }
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
