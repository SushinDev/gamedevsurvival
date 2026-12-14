using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Put this on the root of a stain decal prefab (pee, vomit, blood, poop). When the stain lands on a wall, a few drips run
    /// down from it, leaving trails (DripTrail). The trails belong to the stain: clean the stain away and its trails fade out
    /// with it. They're saved with the stain. Stains on floors don't drip; stains on ceilings drip drops for a while instead.
    /// </summary>
    public class DecalDrips : MonoBehaviour, ISaveState
    {
        [Tooltip("Chance that a stain landing on a wall drips at all, 0 to 1")]
        [Range(0.0f, 1.0f)] public float Chance = 0.6f;
        [Tooltip("Fewest and most drips a dripping stain makes")]
        public Vector2Int Drips = new Vector2Int(1, 3);
        [Tooltip("How the drips run")]
        public DripTrail.Settings Drip = new DripTrail.Settings();
        [Tooltip("A solid, soft-edged blob the trails are drawn with, in place of the stain's own splat picture (which comes out " +
                 "speckled when squeezed into a thin line). Tinted by the stain material's colour. Empty uses the stain's own picture")]
        public Texture2D DripTexture;

        [Header("Ceiling")]
        [Tooltip("Drops falling from the stain when it lands on a ceiling. Tinted the stain's colour. Empty for none")]
        public ParticleSystem CeilingDrips;
        [Tooltip("Shortest and longest time (seconds) a stain on the ceiling keeps dripping")]
        public Vector2 CeilingDripTime = new Vector2(10.0f, 30.0f);

        [Header("Where")]
        [Tooltip("How steep the surface has to be to count as a wall: 0 is a floor, 1 is a straight up wall. Floors don't drip")]
        [Range(0.0f, 1.0f)] public float MinSteepness = 0.7f;
        [Tooltip("How far from the stain's middle the drips can start, as a share of the stain's size")]
        [Range(0.0f, 0.5f)] public float StartSpread = 0.2f;
        [Tooltip("No new drip starts this close (in metres) to where another one started, so a stream of pee on a wall doesn't drip from every splat")]
        [Min(0.0f)] public float MinSpacing = 0.12f;

        private readonly List<DripTrail> _trails = new List<DripTrail>();
        private List<SavedTrail> _toRebuild;
        private bool _restored;

        // every trail's start, so new ones keep their distance
        private static readonly List<DripTrail> _all = new List<DripTrail>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _all.Clear(); }

        private void Start()
        {
            // the decal's look is only settled once it's been placed (or put back from a save), which is after it's made
            Renderer shape = GetComponentInChildren<Renderer>();
            MeshFilter filter = shape != null ? shape.GetComponent<MeshFilter>() : null;
            if (shape == null || filter == null) return;
            Material material = DripMaterial(shape.sharedMaterial, DripTexture);

            if (_restored)
            {
                if (_toRebuild != null)
                {
                    foreach (SavedTrail saved in _toRebuild) Keep(DripTrail.Rebuild(this, filter.sharedMesh, material, saved.Start, saved.Pieces));
                }
                _toRebuild = null;
                return;
            }

            DecalAnchor anchor = GetComponent<DecalAnchor>();
            if (anchor == null) return;
            Vector3 normal = anchor.Normal;
            // facing down: a ceiling. It drips drops for a while instead of running trails
            if (normal.y < -(1.0f - MinSteepness))
            {
                DripFromCeiling(shape, normal);
                return;
            }
            // a wall, not a floor or a ceiling
            if (Mathf.Abs(normal.y) > 1.0f - MinSteepness) return;
            if (Random.value > Chance) return;

            Vector3 down = Vector3.ProjectOnPlane(Vector3.down, normal).normalized;
            Vector3 side = Vector3.Cross(normal, down);
            float size = Mathf.Max(shape.transform.lossyScale.x, shape.transform.lossyScale.z);

            int count = Random.Range(Mathf.Min(Drips.x, Drips.y), Mathf.Max(Drips.x, Drips.y) + 1);
            for (int i = 0; i < count; i++)
            {
                // somewhere across the stain, a bit towards its lower half
                Vector3 start = transform.position
                    + side * Random.Range(-1.0f, 1.0f) * StartSpread * size
                    + down * Random.Range(0.0f, 1.0f) * StartSpread * size;
                if (TooClose(start)) continue;

                Keep(DripTrail.Run(this, filter.sharedMesh, material, start, normal, Drip));
            }
        }

        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void DripFromCeiling(Renderer shape, Vector3 normal)
        {
            if (CeilingDrips == null) return;

            ParticleSystem drips = Instantiate(CeilingDrips, transform.position + normal * 0.005f, Quaternion.identity, transform);
            ParticleSystem.MainModule main = drips.main;
            Material material = shape.sharedMaterial;
            if (material != null && material.HasProperty(ColorId))
            {
                Color colour = material.GetColor(ColorId);
                colour.a = main.startColor.color.a;
                main.startColor = colour;
            }
            // drops come from across the stain, not just its middle
            float size = Mathf.Max(shape.transform.lossyScale.x, shape.transform.lossyScale.z);
            ParticleSystem.ShapeModule area = drips.shape;
            area.radius = Mathf.Max(0.01f, size * 0.3f);
            drips.Play();

            float time = Random.Range(Mathf.Min(CeilingDripTime.x, CeilingDripTime.y), Mathf.Max(CeilingDripTime.x, CeilingDripTime.y));
            StartCoroutine(StopDripping(drips, time));
        }

        private static System.Collections.IEnumerator StopDripping(ParticleSystem drips, float time)
        {
            yield return new WaitForSeconds(time);
            if (drips == null) yield break;
            // the last drops still fall, then it's gone
            drips.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(drips.gameObject, drips.main.startLifetime.constantMax + 0.5f);
        }

        // the stain's material with the drip picture in place of the splat, made once for each stain material and drip picture
        private static readonly Dictionary<(Material, Texture2D), Material> _dripMaterials = new Dictionary<(Material, Texture2D), Material>();
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int NormalMapId = Shader.PropertyToID("_NormalMap");

        private static Material DripMaterial(Material stain, Texture2D picture)
        {
            if (stain == null || picture == null) return stain;
            if (_dripMaterials.TryGetValue((stain, picture), out Material made) && made != null) return made;

            made = new Material(stain) { name = stain.name + " (Drip)" };
            if (made.HasProperty(MainTexId)) made.SetTexture(MainTexId, picture);
            // the splat's bumps don't fit a thin line
            if (made.HasProperty(NormalMapId)) made.SetTexture(NormalMapId, null);
            made.DisableKeyword("_NORMALMAP");
            if (made.HasProperty("_USENORMALMAP")) made.SetFloat("_USENORMALMAP", 0.0f);
            _dripMaterials[(stain, picture)] = made;
            return made;
        }

        private bool TooClose(Vector3 start)
        {
            _all.RemoveAll(trail => trail == null || trail.IsFading);
            float sqr = MinSpacing * MinSpacing;
            for (int i = 0; i < _all.Count; i++)
            {
                if ((_all[i].Start - start).sqrMagnitude < sqr) return true;
            }
            return false;
        }

        private void Keep(DripTrail trail)
        {
            if (trail == null || trail.IsFading) return;
            _trails.Add(trail);
            _all.Add(trail);
        }

        /// <summary>Marks the stain as put back from a save rather than freshly splashed, so it doesn't start new drips.</summary>
        public void MarkRestored() => _restored = true;

        /// <summary>Called by a trail that's going away on its own (too many trails), so it isn't saved with the stain.</summary>
        public void Forget(DripTrail trail) => _trails.Remove(trail);

        /// <summary>Asks for a save once a drip has finished running, so it's kept as it ended up.</summary>
        public void RequestSave() => SaveGame.RequestSave();

        // cleaned away, washed off, or gone with its surface: its trails fade out after it
        private void OnDestroy()
        {
            // the whole scene closing takes the trails with it anyway
            if (!gameObject.scene.isLoaded) return;

            for (int i = _trails.Count - 1; i >= 0; i--)
            {
                if (_trails[i] != null) _trails[i].FadeOut();
            }
            _trails.Clear();
        }

        // ---------- saving ----------

        [System.Serializable]
        private class SavedTrail
        {
            public Vector3 Start;
            public List<DripTrail.Piece> Pieces = new List<DripTrail.Piece>();
        }

        [System.Serializable]
        private class State
        {
            public List<SavedTrail> Trails = new List<SavedTrail>();
        }

        string ISaveState.SaveState()
        {
            State state = new State();
            foreach (DripTrail trail in _trails)
            {
                if (trail == null || trail.IsFading || trail.Pieces.Count == 0) continue;
                SavedTrail saved = new SavedTrail { Start = trail.Start };
                saved.Pieces.AddRange(trail.Pieces);
                state.Trails.Add(saved);
            }
            // an empty state still marks it as put back, so it doesn't drip all over again
            return JsonUtility.ToJson(state);
        }

        void ISaveState.LoadState(string state)
        {
            _restored = true;
            State saved = null;
            try { saved = JsonUtility.FromJson<State>(state); }
            catch (System.Exception) { }
            _toRebuild = saved != null ? saved.Trails : null;
        }
    }
}
