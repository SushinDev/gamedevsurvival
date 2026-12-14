using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// The spray bottle on top of the roomba. Every so often, if there's a stain on a wall or the ceiling in range that it
    /// can see, it turns to it and fires one shot of the Cleaning Spray at it. Floor stains are left for the roomba itself.
    /// The shot uses the Cleaning Spray's settings (its bullet, speed, range and clean radius), so tuning the spray tunes this.
    /// </summary>
    [RequireComponent(typeof(Item))]
    public class RoombaSprayer : MonoBehaviour
    {
        [Tooltip("The Cleaning Spray prefab. Its shot, speed, range and clean radius are used for each spray")]
        public Pistol SprayTemplate;
        [Tooltip("The part that turns to aim, with the bottle on it")]
        public Transform Turret;
        [Tooltip("Where the shot comes out. On the turret")]
        public Transform Muzzle;
        [Tooltip("Optional. Played at the muzzle when it fires")]
        public ParticleSystem MuzzleFlash;

        [Header("Spraying")]
        [Tooltip("Seconds between sprays")]
        [Min(0.5f)] public float Interval = 10.0f;
        [Tooltip("How far away a stain can be. Kept under the Cleaning Spray's Range so the shot gets there")]
        [Min(0.5f)] public float SprayRange = 3.0f;
        [Tooltip("Seconds it spends turning to the stain before it fires")]
        [Min(0.0f)] public float AimTime = 0.5f;
        [Tooltip("Stains flatter than this (1 is a flat floor) are on the floor and left alone")]
        [Range(0.0f, 1.0f)] public float FloorFlatness = 0.7f;

        private Item _item;
        private CritterMover _mover;
        private float _nextSpray;
        private DecalAnchor _target;
        private float _aimTimer;
        private Quaternion _restRotation;

        private void Awake()
        {
            _item = GetComponent<Item>();
            _mover = GetComponent<CritterMover>();
            if (Turret != null) _restRotation = Turret.localRotation;
            _nextSpray = Time.time + Interval;
        }

        private void Update()
        {
            if (SprayTemplate == null || Muzzle == null) return;

            // only while it's down on its wheels
            bool active = !_item.IsHeld && (_mover == null || _mover.CanAct);
            if (!active)
            {
                _target = null;
                return;
            }

            if (_target == null)
            {
                RelaxTurret();
                if (Time.time < _nextSpray) return;
                _target = FindTarget();
                // nothing to spray: look again in a second rather than waiting the full interval
                if (_target == null) { _nextSpray = Time.time + 1.0f; return; }
                _aimTimer = 0.0f;
            }

            Vector3 aimPoint = _target.transform.position + _target.Normal * 0.02f;
            Vector3 direction = AimDirection(aimPoint);
            if (Turret != null)
            {
                Quaternion want = Quaternion.LookRotation(direction, Vector3.up);
                Turret.rotation = Quaternion.Slerp(Turret.rotation, want, 1.0f - Mathf.Exp(-12.0f * Time.deltaTime));
            }

            _aimTimer += Time.deltaTime;
            if (_aimTimer < AimTime) return;

            Fire(direction);
            _target = null;
            _nextSpray = Time.time + Interval;
        }

        private void RelaxTurret()
        {
            if (Turret == null) return;
            Turret.localRotation = Quaternion.Slerp(Turret.localRotation, _restRotation, 1.0f - Mathf.Exp(-3.0f * Time.deltaTime));
        }

        // aims a little high to make up for the shot dropping on the way, if the spray has gravity
        private Vector3 AimDirection(Vector3 point)
        {
            Vector3 to = point - Muzzle.position;
            float speed = Mathf.Max(0.1f, SprayTemplate.BulletSpeed);
            float t = to.magnitude / speed;
            to.y += 0.5f * -Physics.gravity.y * SprayTemplate.BulletGravity * t * t;
            return to.normalized;
        }

        private DecalAnchor FindTarget()
        {
            DecalAnchor best = null;
            float bestDistance = Mathf.Min(SprayRange, SprayTemplate.Range);
            Vector3 from = Muzzle.position;
            var all = DecalAnchor.All;

            for (int i = 0; i < all.Count; i++)
            {
                DecalAnchor stain = all[i];
                if (stain == null || stain.Normal.y >= FloorFlatness) continue;

                Vector3 point = stain.transform.position + stain.Normal * 0.02f;
                Vector3 to = point - from;
                float distance = to.magnitude;
                if (distance >= bestDistance) continue;
                // has to be facing the roomba, not the other side of a wall
                if (Vector3.Dot(stain.Normal, -to) <= 0.0f) continue;
                // and nothing in the way
                if (Physics.Linecast(from, point, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) &&
                    !hit.collider.transform.IsChildOf(transform) && hit.distance < distance - 0.08f) continue;

                best = stain;
                bestDistance = distance;
            }
            return best;
        }

        private void Fire(Vector3 direction)
        {
            if (SprayTemplate.BulletPrefab == null) return;

            PistolBullet shot = Instantiate(SprayTemplate.BulletPrefab, Muzzle.position, Quaternion.LookRotation(direction));
            shot.Launch(SprayTemplate, direction, null, transform);

            if (MuzzleFlash != null)
            {
                MuzzleFlash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                MuzzleFlash.Play(true);
            }

            Item spray = SprayTemplate.GetComponent<Item>();
            SoundEvent sound = SoundManager.FindItemSound(spray != null ? spray.Sounds : null, ItemSound.Use);
            if (sound != null) SoundManager.PlayAt(sound, Muzzle.position, SoundGroup.Items, this, "Roomba Sprayer > Spray");
        }
    }
}
