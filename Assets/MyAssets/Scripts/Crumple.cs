using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Lets the player crumple a note up into a paper ball by using it, like a bill they'd rather not look at. Put it next to
    /// the Item on the note. The ball stays in the hand, ready to throw. Notes made from this one (prefab variants) that
    /// shouldn't crumple, like the tip of the day, have it removed.
    /// </summary>
    [RequireComponent(typeof(Item))]
    public class Crumple : MonoBehaviour, IUsable, IUsePrompt
    {
        [Tooltip("The crumpled paper ball it turns into")]
        public GameObject CrumpledPrefab;
        [Tooltip("Shown as the use prompt while it's held")]
        public string Prompt = "Crumple";

        private Item _item;

        private void Awake()
        {
            _item = GetComponent<Item>();
        }

        public string UsePromptNow => CrumpledPrefab != null ? Prompt : null;

        public void OnUse(PlayerStats user)
        {
            if (CrumpledPrefab == null)
            {
                Debug.LogWarning("Crumple: no Crumpled Prefab set on '" + name + "', so it can't be crumpled.", this);
                return;
            }

            _item.SwapFor(CrumpledPrefab);
        }
    }
}
