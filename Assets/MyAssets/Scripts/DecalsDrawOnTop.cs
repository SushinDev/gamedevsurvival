using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this on a surface (or any parent of its collider) whose decals get hidden by something drawn later, like the
    /// computer, where the world space screen canvas is drawn over the splats on the monitor.
    /// Decals that land on it are drawn in a later render queue, so they show on top of UI and other see-through things.
    /// </summary>
    public class DecalsDrawOnTop : MonoBehaviour
    {
        [Tooltip("Render queue for decals on this surface. UI and transparent things draw at 3000, so anything above that is drawn on top of them")]
        public int RenderQueue = 3100;

        // one copy of each decal material per queue, shared by every decal that uses it
        private static readonly Dictionary<(Material, int), Material> _copies = new Dictionary<(Material, int), Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _copies.Clear(); }

        /// <summary>If the surface asks for it, moves the decal's materials to the later render queue.</summary>
        public static void Apply(GameObject decal, Collider surface)
        {
            if (surface == null) return;

            DecalsDrawOnTop onTop = surface.GetComponentInParent<DecalsDrawOnTop>();
            if (onTop == null) return;

            Renderer[] renderers = decal.GetComponentsInChildren<Renderer>();

            for (int i = 0; i < renderers.Length; i++)
            {
                Material[] materials = renderers[i].sharedMaterials;

                for (int m = 0; m < materials.Length; m++)
                {
                    if (materials[m] != null) materials[m] = GetCopy(materials[m], onTop.RenderQueue);
                }

                renderers[i].sharedMaterials = materials;
            }
        }

        private static Material GetCopy(Material source, int queue)
        {
            if (!_copies.TryGetValue((source, queue), out Material copy) || copy == null)
            {
                copy = new Material(source) { name = source.name + " (On Top)", renderQueue = queue };
                _copies[(source, queue)] = copy;
            }

            return copy;
        }
    }
}
