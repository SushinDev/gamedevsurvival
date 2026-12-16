using UnityEngine;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>
    /// The outline round whatever the controller has picked in a menu. It's made in code, on whichever canvas is given,
    /// and follows its target.
    /// </summary>
    public class SelectionFrame : MonoBehaviour
    {
        private static readonly Color FrameColor = new Color(1.0f, 0.82f, 0.25f, 1.0f);
        private const float Thickness = 3.0f;   // screen pixels, roughly, at the canvas's reference size
        private const float Padding = 3.0f;

        private RectTransform _rect;
        private RectTransform _target;
        private readonly RectTransform[] _edges = new RectTransform[4];
        private readonly Vector3[] _corners = new Vector3[4];

        public static SelectionFrame Create(Transform canvas)
        {
            GameObject made = new GameObject("Selection Frame", typeof(RectTransform), typeof(LayoutElement));
            made.layer = canvas.gameObject.layer;
            made.transform.SetParent(canvas, false);
            made.GetComponent<LayoutElement>().ignoreLayout = true;

            SelectionFrame frame = made.AddComponent<SelectionFrame>();
            frame._rect = (RectTransform)made.transform;
            for (int i = 0; i < 4; i++)
            {
                GameObject edge = new GameObject("Edge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                edge.layer = made.layer;
                edge.transform.SetParent(made.transform, false);
                Image image = edge.GetComponent<Image>();
                image.color = FrameColor;
                image.raycastTarget = false;
                frame._edges[i] = (RectTransform)edge.transform;
            }

            made.SetActive(false);
            return frame;
        }

        public void Show(RectTransform target)
        {
            _target = target;
            gameObject.SetActive(target != null);
            if (target != null) Follow();
        }

        private void LateUpdate()
        {
            if (_target == null || !_target.gameObject.activeInHierarchy)
            {
                gameObject.SetActive(false);
                return;
            }
            Follow();
        }

        private void Follow()
        {
            Transform parent = _rect.parent;
            _target.GetWorldCorners(_corners);
            Vector2 min = parent.InverseTransformPoint(_corners[0]);
            Vector2 max = parent.InverseTransformPoint(_corners[2]);
            Vector2 size = new Vector2(Mathf.Abs(max.x - min.x), Mathf.Abs(max.y - min.y)) + Vector2.one * (Padding * 2.0f);

            _rect.anchorMin = _rect.anchorMax = _rect.pivot = new Vector2(0.5f, 0.5f);
            _rect.sizeDelta = size;
            _rect.position = parent.TransformPoint((min + max) * 0.5f);
            _rect.localRotation = Quaternion.identity;
            _rect.localScale = Vector3.one;
            if (_rect.GetSiblingIndex() != parent.childCount - 1) _rect.SetAsLastSibling();

            SetEdge(0, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, Thickness));   // top
            SetEdge(1, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, Thickness));   // bottom
            SetEdge(2, new Vector2(0, 0), new Vector2(0, 1), new Vector2(Thickness, 0));   // left
            SetEdge(3, new Vector2(1, 0), new Vector2(1, 1), new Vector2(Thickness, 0));   // right
        }

        private void SetEdge(int i, Vector2 anchorMin, Vector2 anchorMax, Vector2 size)
        {
            RectTransform edge = _edges[i];
            edge.anchorMin = anchorMin;
            edge.anchorMax = anchorMax;
            edge.pivot = (anchorMin + anchorMax) * 0.5f;
            edge.anchoredPosition = Vector2.zero;
            edge.sizeDelta = size;
        }
    }
}
