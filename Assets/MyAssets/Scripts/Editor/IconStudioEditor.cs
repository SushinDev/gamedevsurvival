using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.ProBuilder;

namespace StarterAssets
{
    /// <summary>The Inspector for Icon Studio: preview and take the pictures.</summary>
    [CustomEditor(typeof(IconStudio))]
    public class IconStudioEditor : Editor
    {
        private int _selected;
        private Texture2D _preview;

        private void OnDisable()
        {
            if (_preview != null) DestroyImmediate(_preview);
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var studio = (IconStudio)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Take Pictures", EditorStyles.boldLabel);
            if (studio.Shots.Count == 0)
            {
                EditorGUILayout.HelpBox("Add a shot to the Shots list above.", MessageType.Info);
                return;
            }

            var names = new string[studio.Shots.Count];
            for (int i = 0; i < names.Length; i++) names[i] = (i + 1) + ". " + studio.Shots[i].Name;
            _selected = EditorGUILayout.Popup("Shot", Mathf.Clamp(_selected, 0, names.Length - 1), names);
            IconStudio.Shot shot = studio.Shots[_selected];

            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Preview"))
                {
                    if (_preview != null) DestroyImmediate(_preview);
                    _preview = Render(studio, shot);
                }

                if (GUILayout.Button("Take Picture")) Take(studio, shot);
                if (GUILayout.Button("Take All") &&
                    EditorUtility.DisplayDialog("Icon Studio", "Take all " + studio.Shots.Count + " pictures again, replacing the old ones?", "Take All", "Cancel"))
                {
                    foreach (IconStudio.Shot each in studio.Shots) Take(studio, each);
                }

                EditorGUILayout.EndHorizontal();
            }

            if (_preview != null)
            {
                Rect area = GUILayoutUtility.GetAspectRect(1.0f, GUILayout.MaxWidth(256.0f));
                GUI.DrawTexture(area, _preview, ScaleMode.ScaleToFit);

                // thirds, to line things up with
                var line = new Color(1.0f, 1.0f, 1.0f, 0.35f);
                for (int i = 1; i <= 2; i++)
                {
                    EditorGUI.DrawRect(new Rect(area.x + area.width * i / 3.0f, area.y, 1.0f, area.height), line);
                    EditorGUI.DrawRect(new Rect(area.x, area.y + area.height * i / 3.0f, area.width, 1.0f), line);
                }
            }
        }

