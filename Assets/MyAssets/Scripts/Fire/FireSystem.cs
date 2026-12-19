using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Runs all the fire in the level: what catches, how it spreads, how it hurts the player and how it's put out. It makes
    /// itself the first time something burns; its numbers, prefabs and sounds are in Resources/FireSettings.
    /// </summary>
    public class FireSystem : MonoBehaviour
    {
        // how often spreading is checked
        private const float SpreadInterval = 0.2f;
        private static readonly int WindSpeed = Shader.PropertyToID("_WindSpeed");

        private static readonly List<Burning> _burning = new List<Burning>();
        private static readonly List<FuelDecal> _fuel = new List<FuelDecal>();
        private static readonly RaycastHit[] _hits = new RaycastHit[16];
        private static FireSystem _instance;
        private static FireSettings _settings;
        private static int _burnedFrame = -1;

        /// <summary>True on the frames fire is hurting the player.</summary>
        public static bool PlayerBurning => _burnedFrame == Time.frameCount;

        private float _spreadTimer;
        private AudioSource _loop;
        private bool _looping;
        private PlayerStats _player;
        private CharacterController _body;
        private PlayerInteraction _hands;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _burning.Clear();
            _fuel.Clear();
            _instance = null;
            _burnedFrame = -1;
            _settings = null;
        }

        public static FireSettings Settings
        {
            get
            {
                if (_settings == null) _settings = Resources.Load<FireSettings>("FireSettings");
                if (_settings == null) _settings = ScriptableObject.CreateInstance<FireSettings>();
                return _settings;
            }
        }

        /// <summary>Which day it is, for things that can only burn once a day.</summary>
        public static int Today => DayCycle.Instance != null ? DayCycle.Instance.DaysPassed : 0;

        public static int BurningItemCount => _burning.Count;
        public static int FuelCount => _fuel.Count;

        public static void Add(Burning fire) { _burning.Add(fire); Wake(); }
        public static void Remove(Burning fire) { _burning.Remove(fire); }
        public static void Add(FuelDecal fuel) { _fuel.Add(fuel); Wake(); }
        public static void Remove(FuelDecal fuel) { _fuel.Remove(fuel); }

        private static void Wake()
        {
            if (_instance == null && Application.isPlaying) _instance = new GameObject("Fire System").AddComponent<FireSystem>();
        }

        // ---------- catching ----------

        /// <summary>Whether this item could catch fire right now.</summary>
        public static bool CanIgnite(Item item)
        {
            if (item == null || !item.isActiveAndEnabled || item.InContainer) return false;
            if (_burning.Count >= Settings.MaxBurningItems) return false;
            if (item.TryGetComponent(out Burning _) || item.TryGetComponent(out Flamethrower _)) return false;

            // something that can't be thrown out burns once a day, or it would never stop. rats die of it
            if (!item.CanBeBagged && item.BurnedOnDay == Today && !item.TryGetComponent(out CritterBrain _)) return false;

            return true;
        }

        /// <summary>Sets an item on fire. Returns false if it can't catch (already burning, burnt today, too many fires).</summary>
        public static bool Ignite(Item item)
        {
            if (!CanIgnite(item)) return false;

            item.gameObject.AddComponent<Burning>().Begin(Settings.ItemBurnTime);

            SoundEvent sound = Settings.IgniteSound;
            if (sound != null && sound.IsSet) SoundManager.PlayAt(sound, item.transform.position, SoundGroup.Items, Settings, "Ignite Sound");
            return true;
        }

        /// <summary>An item turning into another one (dirty, bitten, a dead rat) takes its fire with it.</summary>
        public static void Carry(Item from, Item to)
        {
            if (from == null || to == null) return;

            to.BurnedOnDay = from.BurnedOnDay;
            if (!from.TryGetComponent(out Burning fire) || !fire.enabled || to.TryGetComponent(out Burning _)) return;

            float left = fire.TimeLeft;
            fire.enabled = false; // makes room under the limit
            to.gameObject.AddComponent<Burning>().Begin(left);
        }

        /// <summary>If fuel is already burning close by on the same surface, gives it its full time again.</summary>
        public static bool TopUpFuel(Vector3 point, Vector3 normal)
        {
            float spacing = Settings.FuelSpacing;
            foreach (FuelDecal fuel in _fuel)
            {
                if ((fuel.transform.position - point).sqrMagnitude >= spacing * spacing || Vector3.Dot(fuel.Normal, normal) < 0.7f) continue;
                fuel.Refresh(Settings.FuelBurnTime);
                return true;
            }

            return false;
        }

        private static bool IsMark(DecalAnchor decal, string id) => decal.TryGetComponent(out SavedObject saved) && saved.PrefabId == id;

        // past the cap, the first one found goes. marks loaded from the save count too. one at a time, so a level that's
        // already over doesn't lose a pile of them at once
        private static void TrimMarks(GameObject prefab)
        {
            string id = prefab.TryGetComponent(out SavedObject saved) ? saved.PrefabId : null;
            DecalAnchor first = null;
            int count = 0;

            foreach (DecalAnchor decal in DecalAnchor.All)
            {
                if (!IsMark(decal, id)) continue;
                if (first == null) first = decal;
                count++;
            }

            if (count > Settings.MaxBurnMarks) Destroy(first.gameObject);
        }

        // any burn mark in the level counts, loaded ones too
        private static bool MarkNear(Vector3 point, Vector3 normal, GameObject prefab)
        {
            float spacing = Settings.BurnMarkSpacing;
            string id = prefab.TryGetComponent(out SavedObject saved) ? saved.PrefabId : null;

            foreach (DecalAnchor decal in DecalAnchor.All)
            {
                if ((decal.transform.position - point).sqrMagnitude >= spacing * spacing || Vector3.Dot(decal.Normal, normal) < 0.7f) continue;
                if (IsMark(decal, id)) return true;
            }

            return false;
        }

        // ---------- putting out ----------

        /// <summary>Puts out burning fuel and items within radius of a point. For pee and the cleaning spray.</summary>
        public static void Douse(Vector3 point, float radius)
        {
            float sqrRadius = radius * radius;

            for (int i = _fuel.Count - 1; i >= 0; i--)
            {
                FuelDecal fuel = _fuel[i];
                if ((fuel.transform.position - point).sqrMagnitude > sqrRadius) continue;

                // switched off at once, which takes it off the list, so nothing else counts it
                fuel.gameObject.SetActive(false);
                Destroy(fuel.gameObject);
            }

            for (int i = _burning.Count - 1; i >= 0; i--)
            {
                Burning fire = _burning[i];
                if (fire.Area.SqrDistance(point) <= sqrRadius) fire.Extinguish();
            }
        }

        // ---------- what's left ----------

        /// <summary>A burn mark on whatever fixed surface is under an item that burnt up.</summary>
        public static void LeaveBurnMark(Bounds area, Transform burnt)
        {
            int count = Physics.RaycastNonAlloc(area.center, Vector3.down, _hits, 4.0f, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            RaycastHit floor = default;

            for (int i = 0; i < count; i++)
            {
                Collider surface = _hits[i].collider;
                if (surface.transform.IsChildOf(burnt) || !DecalAnchor.IsStaticSurface(surface) || _hits[i].distance >= nearest) continue;
                nearest = _hits[i].distance;
                floor = _hits[i];
            }

            if (floor.collider == null) return;

            // about as big as what burnt
            float scale = Mathf.Clamp(Mathf.Max(area.size.x, area.size.z) / 0.3f, 0.6f, 2.0f);
            PlaceBurnMark(floor.point, floor.normal, floor.collider, scale);
        }

        public static void PlaceBurnMark(Vector3 point, Vector3 normal, Collider surface, float scale)
        {
            GameObject prefab = Settings.BurnMarkPrefab;
            if (prefab == null || surface == null) return;

            // not bunched up
            if (MarkNear(point, normal, prefab)) return;

            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0.0f, Random.Range(0.0f, 360.0f), 0.0f);
            GameObject made = Instantiate(prefab, point, rotation);
            made.transform.localScale = Vector3.Scale(made.transform.localScale, new Vector3(scale, 1.0f, scale));
            DecalAnchor.PickMaterial(made, Settings.BurnMarkMaterials);
            DecalAnchor.Attach(made, surface, normal);

            TrimMarks(prefab);
        }

        /// <summary>Destroys a burnt-up item, taking it out of the player's hand if it's there.</summary>
        public static void Remove(Item item)
        {
            if (item.IsHeld)
            {
                PlayerInteraction hands = FindFirstObjectByType<PlayerInteraction>();
                if (hands != null && hands.HeldItem == item)
                {
                    hands.ReplaceHeldItem(null);
                    return;
                }
            }

            item.gameObject.SetActive(false);
            Destroy(item.gameObject);
        }

        // ---------- helpers ----------

        /// <summary>A fire standing at a point. The light is for things, not for every splash of fuel.</summary>
        public static ParticleSystem MakeFlames(Vector3 at, float scale, bool light)
        {
            if (Settings.FlamesPrefab == null) return null;
            ParticleSystem flames = Instantiate(Settings.FlamesPrefab, at, Quaternion.identity);
            flames.transform.localScale = Vector3.one * (scale * Settings.FlamesScale);

            if (!light)
            {
                Transform glow = flames.transform.Find("Light");
                if (glow != null) glow.gameObject.SetActive(false);
            }

            Stagger(flames);
            flames.Play(true);
            return flames;
        }

        // the flame shader runs off the game's clock, so every fire would move in step. each gets its own rising speed,
        // and half of them are mirrored
        private static void Stagger(ParticleSystem flames)
        {
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            foreach (ParticleSystemRenderer part in flames.GetComponentsInChildren<ParticleSystemRenderer>())
            {
                Material material = part.sharedMaterial;
                if (material == null || !material.HasProperty(WindSpeed)) continue;

                part.GetPropertyBlock(block);
                block.SetFloat(WindSpeed, material.GetFloat(WindSpeed) * Random.Range(0.75f, 1.25f));
                part.SetPropertyBlock(block);
                part.flip = new Vector3(Random.value < 0.5f ? 1.0f : 0.0f, 0.0f, 0.0f);
            }
        }

        /// <summary>Shrinks a fire away and removes it. Its main flame never dies by itself.</summary>
        public static void PutOut(ParticleSystem flames)
        {
            if (flames == null) return;
            flames.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (flames.gameObject.scene.isLoaded) flames.gameObject.AddComponent<FlameFade>();
        }

        /// <summary>The box around an item's visible parts, in the world. Works while it's held, when its colliders are off.</summary>
        public static Bounds WorldBounds(Item item)
        {
            Bounds local = item.GetVisualBounds();
            Transform t = item.transform;
            Bounds world = new Bounds(t.position + t.rotation * local.center, Vector3.zero);

            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 sign = new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
                world.Encapsulate(t.position + t.rotation * (local.center + Vector3.Scale(local.extents, sign)));
            }

            return world;
        }

        // the gap between two boxes, 0 if they overlap
        private static float Gap(Bounds a, Bounds b)
        {
            Vector3 gap = Vector3.Max(Vector3.zero, Vector3.Max(a.min - b.max, b.min - a.max));
            return gap.magnitude;
        }

        // a wall or floor between two things stops fire jumping
        private static bool Blocked(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            float distance = way.magnitude;
            if (distance < 0.01f) return false;

            int count = Physics.RaycastNonAlloc(from, way / distance, _hits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (DecalAnchor.IsStaticSurface(_hits[i].collider) && _hits[i].collider.GetComponentInParent<Item>() == null) return true;
            }

            return false;
        }

        // ---------- every frame ----------

        private void Update()
        {
            _spreadTimer -= Time.deltaTime;
            if (_spreadTimer <= 0.0f)
            {
                _spreadTimer = SpreadInterval;
                Spread();
            }

            HurtPlayer();
            UpdateLoop();
        }

        private void Spread()
        {
            if (_burning.Count == 0 && _fuel.Count == 0) return;

            FireSettings settings = Settings;
            float jumpChance = 1.0f - Mathf.Pow(1.0f - Mathf.Min(settings.JumpChancePerSecond, 0.999f), SpreadInterval);
            // measured between the middles of things, so far ones are skipped cheaply
            const float reach = 3.0f;

            for (int i = Item.All.Count - 1; i >= 0; i--)
            {
                if (i >= Item.All.Count) continue;
                Item item = Item.All[i];
                if (!CanIgnite(item)) continue;

                Vector3 position = item.transform.position;
                bool measured = false;
                Bounds area = default;
                bool caught = false;

                // burning fuel only catches what touches it
                for (int f = 0; f < _fuel.Count && !caught; f++)
                {
                    if ((_fuel[f].transform.position - position).sqrMagnitude > reach * reach) continue;
                    if (!measured) { area = WorldBounds(item); measured = true; }
                    caught = _fuel[f].Area.Intersects(area);
                }

                for (int b = 0; b < _burning.Count && !caught; b++)
                {
                    Burning fire = _burning[b];
                    if ((fire.Area.center - position).sqrMagnitude > reach * reach) continue;
                    if (!measured) { area = WorldBounds(item); measured = true; }

                    float gap = Gap(fire.Area, area);
                    if (gap <= settings.TouchDistance) caught = true;
                    else if (gap <= settings.JumpDistance && Random.value < jumpChance) caught = !Blocked(fire.Area.center, area.center);
                }

                if (caught) Ignite(item);
            }
        }

        private void HurtPlayer()
        {
            if (_burning.Count == 0 && _fuel.Count == 0) return;

            if (_player == null)
            {
                _player = FindFirstObjectByType<PlayerStats>();
                if (_player == null) return;
                _body = _player.GetComponentInChildren<CharacterController>();
                _hands = _player.GetComponentInChildren<PlayerInteraction>();
            }

            if (_body == null) return;

            Bounds body = _body.bounds;
            body.Expand(0.06f);

            bool touching = _hands != null && _hands.HeldItem != null && _hands.HeldItem.TryGetComponent(out Burning _);
            for (int i = 0; i < _burning.Count && !touching; i++) touching = !_burning[i].Item.IsHeld && _burning[i].Area.Intersects(body);
            for (int i = 0; i < _fuel.Count && !touching; i++) touching = _fuel[i].Area.Intersects(body);

            if (!touching || Time.deltaTime <= 0.0f) return;
            _burnedFrame = Time.frameCount;
            _player.AddHealth(-Settings.PlayerDamagePerSecond * Time.deltaTime);
            PlayerHurt.Burn();
        }

        // one loop for all the fire, at whichever is nearest the camera
        private void UpdateLoop()
        {
            SoundEvent sound = Settings.BurningLoop;
            bool any = _burning.Count + _fuel.Count > 0 && sound != null && sound.IsSet;

            if (!any)
            {
                if (_looping) { SoundManager.StopLoop(_loop); _looping = false; }
                return;
            }

            if (_loop == null)
            {
                _loop = gameObject.AddComponent<AudioSource>();
                _loop.playOnAwake = false;
                _loop.spatialBlend = 1.0f;
                SoundManager.Route(_loop, SoundGroup.Items);
            }

            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 ear = cam.transform.position;
                float nearest = float.MaxValue;
                foreach (Burning fire in _burning) Nearer(fire.Area.center, ear, ref nearest);
                foreach (FuelDecal fuel in _fuel) Nearer(fuel.transform.position, ear, ref nearest);
            }

            if (!_looping) _looping = SoundManager.StartLoop(_loop, sound, Settings, "Burning Loop");
        }

        private void Nearer(Vector3 at, Vector3 ear, ref float nearest)
        {
            float distance = (at - ear).sqrMagnitude;
            if (distance >= nearest) return;
            nearest = distance;
            transform.position = at;
        }
    }
}
