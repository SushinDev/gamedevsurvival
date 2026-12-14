using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarterAssets
{
    /// <summary>
    /// Gives a model's meshes even UVs for tiled textures: every face gets the texture at the same size, Tiles Per Meter times a
    /// meter, by box-projecting each face from whichever side it faces most. It happens while Unity imports the model, so the
    /// model file itself is never changed, and turning it off brings the model's own UVs back.
    ///
    /// Right-click a model in the Project window: Even UVs > Turn On. That measures how the model's meshes are scaled in the
    /// open scene and in prefabs, so a mesh that's stretched (like a box scaled to a plank) still gets square tiles. Run it again
    /// after rescaling things. The settings are kept in the model's import settings (its .meta).
    /// </summary>
    public class EvenUVs : AssetPostprocessor
    {
        private const string Marker = "EvenUVs";

        [Serializable]
        private class MeshScale
        {
            public string mesh;
            public Vector3 scale = Vector3.one;
        }

        [Serializable]
        private class Settings
        {
            public string kind = Marker;
            public float tilesPerMeter = 1.0f;
            // Read/Write has to be on for the meshes to be changed while importing. True when Turn On switched it on, so
            // Turn Off can switch it back
            public bool turnedOnReadWrite;
            public List<MeshScale> scales = new List<MeshScale>();
        }

        public override uint GetVersion() => 2;

        private static Settings Read(AssetImporter importer)
        {
            if (importer == null || string.IsNullOrEmpty(importer.userData) || !importer.userData.Contains(Marker)) return null;
            try
            {
                Settings settings = JsonUtility.FromJson<Settings>(importer.userData);
                return settings != null && settings.kind == Marker ? settings : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private void OnPostprocessModel(GameObject root)
        {
            Settings settings = Read(assetImporter);
            if (settings == null) return;

            var done = new HashSet<Mesh>();
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = filter.sharedMesh;
                if (mesh == null || !done.Add(mesh)) continue;

                Vector3 scale = Vector3.one;
                foreach (MeshScale entry in settings.scales)
                {
                    if (entry.mesh == mesh.name) { scale = entry.scale; break; }
                }

                Apply(mesh, scale, settings.tilesPerMeter);
            }
        }

        /// <summary>Box-projects every triangle from its main facing side, splitting vertices where neighbouring triangles face different sides.</summary>
        private static void Apply(Mesh mesh, Vector3 scale, float tilesPerMeter)
        {
            // never touch a mesh that can't be read: everything would read as empty and the mesh would be wiped
            if (!mesh.isReadable || mesh.vertexCount == 0)
            {
                Debug.LogWarning("[Even UVs] Can't read " + mesh.name + ", so its UVs were left alone. Turn on Read/Write in the model's import settings.");
                return;
            }
            if (mesh.boneWeights.Length > 0 || mesh.blendShapeCount > 0) return;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                if (mesh.GetTopology(s) != MeshTopology.Triangles) return;
            }

            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Color[] colors = mesh.colors;
            bool hadTangents = mesh.tangents.Length > 0;
            var uvChannels = new List<Vector4>[8];
            for (int c = 1; c < 8; c++)
            {
                var list = new List<Vector4>();
                mesh.GetUVs(c, list);
                if (list.Count == vertices.Length) uvChannels[c] = list;
            }

            // the mesh's true size, for which way the tiles run on its top and bottom
            Vector3 size = Vector3.Scale(mesh.bounds.size, scale);

            var newVertices = new List<Vector3>();
            var newNormals = new List<Vector3>();
            var newColors = new List<Color>();
            var newUVs = new List<Vector2>();
            var newChannels = new List<Vector4>[8];
            for (int c = 1; c < 8; c++) if (uvChannels[c] != null) newChannels[c] = new List<Vector4>();

            var lookup = new Dictionary<long, int>();
            var submeshes = new List<int[]>();

            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                int[] triangles = mesh.GetTriangles(s);
                for (int t = 0; t + 2 < triangles.Length; t += 3)
                {
                    Vector3 a = Vector3.Scale(vertices[triangles[t]], scale);
                    Vector3 b = Vector3.Scale(vertices[triangles[t + 1]], scale);
                    Vector3 c = Vector3.Scale(vertices[triangles[t + 2]], scale);
                    Vector3 n = Vector3.Cross(b - a, c - a);

                    int axis = Mathf.Abs(n.x) >= Mathf.Abs(n.y) && Mathf.Abs(n.x) >= Mathf.Abs(n.z) ? 0 : Mathf.Abs(n.y) >= Mathf.Abs(n.z) ? 1 : 2;
                    int side = n[axis] >= 0.0f ? 1 : 0;

                    for (int k = 0; k < 3; k++)
                    {
                        int old = triangles[t + k];
                        long key = (long)old * 6 + axis * 2 + side;
                        if (!lookup.TryGetValue(key, out int index))
                        {
                            index = newVertices.Count;
                            lookup[key] = index;
                            newVertices.Add(vertices[old]);
                            if (normals.Length == vertices.Length) newNormals.Add(normals[old]);
                            if (colors.Length == vertices.Length) newColors.Add(colors[old]);
                            for (int ch = 1; ch < 8; ch++) if (newChannels[ch] != null) newChannels[ch].Add(uvChannels[ch][old]);
                            newUVs.Add(Project(Vector3.Scale(vertices[old], scale), axis, side == 1 ? 1.0f : -1.0f, size) * tilesPerMeter);
                        }
                        triangles[t + k] = index;
                    }
                }
                submeshes.Add(triangles);
            }

            mesh.Clear();
            if (newVertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(newVertices);
            if (newNormals.Count == newVertices.Count) mesh.SetNormals(newNormals);
            if (newColors.Count == newVertices.Count) mesh.SetColors(newColors);
            mesh.SetUVs(0, newUVs);
            for (int ch = 1; ch < 8; ch++) if (newChannels[ch] != null) mesh.SetUVs(ch, newChannels[ch]);
            mesh.subMeshCount = submeshes.Count;
            for (int s = 0; s < submeshes.Count; s++) mesh.SetTriangles(submeshes[s], s, false);
            mesh.RecalculateBounds();
            if (hadTangents) mesh.RecalculateTangents();
        }

        // sides keep up as up. the top and bottom run the tiles along the mesh's longer side, like wood grain on a table top
        private static Vector2 Project(Vector3 p, int axis, float sign, Vector3 size)
        {
            switch (axis)
            {
                case 0: return new Vector2(p.z * sign, p.y);
                case 2: return new Vector2(-p.x * sign, p.y);
                default:
                    return size.x >= size.z ? new Vector2(p.x, p.z * sign) : new Vector2(p.z, -p.x * sign);
            }
        }

        // ---- turning it on and off ----

        private static IEnumerable<ModelImporter> SelectedModels()
        {
            foreach (Object selected in Selection.objects)
            {
                if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(selected)) is ModelImporter importer) yield return importer;
            }
        }

        [MenuItem("Assets/Even UVs/Turn On (Measure Scales)")]
        private static void TurnOn()
        {
            foreach (ModelImporter importer in SelectedModels())
            {
                if (!string.IsNullOrEmpty(importer.userData) && Read(importer) == null)
                {
                    Debug.LogWarning("[Even UVs] " + importer.assetPath + " already keeps other data in its import settings, so it was left alone.");
                    continue;
                }

                Settings settings = Read(importer) ?? new Settings();
                settings.scales = Measure(importer.assetPath);
                if (!importer.isReadable)
                {
                    importer.isReadable = true;
                    settings.turnedOnReadWrite = true;
                }
                importer.userData = JsonUtility.ToJson(settings);
                importer.SaveAndReimport();
                Debug.Log("[Even UVs] On for " + importer.assetPath + ", " + settings.tilesPerMeter + " tiles per meter, " + settings.scales.Count + " meshes measured.");
            }
        }

        [MenuItem("Assets/Even UVs/Turn Off")]
        private static void TurnOff()
        {
            foreach (ModelImporter importer in SelectedModels())
            {
                Settings settings = Read(importer);
                if (settings == null) continue;
                if (settings.turnedOnReadWrite) importer.isReadable = false;
                importer.userData = "";
                importer.SaveAndReimport();
                Debug.Log("[Even UVs] Off for " + importer.assetPath + ". Its own UVs are back.");
            }
        }

        [MenuItem("Assets/Even UVs/Turn On (Measure Scales)", true)]
        [MenuItem("Assets/Even UVs/Turn Off", true)]
        private static bool HasModelSelected()
        {
            foreach (ModelImporter _ in SelectedModels()) return true;
            return false;
        }

        /// <summary>
        /// How each of the model's meshes is stretched where it's used, in the open scenes first and then in prefabs. Only
        /// textured uses count, since a plain color has nothing to tile. Uses that disagree are warned about, and the first is kept.
        /// </summary>
        private static List<MeshScale> Measure(string modelPath)
        {
            var found = new Dictionary<string, MeshScale>();
            var where = new Dictionary<string, string>();

            void Consider(MeshFilter filter, string place)
            {
                Mesh mesh = filter.sharedMesh;
                if (mesh == null || AssetDatabase.GetAssetPath(mesh) != modelPath) return;
                Renderer renderer = filter.GetComponent<Renderer>();
                if (renderer == null || !HasTexture(renderer)) return;

                Matrix4x4 m = filter.transform.localToWorldMatrix;
                Vector3 scale = new Vector3(m.MultiplyVector(Vector3.right).magnitude, m.MultiplyVector(Vector3.up).magnitude, m.MultiplyVector(Vector3.forward).magnitude);

                if (!found.TryGetValue(mesh.name, out MeshScale kept))
                {
                    found[mesh.name] = new MeshScale { mesh = mesh.name, scale = scale };
                    where[mesh.name] = place;
                    return;
                }

                // a different size is fine as long as the shape is stretched the same way
                Vector3 a = kept.scale / kept.scale.x, b = scale / scale.x;
                if (Mathf.Abs(a.y / b.y - 1.0f) > 0.02f || Mathf.Abs(a.z / b.z - 1.0f) > 0.02f)
                {
                    Debug.LogWarning("[Even UVs] " + mesh.name + " is stretched differently in " + place + " " + scale.ToString("F2") + " than in " +
                                     where[mesh.name] + " " + kept.scale.ToString("F2") + ". Its tiles will only be square in " + where[mesh.name] + ".");
                }
            }

            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                foreach (GameObject rootObject in scene.GetRootGameObjects())
                {
                    foreach (MeshFilter filter in rootObject.GetComponentsInChildren<MeshFilter>(true)) Consider(filter, "the scene's " + filter.name);
                }
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Array.IndexOf(AssetDatabase.GetDependencies(path, false), modelPath) < 0) continue;
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true)) Consider(filter, System.IO.Path.GetFileNameWithoutExtension(path));
            }

            return new List<MeshScale>(found.Values);
        }

        private static bool HasTexture(Renderer renderer)
        {
            foreach (Material material in renderer.sharedMaterials)
            {
                if (material != null && material.mainTexture != null) return true;
            }
            return false;
        }
    }
}
