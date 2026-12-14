using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// One drip of liquid running down a wall from a stain, leaving a thin trail behind it. Made by the stain's DecalDrips,
    /// which it belongs to: when the stain is cleaned away, its trails fade out with it. The trail is a row of thin pieces
    /// using the stain's own decal material, so it looks like the same liquid.
    /// Only so many trails exist at once (Max Drip Trails on the Master); past that the oldest fade away.
    /// </summary>
    public class DripTrail : MonoBehaviour
    {
        /// <summary>How a drip runs. Set by the stain it comes from.</summary>
        [System.Serializable]
        public class Settings
        {
            [Tooltip("Width of the trail where it leaves the stain, in metres. It thins out a little as it runs")]
            [Min(0.002f)] public float Width = 0.02f;
            [Tooltip("Shortest and longest a trail can run, in metres. Each drip picks a length in between")]
            public Vector2 Length = new Vector2(0.2f, 0.6f);
            [Tooltip("Speed the drip starts at, in metres a second. It slows down evenly until it stops at its length")]
            [Min(0.005f)] public float Speed = 0.25f;
            [Tooltip("How much the drip wanders left and right as it runs. 0 runs dead straight")]
            [Range(0.0f, 1.0f)] public float Wobble = 0.3f;
            [Tooltip("How much wider the blob where the drip stops is than the trail")]
            [Min(1.0f)] public float EndBlob = 1.6f;
        }

        /// <summary>One piece of the trail: a thin decal box on the wall.</summary>
        [System.Serializable]
        public struct Piece
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public Vector3 Scale;
        }

        /// <summary>How far apart the pieces are along the trail, in metres.</summary>
        public const float PieceSpacing = 0.03f;
        /// <summary>How far each piece reaches along the trail. Longer than the spacing so neighbours overlap into one line.</summary>
        public const float PieceLength = 0.055f;
        /// <summary>Thickness of each piece's decal box, into and out of the wall.</summary>
        public const float PieceDepth = 0.05f;
        /// <summary>Seconds a trail takes to fade away.</summary>
        public const float FadeTime = 1.5f;

        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int ProgressNoiseId = Shader.PropertyToID("_ProgressNoise");

        // the trails that count towards the limit, oldest first. ones fading away no longer count
        private static readonly List<DripTrail> _active = new List<DripTrail>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _active.Clear(); }

        /// <summary>The stain this trail belongs to. Null once the stain is gone.</summary>
        public DecalDrips Owner { get; private set; }
        /// <summary>Where the drip started, on the stain.</summary>
        public Vector3 Start { get; private set; }
        /// <summary>True once it's on its way out.</summary>
        public bool IsFading { get; private set; }
        /// <summary>The pieces laid so far, for saving.</summary>
        public IReadOnlyList<Piece> Pieces => _pieces;

        private readonly List<Piece> _pieces = new List<Piece>();
        private readonly List<Renderer> _renderers = new List<Renderer>();
        private Mesh _mesh;
        private Material _material;
        private MaterialPropertyBlock _block;

        /// <summary>A trail that starts running down the wall from start.</summary>
        public static DripTrail Run(DecalDrips owner, Mesh mesh, Material material, Vector3 start, Vector3 normal, Settings settings)
        {
            DripTrail trail = Make(owner, mesh, material, start);
            trail.StartCoroutine(trail.Drip(start, normal, settings));
            return trail;
        }

        /// <summary>A finished trail put back as it was, like from a save.</summary>
        public static DripTrail Rebuild(DecalDrips owner, Mesh mesh, Material material, Vector3 start, IList<Piece> pieces)
        {
            DripTrail trail = Make(owner, mesh, material, start);
            for (int i = 0; i < pieces.Count; i++) trail.AddPiece(pieces[i]);
            return trail;
        }

        private static DripTrail Make(DecalDrips owner, Mesh mesh, Material material, Vector3 start)
        {
            GameObject holder = new GameObject("DripTrail");
            holder.transform.position = start;
            DripTrail trail = holder.AddComponent<DripTrail>();
            trail.Owner = owner;
            trail.Start = start;
            trail._mesh = mesh;
            trail._material = material;
            trail._block = new MaterialPropertyBlock();

            _active.Add(trail);
            LimitTrails();
            return trail;
        }

        // over the limit: the oldest trails fade away, and their stains forget them
        private static void LimitTrails()
        {
            int max = GameMaster.Instance != null ? GameMaster.Instance.MaxDripTrails : 30;
            if (max <= 0) return;

            _active.RemoveAll(trail => trail == null);
            while (_active.Count > max) _active[0].FadeOut();
        }

        /// <summary>Fades the trail away and then deletes it. Called when its stain is cleaned, or when there are too many trails.</summary>
        public void FadeOut()
        {
            if (IsFading) return;
            IsFading = true;
            _active.Remove(this);
            if (Owner != null) Owner.Forget(this);
            Owner = null;

            StopAllCoroutines();
            if (isActiveAndEnabled) StartCoroutine(Fade());
            else Destroy(gameObject);
        }

        private IEnumerator Fade()
        {
            // the decal shader shows a piece by (progress * 1.2 - noise) / 0.2. With no noise picture the noise is a flat 1,
            // so only progress 0.83 to 1 does anything: fade across that, or it would just blink out
            bool noise = _material != null && _material.HasProperty(ProgressNoiseId) && _material.GetTexture(ProgressNoiseId) != null;
            for (float t = 0.0f; t < FadeTime; t += Time.deltaTime)
            {
                float shown = 1.0f - t / FadeTime;
                SetProgress(noise ? shown : (1.0f + 0.2f * shown) / 1.2f);
                yield return null;
            }
            Destroy(gameObject);
        }

        private void SetProgress(float progress)
        {
            _block.SetFloat(ProgressId, progress);
            for (int i = 0; i < _renderers.Count; i++)
            {
                if (_renderers[i] != null) _renderers[i].SetPropertyBlock(_block);
            }
        }

        private void OnDestroy()
        {
            _active.Remove(this);
            if (Owner != null) Owner.Forget(this);
        }

        // ---------- running down the wall ----------

        private IEnumerator Drip(Vector3 start, Vector3 normal, Settings settings)
        {
            float length = Random.Range(Mathf.Min(settings.Length.x, settings.Length.y), Mathf.Max(settings.Length.x, settings.Length.y));
            float speed = settings.Speed * Random.Range(0.8f, 1.2f);
            // slows evenly, so it comes to a stop right at its length
            float slowing = speed * speed / (2.0f * Mathf.Max(0.01f, length));
            float wobbleSeed = Random.Range(0.0f, 100.0f);

            Vector3 point = start;
            Vector3 lastPiece = start;
            float travelled = 0.0f;

            while (speed > 0.002f && travelled < length)
            {
                float step = speed * Time.deltaTime;
                speed -= slowing * Time.deltaTime;
                if (step <= 0.0f) { yield return null; continue; }

                // straight down the wall, leaning left and right a little as it goes
                Vector3 down = Vector3.ProjectOnPlane(Vector3.down, normal);
                if (down.sqrMagnitude < 0.0001f) break;
                down.Normalize();
                Vector3 side = Vector3.Cross(normal, down);
                float lean = (Mathf.PerlinNoise(wobbleSeed, travelled * 6.0f) - 0.5f) * 2.0f * settings.Wobble * 0.6f;
                Vector3 direction = (down + side * lean).normalized;

                // something sticking out of the wall right below stops it
                if (Physics.Raycast(point + normal * 0.01f, direction, step + 0.01f, ~0, QueryTriggerInteraction.Ignore)) break;

                // find the wall again under the new spot, so it follows the surface. no wall there means it ran off an edge
                if (!FindWall(point + direction * step, normal, out Vector3 next, out Vector3 nextNormal)) break;
                // the wall turned into a floor or a ledge: it pools there
                if (nextNormal.y > 0.7f || Vector3.Angle(nextNormal, normal) > 35.0f) break;

                travelled += Vector3.Distance(point, next);
                point = next;
                normal = nextNormal;

                if ((point - lastPiece).sqrMagnitude >= PieceSpacing * PieceSpacing)
                {
                    float width = settings.Width * Mathf.Lerp(1.0f, 0.65f, travelled / length);
                    LayPiece(lastPiece, point, normal, width, PieceLength);
                    lastPiece = point;
                }

                yield return null;
            }

            // a little blob where it stopped
            if (_pieces.Count > 0 || travelled > 0.0f)
            {
                float blob = settings.Width * settings.EndBlob;
                Vector3 down = Vector3.ProjectOnPlane(Vector3.down, normal).normalized;
                if (down.sqrMagnitude < 0.0001f) down = Vector3.ProjectOnPlane(Vector3.forward, normal).normalized;
                LayPiece(point - down * blob * 0.3f, point + down * blob * 0.3f, normal, blob, blob * 1.1f);
            }

            if (Owner != null) Owner.RequestSave();
        }

        private static bool FindWall(Vector3 near, Vector3 normal, out Vector3 point, out Vector3 surfaceNormal)
        {
            const float back = 0.04f;
            point = near;
            surfaceNormal = normal;

            RaycastHit[] hits = Physics.RaycastAll(near + normal * back, -normal, back + 0.06f, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            bool found = false;
            foreach (RaycastHit hit in hits)
            {
                if (!DecalAnchor.IsStaticSurface(hit.collider) || hit.distance >= nearest) continue;
                nearest = hit.distance;
                point = hit.point;
                surfaceNormal = hit.normal;
                found = true;
            }
            return found;
        }

        // a piece from one point on the wall to the next, its decal box flat against the wall (the box projects along its Y)
        private void LayPiece(Vector3 from, Vector3 to, Vector3 normal, float width, float length)
        {
            Vector3 along = Vector3.ProjectOnPlane(to - from, normal);
            if (along.sqrMagnitude < 0.000001f) along = Vector3.ProjectOnPlane(Vector3.down, normal);
            if (along.sqrMagnitude < 0.000001f) return;

            AddPiece(new Piece
            {
                Position = (from + to) * 0.5f,
                Rotation = Quaternion.LookRotation(along.normalized, normal),
                Scale = new Vector3(width, PieceDepth, length),
            });
        }

        private void AddPiece(Piece piece)
        {
            _pieces.Add(piece);
            if (_mesh == null || _material == null) return;

            GameObject part = new GameObject("Drip");
            part.transform.SetParent(transform, false);
            part.transform.SetPositionAndRotation(piece.Position, piece.Rotation);
            part.transform.localScale = piece.Scale;
            part.AddComponent<MeshFilter>().sharedMesh = _mesh;
            MeshRenderer renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _renderers.Add(renderer);
        }
    }
}
