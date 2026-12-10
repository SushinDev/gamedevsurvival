using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// A fridge: a door that swings open by itself while the player stands in front of it, and shelves that work like crates.
    ///   - The door opens while the player is inside the Open Zone, and closes once they leave. Its colliders are off from the
    ///     moment it starts opening until it is fully shut again, so it never shoves the player about.
    ///   - Each shelf is a Crate on a child object (not an Item). Items dropped or thrown into a shelf's Opening are stored and
    ///     laid out neatly. Pickup while looking into the open fridge takes out the last thing put on that shelf, and Pickup while
    ///     holding something puts it on the shelf being looked at.
    ///   - Use while holding a crate in front of the open fridge moves everything in the crate onto the shelves. One way only.
    ///   - Anything stored on a shelf is in a container, so rats leave it alone.
    /// </summary>
    public class Fridge : MonoBehaviour
    {
        [Header("Door")]
        [Tooltip("The door. It turns about its own origin, which should be the hinge")]
        public Transform Door;
        [Tooltip("How far the door swings open, in degrees about the up axis. Flip the sign if it opens into the fridge")]
        [Range(-180.0f, 180.0f)] public float OpenAngle = -100.0f;
        [Tooltip("Seconds to swing fully open or shut")]
        [Min(0.01f)] public float SwingTime = 0.35f;

        [Header("Open Zone")]
        [Tooltip("Middle of the box in front of the fridge, relative to the fridge. The door opens while the player is inside it")]
        public Vector3 ZoneCenter = new Vector3(0.0f, 1.0f, -0.8f);
        [Tooltip("Size of the box in front of the fridge that opens it")]
        public Vector3 ZoneSize = new Vector3(2.0f, 2.0f, 1.6f);

        [Header("Shelves")]
        [Tooltip("The crate-like shelves inside, top first. Crate contents are moved onto them in this order")]
        public Crate[] Shelves = new Crate[0];
        [Tooltip("Shown next to the use key while holding a crate with something in it, in front of the open fridge")]
        public string MoveAllPrompt = "Move all into fridge";

        [Header("Sounds")]
        [Tooltip("Optional. Played as the door starts to open")]
        public SoundEvent OpenSound;
        [Tooltip("Optional. Played as the door shuts")]
        public SoundEvent CloseSound;

        /// <summary>Every fridge in the scene.</summary>
        public static readonly List<Fridge> All = new List<Fridge>();

        /// <summary>True while the player is standing in front of it, so the door is open or opening.</summary>
        public bool PlayerNear { get; private set; }

        /// <summary>True from the moment the door starts to open until it has fully shut.</summary>
        public bool IsOpen => _open > 0.0f;

        /// <summary>How open the door is, from 0 (shut) to 1 (fully open).</summary>
        public float Openness => _open;

        private Quaternion _closedRotation;
        private Collider[] _doorColliders = new Collider[0];
        private float _open;
        private PlayerInteraction _player;
        private CharacterController _playerBody;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { All.Clear(); }

        /// <summary>The fridge the player is standing at with the door open, or null.</summary>
        public static Fridge PlayerIsAt
        {
            get
            {
                for (int i = 0; i < All.Count; i++)
                {
                    if (All[i] != null && All[i].PlayerNear) return All[i];
                }

                return null;
            }
        }

        /// <summary>The fridge this shelf belongs to, or null.</summary>
        public static Fridge Owning(Crate shelf)
        {
            if (shelf == null) return null;

            for (int i = 0; i < All.Count; i++)
            {
                if (All[i] != null && System.Array.IndexOf(All[i].Shelves, shelf) >= 0) return All[i];
            }

            return null;
        }

        private void Awake()
        {
            if (Door != null)
            {
                _closedRotation = Door.localRotation;

                var solid = new List<Collider>();
                foreach (Collider c in Door.GetComponentsInChildren<Collider>(true))
                {
                    if (!c.isTrigger) solid.Add(c);
                }
                _doorColliders = solid.ToArray();
            }
            else
            {
                Debug.LogWarning("Fridge: " + name + " has no Door set, so nothing swings open.", this);
            }
        }

        private void OnEnable() { All.Add(this); }
        private void OnDisable() { All.Remove(this); }

        private void Update()
        {
            if (_player == null)
            {
                _player = FindFirstObjectByType<PlayerInteraction>();
                if (_player != null) _playerBody = _player.GetComponent<CharacterController>();
            }

            bool near = _player != null && InZone(PlayerMiddle());
            if (near && !PlayerNear && _open <= 0.0f) PlaySound(OpenSound, "Open Sound");
            PlayerNear = near;

            float before = _open;
            _open = Mathf.MoveTowards(_open, near ? 1.0f : 0.0f, Time.deltaTime / SwingTime);

            // off as soon as it starts to move, back on only once it's shut
            if (before <= 0.0f && _open > 0.0f) SetDoorSolid(false);
            if (before > 0.0f && _open <= 0.0f)
            {
                SetDoorSolid(true);
                PlaySound(CloseSound, "Close Sound");
            }

            if (Door != null && before != _open)
            {
                // eased, so it starts and stops softly
                float t = Mathf.SmoothStep(0.0f, 1.0f, _open);
                Door.localRotation = _closedRotation * Quaternion.Euler(0.0f, OpenAngle * t, 0.0f);
            }
        }

        private Vector3 PlayerMiddle()
        {
            if (_playerBody != null) return _playerBody.transform.TransformPoint(_playerBody.center);
            return _player.transform.position + Vector3.up;
        }

        private bool InZone(Vector3 point)
        {
            Vector3 local = transform.InverseTransformPoint(point) - ZoneCenter;
            Vector3 half = ZoneSize * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        private void SetDoorSolid(bool solid)
        {
            for (int i = 0; i < _doorColliders.Length; i++)
            {
                if (_doorColliders[i] != null) _doorColliders[i].enabled = solid;
            }
        }

        private void PlaySound(SoundEvent sound, string label)
        {
            // both are optional, so an empty slot just stays quiet
            if (sound == null || sound.Clips == null || sound.Clips.Length == 0) return;
            SoundManager.PlayAt(sound, Door != null ? Door.position : transform.position, SoundGroup.Items, this, "Fridge > " + label);
        }

        // ---------- shelves ----------

        /// <summary>The shelf a point inside or on the fridge belongs to: the one whose opening it is closest to.</summary>
        public Crate ShelfAt(Vector3 point)
        {
            Crate best = null;
            float bestDistance = float.MaxValue;

            for (int i = 0; i < Shelves.Length; i++)
            {
                Crate shelf = Shelves[i];
                if (shelf == null) continue;

                Vector3 near = shelf.Opening != null ? shelf.Opening.ClosestPoint(point) : shelf.transform.position;
                float distance = (near - point).sqrMagnitude;
                if (distance < bestDistance)
                {
                    best = shelf;
                    bestDistance = distance;
                }
            }

            return best;
        }

        /// <summary>True if any shelf has space left.</summary>
        public bool HasRoom
        {
            get
            {
                for (int i = 0; i < Shelves.Length; i++)
                {
                    if (Shelves[i] != null && !Shelves[i].IsFull) return true;
                }

                return false;
            }
        }

        /// <summary>
        /// Moves everything in the crate onto the shelves, oldest first so the order is kept, filling the preferred shelf first
        /// and then the rest in order. Whatever doesn't fit stays in the crate. Returns how many items moved.
        /// </summary>
        public int TakeAllFrom(Crate source, Crate preferred = null)
        {
            if (source == null) return 0;

            int moved = 0;
            foreach (Item item in source.TakeAllInOrder())
            {
                Crate shelf = preferred != null && System.Array.IndexOf(Shelves, preferred) >= 0 && preferred.CanStore(item) ? preferred : null;
                for (int i = 0; shelf == null && i < Shelves.Length; i++)
                {
                    if (Shelves[i] != null && Shelves[i].CanStore(item)) shelf = Shelves[i];
                }

                if (shelf != null && shelf.Store(item)) moved++;
                else source.Store(item);  // no room anywhere: back in the crate
            }

            return moved;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.3f, 0.8f, 1.0f, 0.8f);
            Gizmos.DrawWireCube(ZoneCenter, ZoneSize);
        }
    }
}
