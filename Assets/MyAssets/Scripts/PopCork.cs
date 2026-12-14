using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Purely for looks: while the player drinks from this item, its cork (or cap) lifts off and swings out of the way,
    /// and it goes back on once they stop. Put it next to the Item and drag the cork in.
    /// </summary>
    [RequireComponent(typeof(Item))]
    public class PopCork : MonoBehaviour
    {
        [Tooltip("The cork, or cap, that comes off. A child of the bottle")]
        public Transform Cork;
        [Tooltip("How far it moves when off, in the cork's parent's space: up and out to the side")]
        public Vector3 OpenOffset = new Vector3(0.04f, 0.025f, 0.0f);
        [Tooltip("How far it tips when off, in degrees, in the cork's parent's space")]
        public Vector3 OpenRotation = new Vector3(0.0f, 0.0f, -75.0f);
        [Tooltip("How long it takes to come off or go back on, in seconds")]
        [Min(0.01f)] public float MoveTime = 0.12f;

        private Item _item;
        private static PlayerInteraction _player;
        private Vector3 _closedPosition;
        private Quaternion _closedRotation;
        private float _open;    // 0 on, 1 off

        private void Awake()
        {
            _item = GetComponent<Item>();
            if (Cork == null) return;
            _closedPosition = Cork.localPosition;
            _closedRotation = Cork.localRotation;
        }

        private void LateUpdate()
        {
            if (Cork == null) return;

            bool drinking = false;
            if (_item.IsHeld)
            {
                if (_player == null) _player = FindFirstObjectByType<PlayerInteraction>();
                drinking = _player != null && _player.HeldItem == _item && _player.IsConsuming;
            }

            float target = drinking ? 1.0f : 0.0f;
            if (Mathf.Approximately(_open, target)) return;

            _open = Mathf.MoveTowards(_open, target, Time.deltaTime / MoveTime);
            float t = Mathf.SmoothStep(0.0f, 1.0f, _open);
            Cork.localPosition = _closedPosition + OpenOffset * t;
            Cork.localRotation = Quaternion.Euler(OpenRotation * t) * _closedRotation;
        }

        private void OnDisable()
        {
            // put away or swapped mid sip: it's back on
            _open = 0.0f;
            if (Cork == null) return;
            Cork.localPosition = _closedPosition;
            Cork.localRotation = _closedRotation;
        }
    }
}
