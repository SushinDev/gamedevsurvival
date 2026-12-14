using TMPro;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this on the exit hint. While the player is at the computer or phone it keeps the hint just right of that screen,
    /// by finding where the screen's edge lands in the view, so it stays beside it at any aspect ratio. Where exactly is
    /// set on each terminal by Exit Hint Place. The hint's pivot should be on its left side.
    /// </summary>
    // after Cinemachine has moved the view for the frame
    [DefaultExecutionOrder(1000)]
    public class ExitHintFollow : MonoBehaviour
    {
        [Tooltip("The player's interaction script. Found automatically in the scene if left empty")]
        public PlayerInteraction Interaction;
        [Tooltip("The hint. Uses the TMP text on this object if left empty")]
        public TMP_Text Text;
        [Tooltip("The hint never goes closer than this to the right edge of the view, in pixels")]
        [Min(0.0f)] public float EdgeMargin = 12.0f;

        private void Awake()
        {
            if (Text == null) Text = GetComponent<TMP_Text>();
            if (Interaction == null) Interaction = FindFirstObjectByType<PlayerInteraction>();
        }

        private void LateUpdate()
        {
            ComputerTerminal terminal = Interaction != null ? Interaction.UsingComputer : null;
            Camera view = Camera.main;
            if (Text == null || view == null || terminal == null || terminal.ScreenCanvas == null) return;

            RectTransform screen = (RectTransform)terminal.ScreenCanvas.transform;
            Rect rect = screen.rect;
            Vector2 place = terminal.ExitHintPlace;
            Vector3 point = view.WorldToScreenPoint(screen.TransformPoint(
                new Vector3(rect.xMax + place.x * rect.width, Mathf.LerpUnclamped(rect.yMin, rect.yMax, place.y))));
            if (point.z <= 0.0f) return;

            // on a narrow view there's less room beside the screen than the hint needs, so it stays in view instead
            float width = Text.preferredWidth * Text.rectTransform.lossyScale.x;
            float x = Mathf.Min(point.x, Screen.width - width - EdgeMargin);

            // the hint is on a screen space overlay canvas, where positions are pixels
            Text.rectTransform.position = new Vector3(x, point.y, 0.0f);
        }
    }
}
