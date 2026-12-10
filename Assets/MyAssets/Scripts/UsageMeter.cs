using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// How much an item has left in it, or how full it is, for things like a paper towel roll running out or a trash bag
    /// filling up. Something else on the item (TissueRoll, TrashBag) calls Tick each time a bit is used. As it goes, the
    /// Visual part scales from Start Scale to End Scale (a roll shrinking, a bag swelling). Once Capacity ticks have been used,
    /// the item swaps itself for Finished Prefab (an empty roll, a full bag), staying in the player's hand if it was held.
    /// </summary>
    [RequireComponent(typeof(Item))]
    public class UsageMeter : MonoBehaviour, ISaveState
    {
        [Tooltip("Ticks before it's finished: paper towels a roll holds, or items a bag holds")]
        [Min(1)] public int Capacity = 10;
        [Tooltip("Ticks used so far. Set this above 0 to have one start part used")]
        [Min(0)] public int Used;

        [Header("Look")]
        [Tooltip("The part that changes size as it's used, like the paper on the roll or the bag itself")]
        public Transform Visual;
        [Tooltip("The Visual's scale when nothing is used. Leave at 0, 0, 0 to use the scale it has in the prefab")]
        public Vector3 StartScale = Vector3.zero;
        [Tooltip("The Visual's scale right before it's finished: smaller for something running out, bigger for something filling up")]
        public Vector3 EndScale = Vector3.one;

        [Header("Finished")]
        [Tooltip("What it turns into once every tick is used, like an empty roll or a full bag")]
        public GameObject FinishedPrefab;

        /// <summary>Ticks left before it's finished.</summary>
        public int Left => Mathf.Max(0, Capacity - Used);
        /// <summary>How far through it is, 0 (unused) to 1 (finished).</summary>
        public float Fraction => Capacity > 0 ? Mathf.Clamp01((float)Used / Capacity) : 1.0f;
        public bool IsFinished => Used >= Capacity;

        private Item _item;
        private bool _swapped;

        private void Awake()
        {
            _item = GetComponent<Item>();
            if (Visual != null && StartScale == Vector3.zero) StartScale = Visual.localScale;
            ApplyScale();
        }

        /// <summary>Uses up some of it. Swaps to the Finished Prefab once it's all used. Returns false if it was already finished.</summary>
        public bool Tick(int amount = 1)
        {
            if (_swapped || IsFinished) return false;

            Used = Mathf.Min(Capacity, Used + Mathf.Max(0, amount));
            ApplyScale();

            if (IsFinished) Finish();
            return true;
        }

        private void ApplyScale()
        {
            if (Visual == null) return;

            // the last tick swaps it out, so the end scale is reached on the tick before (when one is left)
            float t = Capacity > 1 ? Mathf.Clamp01((float)Used / (Capacity - 1)) : 1.0f;
            Visual.localScale = Vector3.Lerp(StartScale, EndScale, t);
        }

        string ISaveState.SaveState() => Used.ToString();

        void ISaveState.LoadState(string state)
        {
            if (!int.TryParse(state, out int used)) return;
            Used = Mathf.Clamp(used, 0, Mathf.Max(0, Capacity - 1));
            ApplyScale();
        }

        private void Finish()
        {
            if (_swapped) return;
            _swapped = true;

            if (FinishedPrefab != null && _item != null) _item.SwapFor(FinishedPrefab);
        }
    }
}
