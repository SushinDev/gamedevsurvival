using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this next to Item on the pistol. Using it fires a bullet (the Bullet Prefab, a PistolBullet) from the barrel
    /// toward the middle of the screen, where the crosshair is. The bullet really travels, at Bullet Speed, so it takes a
    /// moment to get anywhere. It can ricochet off walls, floors and anything else solid, up to Max Ricochets times, with a
    /// sound each time. A ricochet can come back and hit the player, which knocks out all their Health.
    /// A bullet that hits a rat kills it, for the rat's usual Motivation reward. Every shot fired gives Inspiration Per
    /// Shot. It holds Max Ammo shots; once they're gone it only clicks.
    /// The bang is the item's Use sound (in its Item Sound Set), like any other item.
    /// Each shot plays the Muzzle Flash, kicks the gun back in the hand (recoil) and gives the camera a kick.
    /// Once the last shot is gone it turns into the Item's Replacement Prefab (an empty pistol), after the recoil settles.
    /// Thrown, it goes off when it first hits something, wherever the barrel happens to point: one shot, or a random burst.
    /// Automatic keeps it firing while Use is held (an SMG). Infinite Ammo never runs out. Clean Radius makes each shot
    /// wipe the stains where it lands, and Harmless stops shots hurting anything (a cleaning spray).
    /// </summary>
    [RequireComponent(typeof(Item))]
    [DefaultExecutionOrder(1000)] // after PlayerInteraction has placed it in the hand, so the recoil is added on top
    public class Pistol : MonoBehaviour, IUsable, IUseCanMiss, IUseWhileHeld, IPlaysOwnUseSound, ISaveState
    {
        [Header("Ammo")]
        [Tooltip("Shots it holds when bought")]
        [Min(0)] public int MaxAmmo = 6;
        [Tooltip("Seconds between shots, so clicking fast doesn't empty it at once")]
        [Min(0.0f)] public float FireCooldown = 0.35f;
        [Tooltip("Seconds after the last shot before it turns into the Item's Replacement Prefab (the empty pistol), " +
                 "so the recoil and muzzle flash finish first. Stays as it is if the Item has no Replacement Prefab")]
        [Min(0.0f)] public float EmptySwapDelay = 0.4f;
        [Tooltip("Never runs out. Max Ammo doesn't matter then")]
        public bool InfiniteAmmo = false;
        [Tooltip("Keeps firing, every Fire Cooldown, for as long as Use is held down")]
        public bool Automatic = false;

        [Header("Thrown")]
        [Tooltip("When thrown, it fires a bullet the first time it hits something, wherever the barrel points. Once per throw")]
        public bool DischargeWhenThrown = true;
        [Tooltip("Push the gun gets back from the barrel when it goes off on its own, for each shot")]
        public float DischargeKick = 0.5f;
        [Tooltip("Fewest shots it goes off with when it lands. Each landing picks a random number from Min to Max, " +
                 "fired Fire Cooldown apart, wherever the barrel points as it tumbles. 1 and 1 is a single shot")]
        [Min(1)] public int DischargeBurstMin = 1;
        [Tooltip("Most shots it goes off with when it lands")]
        [Min(1)] public int DischargeBurstMax = 1;

        [Header("Cooking Off")]
        [Tooltip("Shortest and longest wait between shots going off by themselves while the gun is on fire, in seconds. " +
                 "An automatic lets off a burst each time, sized like its thrown burst; others a single shot")]
        [Min(0.1f)] public float CookOffMinWait = 2.0f;
        [Min(0.1f)] public float CookOffMaxWait = 3.0f;

        [Header("Bullet")]
        [Tooltip("The bullet that's fired. Needs a PistolBullet. Its look (a mesh, particle trails) is up to you")]
        public PistolBullet BulletPrefab;
        [Tooltip("How fast the bullet flies, in meters per second. Slow enough to see and to spread the bounces out: " +
                 "at 15, three bounces around a small room take about a second")]
        [Min(0.1f)] public float BulletSpeed = 15.0f;
        [Tooltip("How far a bullet can travel in all, bounces included, before it's gone")]
        public float Range = 40.0f;
        [Tooltip("How much gravity pulls the bullet down as it flies, so it arcs. 0 flies straight, 1 is normal gravity")]
        [Min(0.0f)] public float BulletGravity = 0.0f;
        [Tooltip("How far each shot can stray from where it's aimed, in degrees, at random. 0 is dead on")]
        [Range(0.0f, 10.0f)] public float SpreadAngle = 0.25f;
        [Tooltip("How wide the bullet counts as when hitting rats, items and other loose things, in metres, so near misses still hit. " +
                 "Walls, floors and the player only count where the bullet's exact centre goes, so ricochets stay sharp")]
        [Min(0.0f)] public float HitWidth = 0.25f;
        [Tooltip("Most times one bullet can bounce off surfaces")]
        [Min(0)] public int MaxRicochets = 3;
        [Tooltip("Chance (0 to 1) that the bullet bounces each time it hits a surface, rather than stopping there")]
        [Range(0.0f, 1.0f)] public float RicochetChance = 0.75f;
        [Tooltip("How much the direction of each bounce is randomised, in degrees. 0 is a perfect mirror bounce")]
        [Range(0.0f, 45.0f)] public float RicochetScatter = 8.0f;
        [Tooltip("Push given to loose things it hits, like items and dead rats")]
        public float HitForce = 6.0f;

        [Header("Cleaning")]
        [Tooltip("Above 0, each shot cleans every stain within this many metres of where it lands, with a sparkle")]
        [Min(0.0f)] public float CleanRadius = 0.0f;
        [Tooltip("Motivation the player gets for each shot that cleans something. Nothing for missing")]
        public float MotivationPerClean = 0.0f;
        [Tooltip("Shots don't kill rats, hurt the player, break or push items, or make sparks and ricochet sounds. " +
                 "They just stop at the first thing they meet (and clean there, with a Clean Radius)")]
        public bool Harmless = false;

        [Header("Damage")]
        [Tooltip("Health the player loses when a ricochet hits them. 100 or more knocks them out (they pass out)")]
        public float PlayerDamage = 100.0f;
        [Tooltip("Whether the bullet can hit the player before it has bounced at all. Off, so you can't shoot yourself directly")]
        public bool CanHitPlayerBeforeRicochet = false;
        [Tooltip("Inspiration the player gets when a bullet hits them and knocks them out. 0 for none")]
        public float KnockoutInspiration = 100.0f;

        [Header("Rewards")]
        [Tooltip("Inspiration the player gets for every shot fired")]
        public float InspirationPerShot = 3.0f;
        [Tooltip("The Inspiration popup for each shot makes no sound. For automatic guns, where it would play many times a second")]
        public bool SilentShotPopup = false;
        [Tooltip("Optional extra Inspiration for killing a rat with a shot, on top of the rat's own Motivation reward. 0 for none")]
        public float KillInspiration = 0.0f;

        [Header("Look")]
        [Tooltip("Where the bullet starts, at the end of the barrel, pointing out of it. Uses the pistol's own position if left empty")]
        public Transform Muzzle;
        [Tooltip("Played each time a bullet actually leaves the gun (not on an empty click). Uses a Particle System on the Muzzle if left empty")]
        public ParticleSystem MuzzleFlash;
        [Tooltip("Optional. Spawned where the bullet hits each surface, like sparks. Destroyed after 2 seconds")]
        public GameObject ImpactEffect;
        [Tooltip("Brightness of the flash at the barrel. 0 for none")]
        public float FlashIntensity = 3.0f;
        public Color FlashColor = new Color(1.0f, 0.8f, 0.4f, 1.0f);

        [Header("Recoil")]
        [Tooltip("How far the gun jumps back toward the player on a shot, in meters")]
        public float RecoilKickBack = 0.06f;
        [Tooltip("How far it jumps up, in meters")]
        public float RecoilKickUp = 0.015f;
        [Tooltip("How far the barrel tips up, in degrees")]
        public float RecoilAngle = 18.0f;
        [Tooltip("The point it tips around, in the pistol's own space. Somewhere in the grip looks right")]
        public Vector3 RecoilPivot = new Vector3(0.0f, -0.05f, -0.03f);
        [Tooltip("Seconds the snap back takes. Very short")]
        [Min(0.001f)] public float RecoilSnapTime = 0.025f;
        [Tooltip("Seconds it takes to ease back into the resting position")]
        [Min(0.01f)] public float RecoilReturnTime = 0.22f;

        [Header("Screen Shake")]
        [Tooltip("Sends the camera kick. Added for you if left empty. The player camera's Cinemachine Impulse Listener feels it")]
        public CinemachineImpulseSource ShotShake;
        [Tooltip("How hard the camera kicks on a shot (about meters of push). 0 for none")]
        [Min(0.0f)] public float ShakeForce = 0.04f;
        [Tooltip("Seconds the kick lasts, push and settle together")]
        [Min(0.01f)] public float ShakeDuration = 0.18f;
        [Tooltip("How much of the kick (0 to 1) is the push. Small is a sharp snap, then a slower settle")]
        [Range(0.01f, 0.9f)] public float ShakeSnap = 0.12f;

        [Header("Sounds")]
        [Tooltip("Plays every time the bullet hits a wall, floor or anything else solid, whether it bounces off or stops there")]
        public SoundEvent RicochetSound;
        [Tooltip("Optional. Plays only when the bullet hits an item (a rat counts), something loose, or the player, which is where it ends")]
        public SoundEvent HitSound;
        [Tooltip("Plays from the pistol when it's out of ammo")]
        public SoundEvent EmptySound;
        [Tooltip("The item's Use sound is a loop, like an automatic gun firing. It starts with the first shot and stops as soon as " +
                 "Use is let go, the ammo runs out or it leaves the hand, instead of playing once per shot. Thrown bursts loop it too")]
        public bool LoopUseSound = false;
        [Tooltip("Plays the loop, from the gun. Added for you if left empty")]
        public AudioSource LoopAudio;

        /// <summary>Shots left.</summary>
        public int Ammo { get; private set; }

        public bool LastUseWorked { get; private set; }
        /// <summary>Greys Use out on the prompt once it's empty.</summary>
        public bool CanUseNow => InfiniteAmmo || Ammo > 0;

        public bool UseWhileHeld => Automatic;

        public bool PlaysOwnUseSound => LoopUseSound;

        private float _nextShotTime;
        private float _recoilStart = -100.0f;
        private float _swapAt = -1.0f; // when it turns into the empty pistol, or -1 for not yet
        private bool _armed;           // thrown, and hasn't hit anything yet
        private Coroutine _burst;      // going off on its own after landing, or cooking off
        private float _cookAt = -1.0f; // when it next cooks off, or -1 while it isn't on fire
        private int _useFrame = -1;    // the last frame OnUse was called, so the loop stops the frame Use is let go
        private bool _looping;
        private float _builtShake = float.NaN;
        private Item _item;
        private static readonly RaycastHit[] _aimHits = new RaycastHit[16];

        private void Awake()
        {
            _item = GetComponent<Item>();
            Ammo = MaxAmmo;
            if (Ammo <= 0 && !InfiniteAmmo) _swapAt = 0.0f;
            if (MuzzleFlash == null && Muzzle != null) MuzzleFlash = Muzzle.GetComponentInChildren<ParticleSystem>(true);
        }

        private void OnEnable()
        {
            _item.OnThrown += HandleThrown;
            _item.OnGrabbed += HandleGrabbed;
        }

        private void OnDisable()
        {
            _item.OnThrown -= HandleThrown;
            _item.OnGrabbed -= HandleGrabbed;
            StopFiringLoop();
        }

        string ISaveState.SaveState() => Ammo.ToString();

        void ISaveState.LoadState(string state)
        {
            if (int.TryParse(state, out int ammo)) Ammo = Mathf.Clamp(ammo, 0, MaxAmmo);
            _swapAt = Ammo <= 0 && !InfiniteAmmo ? 0.0f : -1.0f;
        }

        /// <summary>Puts shots back in, up to Max Ammo. For ammo pickups later on.</summary>
        public void Reload(int shots)
        {
            Ammo = Mathf.Clamp(Ammo + shots, 0, MaxAmmo);
            if (Ammo > 0) _swapAt = -1.0f;
        }

        private void HandleThrown(Vector3 velocity) => _armed = DischargeWhenThrown;
        private void HandleGrabbed()
        {
            _armed = false;
            // picked back up mid burst: it stops going off
            if (_burst != null) { StopCoroutine(_burst); _burst = null; }
            StopFiringLoop();
        }

        private void Update()
        {
            CookOff();

            // out of shots: becomes the empty pistol (not while stored in a crate, which would drop it out)
            if (_swapAt < 0.0f || Ammo > 0 || InfiniteAmmo || Time.time < _swapAt) return;
            if (_item.ReplacementPrefab == null || _item.InContainer) return;

            _swapAt = -1.0f;
            _item.SwapFor(_item.ReplacementPrefab);
        }

        // on fire with rounds left, it goes off by itself now and then, in the hand or not. not the cleaning spray
        private void CookOff()
        {
            if (Harmless || _item.InContainer || !TryGetComponent(out Burning fire) || !fire.enabled)
            {
                _cookAt = -1.0f;
                return;
            }

            if (_cookAt < 0.0f) _cookAt = Time.time + Random.Range(CookOffMinWait, Mathf.Max(CookOffMinWait, CookOffMaxWait));
            if (Time.time < _cookAt || _burst != null || (Ammo <= 0 && !InfiniteAmmo)) return;

            _cookAt = Time.time + Random.Range(CookOffMinWait, Mathf.Max(CookOffMinWait, CookOffMaxWait));
            _burst = StartCoroutine(Discharge(Automatic ? BurstSize() : 1, true));
        }

        public void OnUse(PlayerStats user)
        {
            _useFrame = Time.frameCount;
            LastUseWorked = false;
            if (Time.time < _nextShotTime) return;
            _nextShotTime = Time.time + FireCooldown;

            if (Ammo <= 0 && !InfiniteAmmo)
            {
                if (EmptySound != null) SoundManager.PlayAt(EmptySound, transform.position, SoundGroup.Items, this, "Pistol > Empty Sound");
                return;
            }

            Camera cam = Camera.main;
            if (cam == null) return;

            if (!InfiniteAmmo) Ammo--;
            LastUseWorked = true;
            if (LoopUseSound) StartFiringLoop();

            if (user != null && InspirationPerShot != 0.0f)
            {
                float before = user.Inspiration;
                user.AddInspiration(InspirationPerShot);
                StatChangePopup.ShowSince(user, StatType.Inspiration, before, true, SilentShotPopup);
            }

            if (Fire(cam.transform.position, cam.transform.forward, user))
            {
                _recoilStart = Time.time;
                Kick();
            }

            if (Ammo <= 0 && !InfiniteAmmo)
            {
                _swapAt = Time.time + EmptySwapDelay;
                StopFiringLoop();
            }
        }

        // ---------- the firing loop ----------

        private void StartFiringLoop()
        {
            if (LoopAudio == null)
            {
                LoopAudio = gameObject.AddComponent<AudioSource>();
                LoopAudio.playOnAwake = false;
                LoopAudio.spatialBlend = 1.0f;
                SoundManager.Route(LoopAudio, SoundGroup.Items);
            }

            SoundEvent sound = _item.FindOrReport(ItemSound.Use);
            if (sound != null) _looping = SoundManager.StartLoop(LoopAudio, sound, this, "Item Sounds > Use (loop)");
        }

        private void StopFiringLoop()
        {
            if (!_looping) return;
            _looping = false;
            SoundManager.StopLoop(LoopAudio);
        }

        // ---------- the shot ----------

        // returns whether a bullet was actually fired
        private bool Fire(Vector3 eye, Vector3 forward, PlayerStats shooter)
        {
            Transform player = shooter != null ? shooter.transform : null;

            // what the crosshair is on, so the bullet leaving the barrel (a little off to the side) still goes there
            Vector3 aimPoint = eye + forward * Range;
            int count = Physics.RaycastNonAlloc(eye, forward, _aimHits, Range, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Transform hit = _aimHits[i].collider.transform;
                if (hit.IsChildOf(transform) || (player != null && hit.IsChildOf(player))) continue;
                if (_aimHits[i].distance < nearest)
                {
                    nearest = _aimHits[i].distance;
                    aimPoint = _aimHits[i].point;
                }
            }

            // from the barrel, unless the barrel is poking through a wall, then from the eye
            Vector3 start = Muzzle != null ? Muzzle.position : transform.position;
            if (Physics.Linecast(eye, start, out RaycastHit blocked, ~0, QueryTriggerInteraction.Ignore) &&
                !blocked.collider.transform.IsChildOf(transform) && (player == null || !blocked.collider.transform.IsChildOf(player)))
            {
                start = eye;
            }

            Vector3 direction = aimPoint - start;
            if (direction.sqrMagnitude < 0.0001f) direction = forward;

            return Launch(start, direction, shooter);
        }

        // sends a bullet off from start with the flash. False if there's no bullet to fire
        private bool Launch(Vector3 start, Vector3 direction, PlayerStats shooter)
        {
            if (BulletPrefab == null)
            {
                Debug.LogWarning("Pistol: no Bullet Prefab assigned, so nothing was fired.", this);
                return false;
            }

            // strays a little off the aim, a random way round
            if (SpreadAngle > 0.0f)
            {
                Vector3 side = Vector3.Cross(direction, Random.onUnitSphere);
                if (side.sqrMagnitude > 0.0001f) direction = Quaternion.AngleAxis(Random.Range(0.0f, SpreadAngle), side) * direction;
            }

            PistolBullet bullet = Instantiate(BulletPrefab, start, Quaternion.LookRotation(direction));
            bullet.Launch(this, direction, shooter);

            if (MuzzleFlash != null)
            {
                // restarted, so shots close together each get their own flash
                MuzzleFlash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                MuzzleFlash.Play(true);
            }
            if (FlashIntensity > 0.0f) StartCoroutine(Flash(start));
            return true;
        }

        // ---------- thrown: goes off on the first thing it hits ----------

        private void OnCollisionEnter(Collision collision)
        {
            if (!_armed || _item.IsHeld) return;
            _armed = false;
            if (Ammo <= 0 && !InfiniteAmmo) return;

            if (_burst != null) StopCoroutine(_burst);
            _burst = StartCoroutine(Discharge(BurstSize(), false));
        }

        private int BurstSize()
        {
            int min = Mathf.Max(1, DischargeBurstMin);
            return Random.Range(min, Mathf.Max(min, DischargeBurstMax) + 1);
        }

        // shots on its own, Fire Cooldown apart. stops early if it runs dry, or (after a throw) is picked up
        private IEnumerator Discharge(int shots, bool evenIfHeld)
        {
            for (int i = 0; i < shots; i++)
            {
                if (i > 0) yield return new WaitForSeconds(Mathf.Max(0.02f, FireCooldown));
                if ((_item.IsHeld && !evenIfHeld) || (Ammo <= 0 && !InfiniteAmmo)) break;
                DischargeOnce();
            }
            _burst = null;
            StopFiringLoop();
        }

        private void DischargeOnce()
        {
            Vector3 direction = Muzzle != null ? Muzzle.forward : transform.forward;
            Vector3 start = Muzzle != null ? Muzzle.position : transform.position;

            // the barrel poking into what it landed on: start inside the gun instead, so the bullet hits that surface
            if (Physics.Linecast(transform.position, start, out RaycastHit blocked, ~0, QueryTriggerInteraction.Ignore) &&
                !blocked.collider.transform.IsChildOf(transform))
            {
                start = transform.position;
            }

            if (!Launch(start, direction, null)) return;
            // nobody used it, so the bang (the item's Use sound) is played here, from where it lies
            if (LoopUseSound) StartFiringLoop();
            else _item.PlaySoundHere(ItemSound.Use);
            if (!InfiniteAmmo) Ammo--;
            if (Ammo <= 0 && !InfiniteAmmo) _swapAt = Time.time + EmptySwapDelay;

            // kicks in the hand like any shot
            if (_item.IsHeld)
            {
                _recoilStart = Time.time;
                Kick();
            }

            Rigidbody body = GetComponent<Rigidbody>();
            if (body != null && !body.isKinematic && DischargeKick != 0.0f)
                body.AddForceAtPosition(-direction * DischargeKick, start, ForceMode.Impulse);
        }

        // ---------- recoil and camera kick ----------

        // added on top of where PlayerInteraction put it this frame
        private void LateUpdate()
        {
            // Use let go (it's called every frame while held down), or the gun dropped: the firing loop stops
            if (_looping && _burst == null && _useFrame < Time.frameCount) StopFiringLoop();

            if (!_item.IsHeld) return;

            float since = Time.time - _recoilStart;
            if (since < 0.0f || since > RecoilSnapTime + RecoilReturnTime) return;

            // snaps out, then eases back in
            float amount = since < RecoilSnapTime
                ? Mathf.SmoothStep(0.0f, 1.0f, since / RecoilSnapTime)
                : Mathf.SmoothStep(1.0f, 0.0f, (since - RecoilSnapTime) / RecoilReturnTime);

            Quaternion rest = transform.localRotation;
            Quaternion tip = Quaternion.Euler(-RecoilAngle * amount, 0.0f, 0.0f);

            // tipping around the pivot rather than the pistol's middle: the pivot stays put
            Vector3 pivotOffset = rest * Vector3.Scale(RecoilPivot, transform.localScale);
            Vector3 swing = pivotOffset - rest * tip * Vector3.Scale(RecoilPivot, transform.localScale);

            transform.localRotation = rest * tip;
            transform.localPosition += swing + new Vector3(0.0f, RecoilKickUp, -RecoilKickBack) * amount;
        }

        // a sharp kick up and back, felt through the player camera
        private void Kick()
        {
            if (ShakeForce <= 0.0f) return;
            if (ShotShake == null && !TryGetComponent(out ShotShake)) ShotShake = gameObject.AddComponent<CinemachineImpulseSource>();

            // the listener reads it in camera space: up, and a little back
            Vector3 direction = new Vector3(0.0f, 1.0f, -0.4f).normalized;
            ImpulseShake.Send(ShotShake, () => ImpulseShake.Kick(ShakeSnap), ShakeDuration,
                              ref _builtShake, ShakeDuration * 1000.0f + ShakeSnap, direction * ShakeForce);
        }

        private IEnumerator Flash(Vector3 at)
        {
            GameObject flashObject = new GameObject("Muzzle Flash");
            flashObject.transform.position = at;
            Light flash = flashObject.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.range = 4.0f;
            flash.color = FlashColor;
            flash.shadows = LightShadows.None;
            Destroy(flashObject, 0.5f); // in case the pistol is swapped or destroyed mid-flash

            const float time = 0.08f;
            for (float t = 0.0f; t < time; t += Time.deltaTime)
            {
                flash.intensity = FlashIntensity * (1.0f - t / time);
                yield return null;
            }

            Destroy(flashObject);
        }
    }
}
