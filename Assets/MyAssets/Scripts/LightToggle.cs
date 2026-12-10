using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Turns a lamp on and off: the Light, and the material of its glowing part (swapped between an On and an Off material).
    /// Call TurnOn, TurnOff or Toggle from other scripts or UnityEvents, or turn on Auto Switch to have it go on and off by
    /// itself. Put it on the lamp, e.g. the root of the Industrial Light prefab.
    /// </summary>
    public class LightToggle : MonoBehaviour
    {
        [Tooltip("Whether the lamp is on when the game starts")]
        public bool StartOn = true;

        [Header("Parts")]
        [Tooltip("The light. Found in the children if left empty")]
        public Light Light;
        [Tooltip("The lamp's mesh. Found on this object (or its children) if left empty")]
        public Renderer Renderer;
        [Tooltip("Which of the mesh's materials is the glowing part. 0 is the first, 1 the second")]
        [Min(0)] public int MaterialIndex = 1;
        [Tooltip("The glowing part's material while on. Leave empty to use the material it already has")]
        public Material OnMaterial;
        [Tooltip("The glowing part's material while off, e.g. a plain grey or dark glass")]
        public Material OffMaterial;

        [Header("Auto Switch")]
        [Tooltip("Goes on and off by itself, using the times below")]
        public bool AutoSwitch = false;
        [Tooltip("Seconds it stays on each time, picked between these two")]
        [Min(0.0f)] public float OnTimeMin = 2.0f;
        [Min(0.0f)] public float OnTimeMax = 4.0f;
        [Tooltip("Seconds it stays off each time, picked between these two. Short times make it flicker")]
        [Min(0.0f)] public float OffTimeMin = 0.5f;
        [Min(0.0f)] public float OffTimeMax = 1.0f;

        /// <summary>Whether the lamp is on right now.</summary>
        public bool IsOn { get; private set; }

        private float _switchTimer;

        private void Awake()
        {
            if (Light == null) Light = GetComponentInChildren<Light>(true);
            if (Renderer == null) Renderer = GetComponentInChildren<Renderer>(true);

            // remember the material it came with, so it can go back to it
            if (OnMaterial == null && Renderer != null && MaterialIndex < Renderer.sharedMaterials.Length)
                OnMaterial = Renderer.sharedMaterials[MaterialIndex];

            SetOn(StartOn);
        }

        private void Update()
        {
            if (!AutoSwitch) return;

            _switchTimer -= Time.deltaTime;
            if (_switchTimer <= 0.0f) Toggle();
        }

        public void TurnOn() => SetOn(true);
        public void TurnOff() => SetOn(false);
        public void Toggle() => SetOn(!IsOn);

        /// <summary>Turns the lamp on or off.</summary>
        public void SetOn(bool on)
        {
            IsOn = on;
            _switchTimer = on ? Random.Range(OnTimeMin, Mathf.Max(OnTimeMin, OnTimeMax))
                              : Random.Range(OffTimeMin, Mathf.Max(OffTimeMin, OffTimeMax));

            if (Light != null) Light.enabled = on;

            Material material = on ? OnMaterial : OffMaterial;
            if (Renderer == null || material == null) return;

            // sharedMaterials hands back a copy of the list, so it's changed and put back
            Material[] materials = Renderer.sharedMaterials;
            if (MaterialIndex >= materials.Length)
            {
                Debug.LogWarning("LightToggle: '" + Renderer.name + "' has no material number " + MaterialIndex + ".", this);
                return;
            }

            materials[MaterialIndex] = material;
            Renderer.sharedMaterials = materials;
        }
    }
}
