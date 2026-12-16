using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// A pistol's bullet in flight. The Pistol spawns it (its Bullet Prefab, which carries this) and it flies on its own:
    /// each frame it moves forward and checks what's in the way, so it can't skip through walls however fast it goes.
    /// It bounces off surfaces (a ricochet sound each time) until it runs out of ricochets, stops in something, or hits a
    /// rat or the player, whatever happens to be there when it arrives. It stops while the game is paused.
    /// The look is up to the prefab: a bullet mesh, particle trails and so on. When it's done, its particle systems stop
    /// emitting and their particles fade out before it's removed.
    /// </summary>
    public class PistolBullet : MonoBehaviour
    {
        [Tooltip("Optional. The visible bullet, hidden as soon as it's done. Particle trails are left to fade out on their own")]
        public GameObject Visual;

        // all copied from the pistol at launch, so the bullet carries on even if the pistol is thrown or destroyed
        private float _speed, _range, _ricochetChance, _scatter, _hitForce, _playerDamage, _killInspiration, _knockoutInspiration, _hitRadius;
        private float _cleanRadius, _motivationPerClean, _gravity;
        private bool _harmless;
        private int _ricochetsLeft;
        private bool _canHitPlayerYet;
        private GameObject _impactEffect;
        private SoundEvent _ricochetSound, _hitSound;
        private Transform _player, _pistol;
        private PlayerStats _shooter;
        private Object _context;

        private Vector3 _direction;
        private float _travelled;
        private bool _done;

        private static readonly RaycastHit[] _hits = new RaycastHit[16];

        /// <summary>Sends the bullet off from where it is, heading in direction. Called by the Pistol.</summary>
        public void Launch(Pistol pistol, Vector3 direction, PlayerStats shooter) => Launch(pistol, direction, shooter, pistol.transform);

        /// <summary>
        /// Same, for something firing with a pistol's settings without being that pistol, like the roomba's sprayer using the
        /// Cleaning Spray's. firedFrom is what the bullet can't hit on the way out.
        /// </summary>
        public void Launch(Pistol pistol, Vector3 direction, PlayerStats shooter, Transform firedFrom)
        {
            _speed = Mathf.Max(0.1f, pistol.BulletSpeed);
            _range = pistol.Range;
            _ricochetsLeft = pistol.MaxRicochets;
            _ricochetChance = pistol.RicochetChance;
            _scatter = pistol.RicochetScatter;
            _hitRadius = pistol.HitWidth * 0.5f;
            _hitForce = pistol.HitForce;
            _playerDamage = pistol.PlayerDamage;
            _killInspiration = pistol.KillInspiration;
            _knockoutInspiration = pistol.KnockoutInspiration;
            _canHitPlayerYet = pistol.CanHitPlayerBeforeRicochet;
            _impactEffect = pistol.ImpactEffect;
            _ricochetSound = pistol.RicochetSound;
            _hitSound = pistol.HitSound;
            _cleanRadius = pistol.CleanRadius;
            _motivationPerClean = pistol.MotivationPerClean;
            _harmless = pistol.Harmless;
            _gravity = pistol.BulletGravity;
            _pistol = firedFrom;
            _context = pistol;

            _shooter = shooter;
            _player = shooter != null ? shooter.transform : null;

            _direction = direction.normalized;
            transform.rotation = Quaternion.LookRotation(_direction);
        }

        private void Update()
        {
            if (_done) return;

            // gravity bends the path down a little each frame, so it arcs
            if (_gravity > 0.0f)
            {
                Vector3 velocity = _direction * _speed + Physics.gravity * (_gravity * Time.deltaTime);
                _speed = Mathf.Max(0.1f, velocity.magnitude);
                _direction = velocity.normalized;
                transform.rotation = Quaternion.LookRotation(_direction);
            }

            float step = _speed * Time.deltaTime;

            // a bounce uses up the rest of the frame's travel, so a corner can't take several bounces in one frame
            if (FindHit(transform.position, _direction, step, out RaycastHit hit))
            {
                _travelled += hit.distance;
                transform.position = hit.point;
                Hit(hit);
            }
            else
            {
                transform.position += _direction * step;
                _travelled += step;
            }

            if (!_done && _travelled >= _range) Finish();
        }

        private void Hit(RaycastHit hit)
        {
            if (_cleanRadius > 0.0f) Clean(hit);

            // a cleaning spray: it just stops where it lands
            if (_harmless)
            {
                Finish();
                return;
            }

            // the player: a ricochet coming back
            PlayerStats hitPlayer = hit.collider.GetComponentInParent<PlayerStats>();
            if (hitPlayer != null)
            {
                bool wasUp = hitPlayer.Health > 0.0f;
                hitPlayer.AddHealth(-_playerDamage);

                // knocked out by their own bullet: a moment of clarity
                if (wasUp && hitPlayer.Health <= 0.0f && _knockoutInspiration != 0.0f)
                {
                    float before = hitPlayer.Inspiration;
                    hitPlayer.AddInspiration(_knockoutInspiration);
                    StatChangePopup.ShowSince(hitPlayer, StatType.Inspiration, before, true);
                }
                if (_hitSound != null && _hitSound.IsSet) PlaySound(_hitSound, hit.point, "Hit Sound");
                Finish();
                return;
            }

            // a living rat: dead, for the rat's own kill reward
            CritterBrain rat = hit.collider.GetComponentInParent<CritterBrain>();
            if (rat != null && !rat.IsDead)
            {
                rat.Die(_direction * _hitForce * 0.5f, true);
                if (_shooter != null && _killInspiration != 0.0f)
                {
                    float before = _shooter.Inspiration;
                    _shooter.AddInspiration(_killInspiration);
                    StatChangePopup.ShowSince(_shooter, StatType.Inspiration, before, true);
                }
                if (_hitSound != null && _hitSound.IsSet) PlaySound(_hitSound, hit.point, "Hit Sound");
                Finish();
                return;
            }

            // an item (or anything else loose): knocked about, and the bullet ends there
            Rigidbody body = hit.rigidbody;
            Item item = hit.collider.GetComponentInParent<Item>();
            if (item != null || (body != null && !body.isKinematic))
            {
                // small things like food and poop break: become their bitten or leftover version, which takes the push
                if (item != null && item.BreaksWhenShot)
                {
                    Item broken = item.BreakFromShot();
                    body = broken != null ? broken.GetComponent<Rigidbody>() : null;
                }

                if (body != null && !body.isKinematic) body.AddForceAtPosition(_direction * _hitForce, hit.point, ForceMode.Impulse);
                if (_hitSound != null && _hitSound.IsSet) PlaySound(_hitSound, hit.point, "Hit Sound");
                Finish();
                return;
            }

            // a wall, floor or anything else solid: sparks and the ricochet sound, then it stops in it or bounces off
            if (_impactEffect != null)
            {
                GameObject effect = Instantiate(_impactEffect, hit.point, Quaternion.LookRotation(hit.normal));
                Destroy(effect, 2.0f);
            }

            PlaySound(_ricochetSound, hit.point, "Ricochet Sound");

            if (_ricochetsLeft <= 0 || Random.value > _ricochetChance)
            {
                Finish();
                return;
            }

            _ricochetsLeft--;
            _canHitPlayerYet = true;

            Vector3 reflected = Vector3.Reflect(_direction, hit.normal);
            if (_scatter > 0.0f) reflected = Quaternion.AngleAxis(Random.Range(-_scatter, _scatter), Random.onUnitSphere) * reflected;
            // never back into the surface it just left
            if (Vector3.Dot(reflected, hit.normal) < 0.05f) reflected = (Vector3.ProjectOnPlane(reflected, hit.normal).normalized + hit.normal * 0.1f);

            _direction = reflected.normalized;
            transform.position = hit.point + hit.normal * 0.01f;
            transform.rotation = Quaternion.LookRotation(_direction);
        }

        // wipes the stains around where it landed, on surfaces facing the same way, like a paper towel would
        private void Clean(RaycastHit hit)
        {
            FireSystem.Douse(hit.point, _cleanRadius);
            if (DecalAnchor.CleanNear(hit.point, hit.normal, _cleanRadius) == 0) return;
            PlaytestLog.Count("Cleaned stains by shooting them");
            if (_shooter != null && _motivationPerClean != 0.0f) _shooter.AddMotivation(_motivationPerClean);
        }

        // the nearest solid thing in the way, skipping the pistol, held items, and the player until the first bounce
        private bool FindHit(Vector3 origin, Vector3 direction, float distance, out RaycastHit found)
        {
            found = default;
            int count = Physics.RaycastNonAlloc(origin, direction, _hits, distance, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _hits[i];
                if (hit.distance >= best) continue;
                if (_pistol != null && hit.collider.transform.IsChildOf(_pistol)) continue;
                if (_player != null && hit.collider.transform.IsChildOf(_player) && !_canHitPlayerYet) continue;

                Item item = hit.collider.GetComponentInParent<Item>();
                if (item != null && item.IsHeld) continue;

                best = hit.distance;
                found = hit;
            }

            // a wider sweep, only for things worth hitting (rats, items, loose things), so near misses still count.
            // anything solid nearer along the way (a wall) still wins, so it can't hit through walls
            if (_hitRadius > 0.0f)
            {
                count = Physics.SphereCastNonAlloc(origin, _hitRadius, direction, _hits, distance, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    RaycastHit hit = _hits[i];
                    if (hit.distance >= best || !IsTarget(hit.collider)) continue;

                    // already touching where the sweep starts (like right after a bounce): it hits where the bullet is
                    if (hit.distance <= 0.0f && hit.point == Vector3.zero)
                    {
                        hit.point = origin;
                        hit.normal = -direction;
                    }

                    best = hit.distance;
                    found = hit;
                }
            }

            return best < float.MaxValue;
        }

        // rats, items and other loose things, but not the pistol, held items or the player
        private bool IsTarget(Collider collider)
        {
            Transform hit = collider.transform;
            if (_pistol != null && hit.IsChildOf(_pistol)) return false;
            if (_player != null && hit.IsChildOf(_player)) return false;
            if (collider.GetComponentInParent<PlayerStats>() != null) return false;

            CritterBrain rat = collider.GetComponentInParent<CritterBrain>();
            if (rat != null && !rat.IsDead) return true;

            Item item = collider.GetComponentInParent<Item>();
            if (item != null) return !item.IsHeld;

            return collider.attachedRigidbody != null && !collider.attachedRigidbody.isKinematic;
        }

        private void PlaySound(SoundEvent sound, Vector3 at, string label)
        {
            if (sound != null) SoundManager.PlayAt(sound, at, SoundGroup.Items, _context != null ? _context : this, "Pistol > " + label);
        }

        // hides the bullet and lets its trail fade before removing it
        private void Finish()
        {
            if (_done) return;
            _done = true;

            if (Visual != null) Visual.SetActive(false);

            float longest = 0.0f;
            foreach (ParticleSystem particles in GetComponentsInChildren<ParticleSystem>())
            {
                particles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                longest = Mathf.Max(longest, particles.main.startLifetime.constantMax);
            }

            Destroy(gameObject, longest + 0.1f);
        }
    }
}
