using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>
    /// An outline for a UI image that stays its own colour. Unity's Outline is tinted along with the graphic, so on a blue
    /// button a white outline comes out blue. This one only takes the tint's transparency, so it still fades with the
    /// button. The graphic itself isn't changed. Add it to the object with the Image (not for TMP text).
    /// </summary>
    [AddComponentMenu("UI/Effects/Color Outline")]
    [RequireComponent(typeof(Graphic))]
    public class ColorOutline : BaseMeshEffect, IMaterialModifier
    {
        [SerializeField] private Color _color = Color.white;
        [Tooltip("In canvas units")]
        [SerializeField, Min(0.0f)] private float _thickness = 2.0f;

        // the shader is in a Resources folder so that builds include it
        private const string ShaderName = "ColorOutline";
        private static readonly Dictionary<Material, Material> Materials = new Dictionary<Material, Material>();

        // eight ways round, so rounded corners stay smooth
        private static readonly Vector2[] Directions =
        {
            new Vector2(1.0f, 0.0f), new Vector2(0.7071f, 0.7071f), new Vector2(0.0f, 1.0f), new Vector2(-0.7071f, 0.7071f),
            new Vector2(-1.0f, 0.0f), new Vector2(-0.7071f, -0.7071f), new Vector2(0.0f, -1.0f), new Vector2(0.7071f, -0.7071f),
        };

        private readonly List<UIVertex> _source = new List<UIVertex>();
        private readonly List<UIVertex> _result = new List<UIVertex>();

        public Color Color
        {
            get => _color;
            set { _color = value; Redraw(); }
        }

        public float Thickness
        {
            get => _thickness;
            set { _thickness = Mathf.Max(0.0f, value); Redraw(); }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            SendColors();
            if (graphic != null) graphic.SetMaterialDirty();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (graphic != null) graphic.SetMaterialDirty();
        }

        protected override void OnTransformParentChanged()
        {
            base.OnTransformParentChanged();
            SendColors();
        }

        private void Redraw()
        {
            if (graphic != null) graphic.SetVerticesDirty();
        }

        // canvases only pass the shader the extra vertex data the outline is described with when asked to
        private void SendColors()
        {
            Canvas canvas = graphic != null ? graphic.canvas : null;
            if (canvas != null) canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2;
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || _thickness <= 0.0f) return;

            SendColors();
            _source.Clear();
            _result.Clear();
            mesh.GetUIVertexStream(_source);

            // copies of the shape pushed outwards, drawn first so the graphic covers all but their edges
            foreach (Vector2 direction in Directions)
            {
                for (int i = 0; i < _source.Count; i++)
                {
                    UIVertex vertex = _source[i];
                    vertex.position += (Vector3)(direction * _thickness);
                    vertex.uv1 = new Vector4(1.0f, 0.0f, 0.0f, 0.0f);   // marks it as outline
                    vertex.uv2 = (Vector4)_color;
                    _result.Add(vertex);
                }
            }

            _result.AddRange(_source);
            mesh.Clear();
            mesh.AddUIVertexTriangleStream(_result);
        }

        // swapped in while drawing, so nothing about the Image is changed or saved
        public Material GetModifiedMaterial(Material baseMaterial)
        {
            if (!IsActive() || baseMaterial == null) return baseMaterial;

            if (!Materials.TryGetValue(baseMaterial, out Material material) || material == null)
            {
                Shader shader = Resources.Load<Shader>(ShaderName);
                if (shader == null) return baseMaterial;

                // keeps the settings of the material it stands in for, like the ones a Mask needs
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                material.CopyPropertiesFromMaterial(baseMaterial);
                Materials[baseMaterial] = material;
            }

            return material;
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            if (graphic != null) graphic.SetMaterialDirty();
        }
#endif
    }
}
