using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// On the tip of the day note. Remembers which day's tip it is and the name it was given ("Tip #3"), so both come back
    /// when a saved game is loaded. TipOfTheDay fills it in, and uses it to find the notes to tidy away overnight.
    /// </summary>
    [RequireComponent(typeof(Item))]
    public class TipNote : MonoBehaviour, ISaveState
    {
        /// <summary>The day the tip was left, counting the first day of the game as day 1.</summary>
        public int Day { get; private set; }

        /// <summary>A letter that isn't a tip, so it isn't tidied away overnight.</summary>
        public bool Keep { get; private set; }

        [System.Serializable]
        private class State
        {
            public int Day;
            public string Name;
            public bool Keep;
        }

        /// <summary>Marks the note as the given day's tip and names it.</summary>
        public void Set(int day, string itemName, bool keep = false)
        {
            Day = day;
            Keep = keep;
            Item item = GetComponent<Item>();
            if (!string.IsNullOrEmpty(itemName))
            {
                item.ItemName = itemName;
                gameObject.name = itemName;
            }
        }

        string ISaveState.SaveState()
        {
            return JsonUtility.ToJson(new State { Day = Day, Name = GetComponent<Item>().ItemName, Keep = Keep });
        }

        void ISaveState.LoadState(string state)
        {
            State saved = null;
            try { saved = JsonUtility.FromJson<State>(state); }
            catch (System.Exception) { }
            if (saved != null) Set(saved.Day, saved.Name, saved.Keep);
        }
    }
}
