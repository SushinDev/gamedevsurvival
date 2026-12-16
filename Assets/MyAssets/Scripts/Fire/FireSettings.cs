using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Everything about how fire behaves, in Resources/FireSettings. Change it there; nothing has to be set up in the scene.
    /// </summary>
    [CreateAssetMenu(fileName = "FireSettings", menuName = "Game/Fire Settings")]
    public class FireSettings : ScriptableObject
    {
        [Header("Burning Things")]
        [Tooltip("Seconds an item burns. After that, one that Can Be Bagged is destroyed")]
        [Min(0.1f)] public float ItemBurnTime = 15.0f;
        [Tooltip("Most items that can be on fire at once")]
        [Min(1)] public int MaxBurningItems = 12;

        [Header("Spreading")]
        [Tooltip("Things this close to a burning item catch straight away, in metres")]
        [Min(0.0f)] public float TouchDistance = 0.05f;
        [Tooltip("Fire can jump this far to another item, in metres. Walls block it")]
        [Min(0.0f)] public float JumpDistance = 0.75f;
        [Tooltip("Chance each second that fire jumps to a given item in range")]
        [Range(0.0f, 1.0f)] public float JumpChancePerSecond = 0.2f;

        [Header("Burning Fuel")]
        [Tooltip("Seconds a splash of fuel burns before it turns into a burn mark")]
        [Min(0.1f)] public float FuelBurnTime = 15.0f;
        [Tooltip("Most splashes of fuel burning at once. The oldest burns out early past this")]
        [Min(1)] public int MaxFuelDecals = 60;
        [Tooltip("How far the flames on a splash of fuel reach out from the surface, in metres")]
        [Min(0.0f)] public float FuelFlameHeight = 0.3f;

        [Header("Decal Spacing")]
        [Tooltip("No two splashes of burning fuel closer than this on one surface, in metres. Spraying near one tops it up")]
        [Min(0.0f)] public float FuelSpacing = 0.65f;
        [Tooltip("No new burn mark this close to one already there, in metres")]
        [Min(0.0f)] public float BurnMarkSpacing = 0.7f;

        [Header("Player")]
        [Tooltip("Health lost per second while touching fire or holding something on fire. Several fires don't add up")]
        [Min(0.0f)] public float PlayerDamagePerSecond = 5.0f;

        [Header("Prefabs")]
        [Tooltip("Shrinks or grows the fire prefab. The big fire is a few metres across at 1")]
        [Min(0.01f)] public float FlamesScale = 0.3f;
        [Tooltip("Fire put on anything burning, standing on its origin")]
        public ParticleSystem FlamesPrefab;
        [Tooltip("The dirty black mark left by burnt fuel and burnt-up items")]
        public GameObject BurnMarkPrefab;
        [Tooltip("Each new burn mark gets one of these at random, for variety. Empty uses the prefab's own")]
        public Material[] BurnMarkMaterials = new Material[0];
        [Tooltip("Most burn marks at once. The oldest is removed past this")]
        [Min(1)] public int MaxBurnMarks = 150;

        [Header("Sounds")]
        [Tooltip("Loops at the nearest fire")]
        public SoundEvent BurningLoop;
        [Tooltip("Plays when an item catches fire")]
        public SoundEvent IgniteSound;
    }
}
