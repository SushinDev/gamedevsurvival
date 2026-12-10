using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Optional, for a script on a saved object that has more to remember than where the object is, like how much of
    /// some food is left. SaveState is asked for at every save, and LoadState is given it back after the object is
    /// remade on load.
    /// </summary>
    public interface ISaveState
    {
        string SaveState();
        void LoadState(string state);
    }

    /// <summary>
    /// Marks a prefab as something in the room that's saved: where it is, whether it's held or in a crate, and anything
    /// its ISaveState scripts remember. On load the object is made again from its prefab.
    /// Added automatically to every prefab with an Item or Dirt on it (Tools &gt; Saving &gt; Update Saved Prefabs runs it
    /// by hand), and its Prefab Id filled in. Only works on the root of a prefab.
    /// </summary>
    [DisallowMultipleComponent]
    public class SavedObject : MonoBehaviour
    {
        [Tooltip("Which prefab this is, so it can be made again on load. Filled in automatically: don't change it")]
        public string PrefabId;

        /// <summary>Every saved object in the scene that's switched on.</summary>
        public static readonly List<SavedObject> All = new List<SavedObject>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { All.Clear(); }

        private void OnEnable() { All.Add(this); }
        private void OnDisable() { All.Remove(this); }
    }
}
