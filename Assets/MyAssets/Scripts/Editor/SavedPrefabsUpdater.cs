using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Keeps saving set up without anyone having to think about it: every prefab with an Item or Dirt on its root gets a
    /// SavedObject with its Prefab Id filled in, and Resources/SaveRegistry lists them all so they can be made again on load.
    /// Runs by itself whenever prefabs change and before entering play mode, or by hand from Tools &gt; Saving.
    /// </summary>
    [InitializeOnLoad]
    public class SavedPrefabsUpdater : AssetPostprocessor
    {
        private const string RegistryFolder = "Assets/MyAssets/Resources";
        private const string RegistryPath = RegistryFolder + "/" + SaveRegistry.ResourcePath + ".asset";

        private static bool _queued;

        static SavedPrefabsUpdater()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode) UpdateAll(false);
            };
        }

        [MenuItem("Tools/Saving/Update Saved Prefabs")]
        private static void UpdateFromMenu() => UpdateAll(true);

        // a prefab was added, changed or moved: check them all again once the import is done
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (_queued) return;

            bool prefabs = false;
            foreach (string path in imported) if (path.EndsWith(".prefab")) { prefabs = true; break; }
            if (!prefabs) foreach (string path in deleted) if (path.EndsWith(".prefab")) { prefabs = true; break; }
            if (!prefabs) foreach (string path in moved) if (path.EndsWith(".prefab")) { prefabs = true; break; }
            if (!prefabs) return;

            _queued = true;
            EditorApplication.delayCall += () =>
            {
                _queued = false;
                UpdateAll(false);
            };
        }

        /// <summary>Marks every saveable prefab and rebuilds the registry. Says what it did when report is true.</summary>
        public static void UpdateAll(bool report)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode && EditorApplication.isPlaying) return;

            SaveRegistry registry = LoadOrMakeRegistry();
            var entries = new List<SaveRegistry.Entry>();
            int marked = 0;

            // plain prefabs before their variants, so a variant gets the base's SavedObject rather than a second one of its own
            var found = new List<(string Guid, string Path, int Depth)>();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null || !IsSaveable(asset)) continue;
                found.Add((guid, path, VariantDepth(asset)));
            }
            found.Sort((a, b) => a.Depth.CompareTo(b.Depth));

            foreach ((string guid, string path, int _) in found)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);

                SavedObject saved = prefab.GetComponent<SavedObject>();
                if (saved == null || saved.PrefabId != guid)
                {
                    // edited in its own prefab contents, so variants and nested copies pick it up the normal way
                    GameObject contents = PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        SavedObject marker = contents.GetComponent<SavedObject>();
                        if (marker == null) marker = contents.AddComponent<SavedObject>();
                        marker.PrefabId = guid;
                        PrefabUtility.SaveAsPrefabAsset(contents, path);
                        marked++;
                    }
                    finally
                    {
                        PrefabUtility.UnloadPrefabContents(contents);
                    }
                    prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                }

                entries.Add(new SaveRegistry.Entry { Id = guid, Prefab = prefab });
            }

            entries.Sort((a, b) => string.CompareOrdinal(a.Prefab.name, b.Prefab.name));

            if (!SameEntries(registry.Prefabs, entries))
            {
                registry.Prefabs = entries;
                EditorUtility.SetDirty(registry);
                AssetDatabase.SaveAssetIfDirty(registry);
            }

            if (report || marked > 0)
                Debug.Log("[SaveGame] " + entries.Count + " prefabs can be saved" + (marked > 0 ? ", " + marked + " of them newly marked" : "") + ".", registry);
        }

        // anything that can lie around the room: items, and dirt like stains
        private static bool IsSaveable(GameObject prefab)
        {
            return prefab.GetComponent<Item>() != null || prefab.GetComponent<Dirt>() != null;
        }

        private static int VariantDepth(GameObject prefab)
        {
            int depth = 0;
            GameObject current = prefab;
            while (current != null && PrefabUtility.GetPrefabAssetType(current) == PrefabAssetType.Variant && depth < 20)
            {
                current = PrefabUtility.GetCorrespondingObjectFromSource(current);
                depth++;
            }
            return depth;
        }

        private static SaveRegistry LoadOrMakeRegistry()
        {
            SaveRegistry registry = AssetDatabase.LoadAssetAtPath<SaveRegistry>(RegistryPath);
            if (registry != null) return registry;

            if (!AssetDatabase.IsValidFolder(RegistryFolder))
            {
                Directory.CreateDirectory(RegistryFolder);
                AssetDatabase.Refresh();
            }

            registry = ScriptableObject.CreateInstance<SaveRegistry>();
            AssetDatabase.CreateAsset(registry, RegistryPath);
            return registry;
        }

        private static bool SameEntries(List<SaveRegistry.Entry> a, List<SaveRegistry.Entry> b)
        {
            if (a == null || a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i] == null || a[i].Id != b[i].Id || a[i].Prefab != b[i].Prefab) return false;
            }
            return true;
        }
    }
}