        /// <summary>Takes a shot, saves it as a sprite and gives it to its store entry. Returns the sprite.</summary>
        public static Sprite Take(IconStudio studio, IconStudio.Shot shot)
        {
            Texture2D picture = Render(studio, shot);
            if (picture == null) return null;

            Directory.CreateDirectory(studio.Folder);
            string file = shot.Name;
            foreach (char bad in Path.GetInvalidFileNameChars()) file = file.Replace(bad, '_');
            string path = studio.Folder + "/" + file + ".png";

            File.WriteAllBytes(path, picture.EncodeToPNG());
            DestroyImmediate(picture);
            AssetDatabase.ImportAsset(path);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single || !importer.mipmapEnabled)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                // shown much smaller than it is, so without these it would sparkle
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            Assign(studio.Store, shot.StoreEntry, sprite);
            return sprite;
        }

        private static void Assign(StoreApp store, string entry, Sprite sprite)
        {
            if (store == null || string.IsNullOrEmpty(entry)) return;

            Undo.RecordObject(store, "Set store picture");
            bool found = false;

            foreach (StoreItem item in store.Items)
            {
                if (item.Name != entry) continue;
                item.Picture = sprite;
                found = true;
            }

            foreach (HomeImprovement improvement in store.Improvements)
            {
                if (improvement.Name != entry) continue;
                improvement.Picture = sprite;
                found = true;
            }

            if (!found)
            {
                Debug.LogWarning("Icon Studio: the store has no item or improvement called '" + entry + "'.", store);
                return;
            }

            EditorUtility.SetDirty(store);
            PrefabUtility.RecordPrefabInstancePropertyModifications(store);
        }

        /// <summary>The picture a shot would take, or null if it isn't set up. The scene is left as it was.</summary>
        public static Texture2D Render(IconStudio studio, IconStudio.Shot shot)
        {
            bool inPlace = shot.Place == IconStudio.Placement.WhereItIs;
            if (studio.ViewCamera == null || shot.Subject == null || (!inPlace && studio.ItemSpot == null))
            {
                Debug.LogWarning("Icon Studio: '" + shot.Name + "' needs a View Camera, a Subject" + (inPlace ? "." : " and an Item Spot."), studio);
                return null;
            }

            var temporary = new List<Object>();
            var switched = new List<(GameObject, bool)>();
            var points = new List<Vector3>();

            try
            {
                Switch(shot.ShowForShot, true, switched);
                Switch(shot.HideForShot, false, switched);

                if (inPlace)
                {
                    foreach (MeshRenderer renderer in shot.Subject.GetComponentsInChildren<MeshRenderer>())
                    {
                        if (renderer.enabled) AddPoints(points, MeshOf(renderer, temporary), renderer.transform.localToWorldMatrix);
                    }
                }
                else
                {
                    // whatever was left standing on the spot
                    var onSpot = new List<GameObject>();
                    foreach (Transform child in studio.ItemSpot) onSpot.Add(child.gameObject);
                    Switch(onSpot.ToArray(), false, switched);

                    Stage(studio, shot, temporary, points);
                }

                if (points.Count == 0)
                {
                    Debug.LogWarning("Icon Studio: '" + shot.Name + "' has nothing visible to photograph.", studio);
                    return null;
                }

                return Photograph(studio, shot, points, temporary);
            }
            finally
            {
                foreach (Object made in temporary) DestroyImmediate(made);
                for (int i = switched.Count - 1; i >= 0; i--) switched[i].Item1.SetActive(switched[i].Item2);
            }
        }

        private static void Switch(GameObject[] objects, bool on, List<(GameObject, bool)> switched)
        {
            foreach (GameObject thing in objects)
            {
                if (thing == null) continue;
                switched.Add((thing, thing.activeSelf));
                thing.SetActive(on);
            }
        }

        // stands a look-alike of the subject (only its meshes, so none of its scripts run) on the item spot
        private static void Stage(IconStudio studio, IconStudio.Shot shot, List<Object> temporary, List<Vector3> points)
        {
            Transform subject = shot.Subject.transform;
            Vector3 spot = studio.ItemSpot.position;
            Quaternion turn = studio.ItemSpot.rotation * Quaternion.Euler(shot.Rotation) * subject.rotation;
            Matrix4x4 place = Matrix4x4.TRS(spot, turn, subject.lossyScale);

            var parts = new List<(Transform, Matrix4x4)>();
            Copy(subject, place, temporary, parts, points);

            var crate = shot.Subject.GetComponent<Crate>();
            if (crate != null && shot.Contents != null) FillCrate(shot, crate, place, temporary, parts, points);

            if (points.Count == 0) return;

            // middled over the spot, and kept out of the surface under it
            var bounds = new Bounds(points[0], Vector3.zero);
            foreach (Vector3 point in points) bounds.Encapsulate(point);

            Vector3 move = spot - bounds.center;
            if (studio.Surface != null) move.y += Mathf.Max(0.0f, studio.Surface.bounds.max.y - (bounds.min.y + move.y));

            for (int i = 0; i < points.Count; i++) points[i] += move;
            foreach (var part in parts) part.Item1.position += move;
        }

        private static void Copy(Transform subject, Matrix4x4 place, List<Object> temporary, List<(Transform, Matrix4x4)> parts, List<Vector3> points)
        {
            foreach (Renderer renderer in subject.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.enabled || !IsShown(renderer.transform, subject)) continue;

                Mesh mesh = MeshOf(renderer, temporary);
                if (mesh == null) continue;

                Matrix4x4 matrix = place * subject.worldToLocalMatrix * renderer.transform.localToWorldMatrix;

                var made = new GameObject("Icon Studio part") { hideFlags = HideFlags.HideAndDontSave };
                made.transform.SetPositionAndRotation(matrix.GetColumn(3), matrix.rotation);
                made.transform.localScale = matrix.lossyScale;
                made.AddComponent<MeshFilter>().sharedMesh = mesh;
                made.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;

                temporary.Add(made);
                parts.Add((made.transform, matrix));
                AddPoints(points, mesh, made.transform.localToWorldMatrix);
            }
        }

        // switched on within the subject. the subject itself may be off, like an improvement that isn't bought
        private static bool IsShown(Transform part, Transform subject)
        {
            for (Transform t = part; t != null && t != subject; t = t.parent)
            {
                if (!t.gameObject.activeSelf) return false;
            }

            return true;
        }

        // laid out in a grid on the crate's floor, much as the crate does it in the game
        private static void FillCrate(IconStudio.Shot shot, Crate crate, Matrix4x4 place, List<Object> temporary,
            List<(Transform, Matrix4x4)> parts, List<Vector3> points)
        {
            int count = Mathf.Min(shot.ContentsCount, crate.Capacity);
            if (count <= 0) return;

            Vector3 size = crate.InsideSize;
            int columns = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(count * size.x / Mathf.Max(0.01f, size.z))), 1, count);
            int rows = Mathf.CeilToInt((float)count / columns);
            float floor = crate.InsideCenter.y - size.y * 0.5f;
            Transform content = shot.Contents.transform;

            // how far the content's origin is above its own underside
            float lowest = float.MaxValue;
            foreach (MeshRenderer renderer in shot.Contents.GetComponentsInChildren<MeshRenderer>())
            {
                Mesh mesh = MeshOf(renderer, temporary);
                if (mesh == null) continue;
                foreach (Vector3 vertex in mesh.vertices)
                {
                    Vector3 local = content.InverseTransformPoint(renderer.transform.TransformPoint(vertex));
                    lowest = Mathf.Min(lowest, (content.rotation * Vector3.Scale(local, content.lossyScale)).y);
                }
            }

            for (int i = 0; i < count; i++)
            {
                var spot = new Vector3(
                    crate.InsideCenter.x - size.x * 0.5f + (i % columns + 0.5f) * size.x / columns,
                    floor - (lowest < float.MaxValue ? lowest : 0.0f),
                    crate.InsideCenter.z - size.z * 0.5f + (i / columns + 0.5f) * size.z / rows);

                // spots are in the crate's own space
                Vector3 world = place.MultiplyPoint3x4(spot);
                Matrix4x4 at = Matrix4x4.TRS(world, place.rotation * content.rotation, content.lossyScale);
                Copy(content, at, temporary, parts, points);
            }
        }

        private static Mesh MeshOf(Renderer renderer, List<Object> temporary)
        {
            if (renderer is SkinnedMeshRenderer skinned) return skinned.sharedMesh;
            if (!(renderer is MeshRenderer)) return null;
            if (renderer.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null) return filter.sharedMesh;

            // a ProBuilder shape in a prefab has no mesh until it's in a scene, so one is made from its faces
            if (!renderer.TryGetComponent(out ProBuilderMesh shape) || shape.faceCount == 0) return null;

            var mesh = new Mesh { name = "Icon Studio mesh", hideFlags = HideFlags.HideAndDontSave };
            var vertices = new List<Vector3>(shape.positions);
            mesh.SetVertices(vertices);
            if (shape.textures != null && shape.textures.Count == vertices.Count) mesh.SetUVs(0, new List<Vector2>(shape.textures));

            mesh.subMeshCount = Mathf.Max(1, renderer.sharedMaterials.Length);
            var triangles = new List<int>[mesh.subMeshCount];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = new List<int>();
            foreach (Face face in shape.faces) triangles[Mathf.Clamp(face.submeshIndex, 0, triangles.Length - 1)].AddRange(face.indexes);
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);

            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            temporary.Add(mesh);
            return mesh;
        }

        private static void AddPoints(List<Vector3> points, Mesh mesh, Matrix4x4 matrix)
        {
            if (mesh == null) return;
            foreach (Vector3 vertex in mesh.vertices) points.Add(matrix.MultiplyPoint3x4(vertex));
        }

        private static Texture2D Photograph(IconStudio studio, IconStudio.Shot shot, List<Vector3> points, List<Object> temporary)
        {
            var holder = new GameObject("Icon Studio camera") { hideFlags = HideFlags.HideAndDontSave };
            temporary.Add(holder);
            var camera = holder.AddComponent<Camera>();
            camera.CopyFrom(studio.ViewCamera);
            camera.enabled = false;
            camera.fieldOfView = shot.OwnFieldOfView > 0.0f ? shot.OwnFieldOfView : studio.FieldOfView;
            camera.nearClipPlane = 0.01f;

            Quaternion look = shot.OwnViewAngle
                ? Quaternion.Euler(shot.ViewAngle.x, shot.ViewAngle.y, 0.0f)
                : studio.ViewCamera.transform.rotation;

            var bounds = new Bounds(points[0], Vector3.zero);
            foreach (Vector3 point in points) bounds.Encapsulate(point);

            // back off and aim until the subject, as seen, fills the right amount of the picture
            float tan = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float distance = Mathf.Max(0.05f, bounds.extents.magnitude / tan);
            Vector3 aim = bounds.center;
            Quaternion inverse = Quaternion.Inverse(look);

            for (int pass = 0; pass < 20; pass++)
            {
                Vector3 eye = aim - look * Vector3.forward * distance;
                var low = new Vector2(float.MaxValue, float.MaxValue);
                var high = new Vector2(float.MinValue, float.MinValue);

                foreach (Vector3 point in points)
                {
                    Vector3 seen = inverse * (point - eye);
                    float depth = Mathf.Max(0.001f, seen.z) * tan;
                    var on = new Vector2(seen.x / depth, seen.y / depth);   // -1 to 1 across the picture
                    low = Vector2.Min(low, on);
                    high = Vector2.Max(high, on);
                }

                Vector2 middle = (low + high) * 0.5f;
                aim += look * new Vector3(middle.x, middle.y, 0.0f) * (distance * tan);

                float filled = Mathf.Max(high.x - low.x, high.y - low.y) * 0.5f;
                distance = Mathf.Max(0.05f, distance * Mathf.Lerp(1.0f, filled / shot.Fill, 0.8f));
            }

            aim -= look * new Vector3(shot.Offset.x, shot.Offset.y, 0.0f) * (distance * tan * 2.0f);
            camera.transform.SetPositionAndRotation(aim - look * Vector3.forward * distance, look);

            // drawn several times bigger and shrunk down, for smooth edges
            var big = RenderTexture.GetTemporary(studio.Size * 4, studio.Size * 4, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            var half = RenderTexture.GetTemporary(studio.Size * 2, studio.Size * 2, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var small = RenderTexture.GetTemporary(studio.Size, studio.Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture before = RenderTexture.active;

            camera.targetTexture = big;
            camera.Render();
            camera.targetTexture = null;
            Graphics.Blit(big, half);
            Graphics.Blit(half, small);

            RenderTexture.active = small;
            var picture = new Texture2D(studio.Size, studio.Size, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, studio.Size, studio.Size), 0, 0);
            picture.Apply();

            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(big);
            RenderTexture.ReleaseTemporary(half);
            RenderTexture.ReleaseTemporary(small);
            return picture;
        }
    }
}
