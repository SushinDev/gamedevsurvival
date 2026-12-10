using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// The list of prefabs that saved objects can be made from, found by their Prefab Id. Kept up to date automatically
    /// in Resources/SaveRegistry (Tools &gt; Saving &gt; Update Saved Prefabs does it by hand). There's nothing to set in it.
    /// </summary>
    [CreateAssetMenu(fileName = "SaveRegistry", menuName = "Game/Save Registry")]
    public class SaveRegistry : ScriptableObject
    {
        public const string ResourcePath = "SaveRegistry";

        [Serializable]
        public class Entry
        {
            public string Id;
            public GameObject Prefab;
        }

        public List<Entry> Prefabs = new List<Entry>();

        private Dictionary<string, GameObject> _byId;

        /// <summary>The prefab with this id, or null.</summary>
        public GameObject Find(string id)
        {
            if (_byId == null)
            {
                _byId = new Dictionary<string, GameObject>();
                foreach (Entry entry in Prefabs)
                {
                    if (entry != null && entry.Prefab != null && !string.IsNullOrEmpty(entry.Id)) _byId[entry.Id] = entry.Prefab;
                }
            }

            return !string.IsNullOrEmpty(id) && _byId.TryGetValue(id, out GameObject prefab) ? prefab : null;
        }

        private void OnValidate() { _byId = null; }

        private static SaveRegistry _loaded;

        /// <summary>The registry in Resources, or null if there isn't one.</summary>
        public static SaveRegistry Get()
        {
            if (_loaded == null) _loaded = Resources.Load<SaveRegistry>(ResourcePath);
            return _loaded;
        }
    }
}
