using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>
    /// What the player feels when something hurts them: the screen's edges flash red, the camera gets a sudden kick and a
    /// sound plays. Goes on the player. Super rats and fire call it, after taking the health themselves.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerHurt : MonoBehaviour
    {
        [Header("Flash")]
        public Color FlashColor = new Color(0.8f, 0.0f, 0.0f, 0.75f);
        [Tooltip("Seconds the red takes to fade away")]
        [Min(0.05f)] public float FlashTime = 0.6f;

        [Header("Kick")]
        [Tooltip("How hard the camera is knocked. The pistol's recoil uses the same kind of shake")]
        [Min(0.0f)] public float KickStrength = 0.18f;
        [Min(0.05f)] public float KickTime = 0.3f;

        [Header("Sound")]
        public SoundEvent HurtSound = new SoundEvent();
        [Tooltip("Fire hurts all the time, so it only flashes, kicks and sounds this often")]
        [Min(0.1f)] public float BurnEvery = 1.0f;

        private static PlayerHurt _instance;

        private CinemachineImpulseSource _impulse;
        private float _builtKick;
        private RawImage _overlay;
        private float _flash;
        private float _nextBurn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _instance = null; }

        private void Awake()
        {
            _instance = this;
            _impulse = gameObject.AddComponent<CinemachineImpulseSource>();
            MakeOverlay();
        }

        /// <summary>A hit, like a rat's bite.</summary>
        public static void Hit()
        {
            if (_instance != null) _instance.Feel();
        }

        /// <summary>Call every frame the player is burning. It reacts every Burn Every seconds.</summary>
        public static void Burn()
        {
            if (_instance == null || Time.time < _instance._nextBurn) return;
            _instance._nextBurn = Time.time + _instance.BurnEvery;
            _instance.Feel();
        }

        private void Feel()
        {
            _flash = 1.0f;

            Vector3 knock = new Vector3(Random.Range(-1.0f, 1.0f), -1.0f, -0.5f).normalized * KickStrength;
            ImpulseShake.Send(_impulse, () => ImpulseShake.Kick(0.12f), KickTime, ref _builtKick, KickTime, knock);

            if (HurtSound != null && HurtSound.IsSet) SoundManager.PlayAt(HurtSound, transform.position + Vector3.up, SoundGroup.Items, this, "Hurt Sound");
        }

        private void Update()
        {
            if (_overlay == null) return;

            _flash = Mathf.MoveTowards(_flash, 0.0f, Time.deltaTime / FlashTime);
            _overlay.enabled = _flash > 0.0f;
            Color color = FlashColor;
            color.a *= _flash;
            _overlay.color = color;
        }

        // its own canvas and a soft red edge made here, so there's nothing to set up in the scene
        private void MakeOverlay()
        {
            GameObject canvasObject = new GameObject("Hurt Flash", typeof(Canvas));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;

            const int size = 128;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x / (size - 1.0f) * 2.0f - 1.0f, dy = y / (size - 1.0f) * 2.0f - 1.0f;
                    float edge = Mathf.InverseLerp(0.35f, 1.15f, Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.SmoothStep(0.0f, 1.0f, edge) * 255.0f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();

            GameObject imageObject = new GameObject("Red", typeof(RawImage));
            imageObject.transform.SetParent(canvasObject.transform, false);
            _overlay = imageObject.GetComponent<RawImage>();
            _overlay.texture = texture;
            _overlay.raycastTarget = false;
            _overlay.enabled = false;
            RectTransform rect = _overlay.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
