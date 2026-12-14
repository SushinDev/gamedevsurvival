using UnityEngine;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>
    /// Put this on the crosshair image. Hides it while the player is at the computer (or the phone), and swaps its
    /// sprite while the player is looking at something they can pick up or use.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class Crosshair : MonoBehaviour
    {
        [Tooltip("The player. Found in the parents if left empty")]
        public PlayerInteraction Player;

        [Tooltip("Shown while looking at nothing in particular. Uses the image's own sprite if left empty")]
        public Sprite NormalSprite;
        [Tooltip("Shown while looking at an item or something usable, like the computer")]
        public Sprite HoverSprite;

        [Tooltip("Tint while hovering. Leave white to keep the sprite's own colors")]
        public Color HoverColor = Color.white;
        [Tooltip("Size multiplier while hovering. 1 keeps the same size")]
        public float HoverScale = 1.0f;

        private Image _image;
        private Color _normalColor;
        private Vector3 _normalScale;

        private void Awake()
        {
            _image = GetComponent<Image>();
            if (NormalSprite == null) NormalSprite = _image.sprite;
            _normalColor = _image.color;
            _normalScale = transform.localScale;
            if (Player == null) Player = GetComponentInParent<PlayerInteraction>();
        }

        private void LateUpdate()
        {
            if (Player == null) return;

            // shown while holding things too, since held tools (paper towels, trash bags, crates) are aimed
            bool hidden = Player.UsingComputer != null;
            _image.enabled = !hidden;
            if (hidden) return;

            bool hovering = Player.LookedAtItem != null || Player.LookedAtInteractable != null || Player.LookedAtWater != null;

            Sprite sprite = hovering && HoverSprite != null ? HoverSprite : NormalSprite;
            if (_image.sprite != sprite) _image.sprite = sprite;

            _image.color = hovering ? _normalColor * HoverColor : _normalColor;
            transform.localScale = hovering ? _normalScale * HoverScale : _normalScale;
        }
    }
}
