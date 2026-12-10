using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Makes still water look like it's moving, for next to nothing: it slowly slides the material's textures (its normal map
    /// and base map) across the surface, with a gentle back-and-forth sway on top. Works with the regular URP Lit shader,
    /// no special water shader needed. Put it on the water object. The material asset itself is never changed.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public class WaterRipple : MonoBehaviour
    {
        private static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");

        [Tooltip("How fast the texture drifts across the surface, in texture widths per second, on each axis")]
        public Vector2 DriftSpeed = new Vector2(0.03f, 0.015f);
        [Tooltip("How far the texture sways back and forth on top of the drift, in texture widths. 0 = no sway")]
        [Min(0.0f)] public float SwayAmount = 0.02f;
        [Tooltip("How many back-and-forth sways per second")]
        [Min(0.0f)] public float SwaySpeed = 0.4f;

        private Renderer _renderer;
        private MaterialPropertyBlock _block;
        private Vector4 _baseTiling;

        private void Awake()
        {
            _renderer = GetComponent<Renderer>();
            _block = new MaterialPropertyBlock();

            // start from the tiling and offset set on the material
            Material material = _renderer.sharedMaterial;
            _baseTiling = material != null && material.HasProperty(BaseMapST)
                ? material.GetVector(BaseMapST)
                : new Vector4(1.0f, 1.0f, 0.0f, 0.0f);
        }

        private void Update()
        {
            float t = Time.time;
            float sway = t * SwaySpeed * Mathf.PI * 2.0f;

            // the two axes sway at slightly different rates so it never looks like it's going back and forth on a line
            Vector2 offset = DriftSpeed * t + new Vector2(Mathf.Sin(sway), Mathf.Sin(sway * 0.77f + 1.3f)) * SwayAmount;
            offset.x = Mathf.Repeat(offset.x, 1.0f);
            offset.y = Mathf.Repeat(offset.y, 1.0f);

            _renderer.GetPropertyBlock(_block);
            _block.SetVector(BaseMapST, new Vector4(_baseTiling.x, _baseTiling.y, _baseTiling.z + offset.x, _baseTiling.w + offset.y));
            _renderer.SetPropertyBlock(_block);
        }

        private void OnDisable()
        {
            if (_renderer != null) _renderer.SetPropertyBlock(null);
        }
    }
}
