using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Breaks an item into pieces when the player throws it and it hits something hard enough, like a beer bottle
    /// smashing in half. Dropping it or knocking it over doesn't break it. Put it next to the Item.
    /// Make the pieces' prefabs with their pivot where the whole item's pivot is, so they appear where they were part of it.
    /// </summary>
    [RequireComponent(typeof(Item))]
    public class BreakWhenThrown : MonoBehaviour
    {
        [Tooltip("What it breaks into. Each is made where the item was, turned the same way, so lay them out like parts of the whole")]
        public GameObject[] Pieces = new GameObject[0];
        [Tooltip("How hard it has to hit to break, in metres per second. A throw is about 12")]
        [Min(0.0f)] public float MinImpactSpeed = 5.0f;
        [Tooltip("Only breaks if the player threw it this many seconds ago or less, so a bottle that's been lying around doesn't break when bumped")]
        [Min(0.0f)] public float ThrownWithin = 3.0f;
        [Tooltip("How fast the pieces fly apart, in metres per second, on top of the way the item was moving")]
        [Min(0.0f)] public float PieceScatter = 1.0f;

        [Header("Sounds")]
        [Tooltip("Played where it breaks")]
        public SoundEvent BreakSound = new SoundEvent();

        private Item _item;
        private Rigidbody _body;
        private bool _broken;

        private void Awake()
        {
            _item = GetComponent<Item>();
            _body = GetComponent<Rigidbody>();
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_broken || _item.IsHeld || _item.InContainer) return;
            if (!_item.WasThrownWithin(ThrownWithin)) return;
            if (collision.relativeVelocity.magnitude < MinImpactSpeed) return;

            Break();
        }

        /// <summary>Breaks it into its pieces now, wherever it is.</summary>
        public void Break()
        {
            if (_broken) return;
            _broken = true;

            Vector3 velocity = _body != null ? _body.linearVelocity : Vector3.zero;
            Vector3 spin = _body != null ? _body.angularVelocity : Vector3.zero;

            foreach (GameObject prefab in Pieces)
            {
                if (prefab == null) continue;

                GameObject piece = Instantiate(prefab, transform.position, transform.rotation);
                piece.name = prefab.name;

                // keeps going the way the item was, and flies a little apart from the others
                Rigidbody pieceBody = piece.GetComponent<Rigidbody>();
                if (pieceBody != null && !pieceBody.isKinematic)
                {
                    pieceBody.linearVelocity = velocity + Random.insideUnitSphere * PieceScatter;
                    pieceBody.angularVelocity = spin + Random.insideUnitSphere * 5.0f;
                }
            }

            SoundManager.PlayAt(BreakSound, transform.position, SoundGroup.Items, this, "Break Sound");

            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
