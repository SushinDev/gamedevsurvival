using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Runs the save file during play: writes it at the end of a frame that asked for a save, every few minutes
    /// (Autosave Minutes on the Game Master) and when the game closes. It also saves and remakes the room: every
    /// SavedObject (items, poop, rats, stains and so on). The Game Master adds it by itself, so it never needs adding.
    /// </summary>
    [DefaultExecutionOrder(-900)]
    [DisallowMultipleComponent]
    public class SaveRunner : MonoBehaviour
    {
        public const string WorldKey = "world";

        public static SaveRunner Instance { get; private set; }

        [Serializable]
        private class ObjectRecord
        {
            public string Id;
            public Vector3 Position;
            public Quaternion Rotation;
            public Vector3 Scale = Vector3.one;
            public bool Held;
            [Tooltip("Index of the crate it's stored in, or -1")]
            public int Container = -1;
            [Tooltip("Save Key of the fixed crate it's stored in, like a fridge shelf, or empty")]
            public string FixedContainer = "";
            [Tooltip("Where it was in its crate's order, so the last thing put in is still last")]
            public int Slot = -1;
            public List<string> Texts = new List<string>();
            public List<string> States = new List<string>();

            // stains, poop splats and the like
            public bool IsDecal;
            public Vector3 Normal;
            public bool IsPee;
            public string Material;
        }

        [Serializable]
        private class WorldData
        {
            public List<ObjectRecord> Objects = new List<ObjectRecord>();
        }

        // false until the room has been put back, so a save before then can't overwrite the saved room with the empty one
        private bool _worldReady;
        private float _autosaveTimer;
        private readonly HashSet<string> _warned = new HashSet<string>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            SaveGame.Register(WorldKey, CaptureWorld);
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            SaveGame.Unregister(WorldKey, CaptureWorld);
        }

        private void Start()
        {
            if (GameMaster.SavingEnabled && SaveGame.HasSave)
            {
                WorldData world = SaveGame.Read<WorldData>(WorldKey);
                if (world != null) RestoreWorld(world);
            }

            _worldReady = true;
        }

        private void Update()
        {
            if (SaveGame.SaveRequested) SaveGame.SaveNow();

            float minutes = GameMaster.Instance != null ? GameMaster.Instance.AutosaveMinutes : 0.0f;
            if (minutes <= 0.0f) return;

            _autosaveTimer += Time.unscaledDeltaTime;
            if (_autosaveTimer < minutes * 60.0f) return;

            _autosaveTimer = 0.0f;
            SaveGame.SaveNow();
        }

        // anything that asked for a save this frame is written now, after every script has had its turn
        private void LateUpdate()
        {
            if (SaveGame.SaveRequested) SaveGame.SaveNow();
        }

        // a browser tab or a phone app can be closed without the game ever being told it's quitting, so it also saves
        // whenever the player switches away. not in the editor, where clicking another window does that
        private void OnApplicationFocus(bool focused)
        {
            if (!focused) SaveOnLeaving();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveOnLeaving();
        }

        private void SaveOnLeaving()
        {
            if (!Application.isEditor && _worldReady && enabled) SaveGame.SaveNow();
        }

        private void OnApplicationQuit()
        {
            SaveGame.SaveNow();
        }

        // -------------------------------------
        // Saving the room

        private object CaptureWorld()
        {
            if (!_worldReady) return null;

            // only the outermost saved objects: one inside another comes with it
            List<SavedObject> saving = new List<SavedObject>();
            foreach (SavedObject saved in SavedObject.All)
            {
                if (saved == null || !saved.isActiveAndEnabled) continue;
                if (saved.transform.parent != null && saved.transform.parent.GetComponentInParent<SavedObject>() != null) continue;

                if (string.IsNullOrEmpty(saved.PrefabId))
                {
                    WarnOnce(saved.name, "[SaveGame] '" + saved.name + "' has no Prefab Id, so it isn't saved. Run Tools > Saving > Update Saved Prefabs.");
                    continue;
                }

                saving.Add(saved);
            }

            Dictionary<Crate, int> crates = new Dictionary<Crate, int>();
            for (int i = 0; i < saving.Count; i++)
            {
                Crate crate = saving[i].GetComponent<Crate>();
                if (crate != null) crates[crate] = i;
            }

            WorldData world = new WorldData();
            foreach (SavedObject saved in saving)
            {
                Transform t = saved.transform;
                ObjectRecord record = new ObjectRecord
                {
                    Id = saved.PrefabId,
                    Position = t.position,
                    Rotation = t.rotation,
                    Scale = t.localScale,
                };

                Item item = saved.GetComponent<Item>();
                if (item != null)
                {
                    record.Held = item.IsHeld;
                    if (item.Container != null)
                    {
                        if (crates.TryGetValue(item.Container, out int index)) record.Container = index;
                        else if (item.Container.IsFixed && !string.IsNullOrEmpty(item.Container.SaveKey)) record.FixedContainer = item.Container.SaveKey;
                        record.Slot = item.Container.IndexOf(item);
                    }
                    // held in the hand, its scale is the hand's: it goes back to the prefab's own
                    if (item.IsHeld) record.Scale = Vector3.zero;
                }

                foreach (TMP_Text text in saved.GetComponentsInChildren<TMP_Text>(true)) record.Texts.Add(text.text);
                foreach (ISaveState state in saved.GetComponents<ISaveState>())
                {
                    string value = null;
                    try { value = state.SaveState(); }
                    catch (Exception e) { Debug.LogWarning("[SaveGame] Couldn't save part of '" + saved.name + "': " + e.Message, saved); }
                    record.States.Add(value ?? "");
                }

                DecalAnchor decal = saved.GetComponent<DecalAnchor>();
                if (decal != null)
                {
                    record.IsDecal = true;
                    record.Normal = decal.Normal;
                    record.IsPee = decal.IsPee;
                    Renderer shape = saved.GetComponentInChildren<Renderer>(true);
                    if (shape != null && shape.sharedMaterial != null) record.Material = shape.sharedMaterial.name;
                }

                world.Objects.Add(record);
            }

            return world;
        }

        // -------------------------------------
        // Putting the room back

        private void RestoreWorld(WorldData world)
        {
            SaveRegistry registry = SaveRegistry.Get();
            if (registry == null)
            {
                Debug.LogError("[SaveGame] There's no SaveRegistry in a Resources folder, so the room can't be loaded. Run Tools > Saving > Update Saved Prefabs.");
                return;
            }

            // the save says what's in the room, so whatever the scene starts with goes first
            foreach (SavedObject existing in new List<SavedObject>(SavedObject.All))
            {
                if (existing == null) continue;
                if (existing.transform.parent != null && existing.transform.parent.GetComponentInParent<SavedObject>() != null) continue;
                existing.gameObject.SetActive(false);
                Destroy(existing.gameObject);
            }

            Dictionary<string, Material> materials = null;
            List<GameObject> made = new List<GameObject>();
            List<Item> held = new List<Item>();

            foreach (ObjectRecord record in world.Objects)
            {
                GameObject prefab = registry.Find(record.Id);
                if (prefab == null)
                {
                    WarnOnce(record.Id, "[SaveGame] A saved object's prefab is gone (id " + record.Id + "), so it's left out.");
                    made.Add(null);
                    continue;
                }

                GameObject thing = Instantiate(prefab, record.Position, record.Rotation);
                thing.name = prefab.name;
                if (record.Scale != Vector3.zero) thing.transform.localScale = record.Scale;
                made.Add(thing);

                TMP_Text[] texts = thing.GetComponentsInChildren<TMP_Text>(true);
                for (int i = 0; i < texts.Length && i < record.Texts.Count; i++) texts[i].text = record.Texts[i];

                ISaveState[] states = thing.GetComponents<ISaveState>();
                for (int i = 0; i < states.Length && i < record.States.Count; i++)
                {
                    if (string.IsNullOrEmpty(record.States[i])) continue;
                    try { states[i].LoadState(record.States[i]); }
                    catch (Exception e) { Debug.LogWarning("[SaveGame] Couldn't load part of '" + thing.name + "': " + e.Message, thing); }
                }

                if (record.IsDecal)
                {
                    // put back, not freshly splashed: no new drips (its old ones come back with its saved state)
                    foreach (DecalDrips drips in thing.GetComponents<DecalDrips>()) drips.MarkRestored();
                    if (materials == null) materials = DecalMaterials(registry);
                    if (!PutDecalBack(thing, record, materials))
                    {
                        thing.SetActive(false);
                        Destroy(thing);
                        made[made.Count - 1] = null;
                    }
                    continue;
                }

                // it settles where it was: no fresh stains for landing there
                foreach (PoopDecalSpawner spawner in thing.GetComponentsInChildren<PoopDecalSpawner>(true)) spawner.StayQuietFor(1.0f);

                Item item = thing.GetComponent<Item>();
                if (item != null && record.Held) held.Add(item);
            }

            // into their crates, once the crates are all there, in the order they were put in
            List<int> stored = new List<int>();
            for (int i = 0; i < world.Objects.Count; i++)
            {
                if (made[i] != null && (world.Objects[i].Container >= 0 || !string.IsNullOrEmpty(world.Objects[i].FixedContainer))) stored.Add(i);
            }
            stored.Sort((a, b) => world.Objects[a].Slot != world.Objects[b].Slot ? world.Objects[a].Slot.CompareTo(world.Objects[b].Slot) : a.CompareTo(b));

            foreach (int i in stored)
            {
                ObjectRecord record = world.Objects[i];
                Crate crate = null;
                if (record.Container >= 0)
                {
                    if (record.Container < made.Count && made[record.Container] != null) crate = made[record.Container].GetComponent<Crate>();
                }
                else crate = Crate.FindFixed(record.FixedContainer);

                Item item = made[i].GetComponent<Item>();
                if (crate != null && item != null) crate.Store(item);
            }

            if (held.Count > 0) StartCoroutine(GiveBack(held[0]));
        }

        // the player's hand is set up in its own Start, so the held item goes back a frame later
        private IEnumerator GiveBack(Item item)
        {
            yield return null;
            if (item == null) yield break;

            PlayerInteraction player = FindFirstObjectByType<PlayerInteraction>();
            if (player != null && player.HeldItem == null) player.GiveItem(item);
        }

        private static bool PutDecalBack(GameObject decal, ObjectRecord record, Dictionary<string, Material> materials)
        {
            if (!string.IsNullOrEmpty(record.Material) && materials.TryGetValue(record.Material, out Material material))
            {
                Renderer shape = decal.GetComponentInChildren<Renderer>(true);
                if (shape != null) shape.sharedMaterial = material;
            }

            // find the surface it was on, looking from just in front of it back into it
            Vector3 normal = record.Normal.sqrMagnitude > 0.0001f ? record.Normal.normalized : Vector3.up;
            Ray ray = new Ray(record.Position + normal * 0.2f, -normal);
            Collider surface = null;
            float nearest = float.MaxValue;

            foreach (RaycastHit hit in Physics.RaycastAll(ray, 0.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(decal.transform)) continue;
                if (!DecalAnchor.IsStaticSurface(hit.collider)) continue;
                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                    surface = hit.collider;
                }
            }

            if (surface == null) return false;

            DecalAnchor.Attach(decal, surface, normal, record.IsPee);
            return true;
        }

        // every material a stain could have been given, by name: the ones the stain spawners pick from, and the stains' own
        private static Dictionary<string, Material> DecalMaterials(SaveRegistry registry)
        {
            Dictionary<string, Material> found = new Dictionary<string, Material>();

            void Add(IEnumerable<Material> list)
            {
                if (list == null) return;
                foreach (Material material in list)
                {
                    if (material != null && !found.ContainsKey(material.name)) found[material.name] = material;
                }
            }

            void AddFrom(GameObject root, bool children)
            {
                foreach (PeeDecalSpawner spawner in children ? root.GetComponentsInChildren<PeeDecalSpawner>(true) : root.GetComponents<PeeDecalSpawner>()) Add(spawner.RandomMaterials);
                foreach (PoopDecalSpawner spawner in children ? root.GetComponentsInChildren<PoopDecalSpawner>(true) : root.GetComponents<PoopDecalSpawner>()) Add(spawner.RandomMaterials);
                foreach (CritterBrain critter in children ? root.GetComponentsInChildren<CritterBrain>(true) : root.GetComponents<CritterBrain>()) Add(critter.RandomDecalMaterials);
                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true)) Add(renderer.sharedMaterials);
            }

            foreach (SaveRegistry.Entry entry in registry.Prefabs)
            {
                if (entry != null && entry.Prefab != null) AddFrom(entry.Prefab, true);
            }

            foreach (PeeDecalSpawner spawner in FindObjectsByType<PeeDecalSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Add(spawner.RandomMaterials);
            foreach (PoopDecalSpawner spawner in FindObjectsByType<PoopDecalSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Add(spawner.RandomMaterials);
            foreach (CritterBrain critter in FindObjectsByType<CritterBrain>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Add(critter.RandomDecalMaterials);

            Add(FireSystem.Settings.BurnMarkMaterials);

            return found;
        }

        private void WarnOnce(string key, string message)
        {
            if (_warned.Add(key)) Debug.LogWarning(message, this);
        }
    }
}
