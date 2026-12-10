using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// The HP bar for the food or drink in the player's hand. It is only shown while the held item is Hold To Consume.
    /// Keep this on an object that stays active; it switches Root on and off.
    /// </summary>
    public class ItemHealthBar : MonoBehaviour
    {
        [Tooltip("The player's interaction script. Found automatically in the scene if left empty")]
        public PlayerInteraction Interaction;
        [Tooltip("The object holding the bar's graphics, shown and hidden as needed")]
        public GameObject Root;
        [Tooltip("The bar's background. Its width is the width of a full bar")]
        public RectTransform Background;
        [Tooltip("The part of the bar that shrinks as the item is eaten")]
        public RectTransform Fill;

        private void Awake()
        {
            if (Interaction == null) Interaction = FindFirstObjectByType<PlayerInteraction>();
        }

        private void LateUpdate()
        {
            Item item = Interaction != null ? Interaction.HeldItem : null;
            bool show = item != null && item.HoldToConsume;

            if (Root != null && Root.activeSelf != show) Root.SetActive(show);

            if (show && Fill != null && Background != null)
            {
                Fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Background.rect.width * Mathf.Clamp01(item.HP / item.MaxHP));
            }
        }
    }
}
