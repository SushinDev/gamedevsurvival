using UnityEngine;

namespace StarterAssets
{
    /// <summary>Finds the item the player is aiming at, for held tools that act on something else (a trash bag, a crate).</summary>
    public static class AimedItem
    {
        /// <summary>
        /// The first item along the view from the main camera within reach, skipping the tool itself and anything held or
        /// already in a crate. A wall or floor in the way blocks it. Null if nothing is there.
        /// </summary>
        public static Item Find(Item tool, float reach)
        {
            Camera cam = Camera.main;
            if (cam == null) return null;

            RaycastHit[] hits = Physics.RaycastAll(cam.transform.position, cam.transform.forward, reach, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (RaycastHit hit in hits)
            {
                // the tool in the player's own hands, and the player themself, don't count
                if (tool != null && hit.collider.transform.IsChildOf(tool.transform)) continue;
                if (hit.collider.GetComponentInParent<PlayerInteraction>() != null) continue;

                Item item = hit.collider.GetComponentInParent<Item>();
                if (item == null) return null;   // a wall, the floor: nothing behind it counts
                if (item == tool || item.IsHeld || item.InContainer) continue;
                return item;
            }

            return null;
        }
    }
}
