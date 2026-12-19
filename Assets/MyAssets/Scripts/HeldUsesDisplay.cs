using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>
    /// Says how much is left in what the player is holding, in a line of its own near the bottom of the screen: a gun's
    /// shots, or the cleans left in paper towels and cloths. Goes on the player.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerInteraction))]
    public class HeldUsesDisplay : MonoBehaviour
    {
        public string AmmoFormat = "AMMO  {0} / {1}";
        public string CleansFormat = "CLEANS  {0} / {1}";
        public string InfiniteText = "AMMO  Infinite";
        [Tooltip("Where the line sits, from the bottom middle of a 1920 x 1080 screen")]
        public Vector2 Position = new Vector2(0.0f, 170.0f);
        [Min(1.0f)] public float FontSize = 30.0f;
        public Color Color = Color.white;
        [Tooltip("An outlined font. Left empty, the default font is used with an outline drawn around it")]
        public TMP_FontAsset Font;

        private PlayerInteraction _hands;
        private TextMeshProUGUI _text;

        private void Awake()
        {
            _hands = GetComponent<PlayerInteraction>();
            MakeText();
        }

        private void LateUpdate()
        {
            // not over the computer's screen or a letter being written
            bool busy = Time.timeScale == 0.0f || _hands.UsingComputer != null || LetterWriter.IsOpen;
            string line = busy ? null : Describe(_hands.HeldItem);
            _text.enabled = line != null;
            if (line != null && _text.text != line) _text.text = line;
        }

        private string Describe(Item item)
        {
            if (item == null) return null;

            if (item.TryGetComponent(out Pistol gun))
                return gun.InfiniteAmmo ? InfiniteText : string.Format(AmmoFormat, gun.Ammo, gun.MaxAmmo);

            if (item.TryGetComponent(out Flamethrower _)) return InfiniteText;

            if (item.TryGetComponent(out TissueRoll roll))
            {
                int each = Mathf.Max(1, roll.UsesBeforeReward);
                if (!item.TryGetComponent(out UsageMeter meter)) return string.Format(CleansFormat, roll.UsesLeft, each);
                int left = Mathf.Max(0, meter.Left - 1) * each + (meter.Left > 0 ? roll.UsesLeft : 0);
                return string.Format(CleansFormat, left, meter.Capacity * each);
            }

            return null;
        }

        private void MakeText()
        {
            GameObject canvasObject = new GameObject("Held Uses", typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920.0f, 1080.0f);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject textObject = new GameObject("Text", typeof(TextMeshProUGUI));
            textObject.transform.SetParent(canvasObject.transform, false);
            _text = textObject.GetComponent<TextMeshProUGUI>();
            _text.fontSize = FontSize;
            _text.color = Color;
            _text.alignment = TextAlignmentOptions.Center;
            _text.raycastTarget = false;
            // a font with its own outline needs neither, and its shader can't draw one
            if (Font != null) _text.font = Font;
            else
            {
                _text.fontStyle = FontStyles.Bold;
                _text.outlineWidth = 0.2f;
                _text.outlineColor = Color.black;
            }
            _text.enabled = false;

            RectTransform rect = _text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.0f);
            rect.anchoredPosition = Position;
            rect.sizeDelta = new Vector2(700.0f, 60.0f);
        }
    }
}
