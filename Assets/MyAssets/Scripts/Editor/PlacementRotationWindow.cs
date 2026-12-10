using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Tools > Placement Rotation: sets each item's Place Rotation while showing how it will sit once placed, on a floor
    /// with the player standing in front of it. Pick an item from the list (or select one in the Project or the scene),
    /// turn it with the buttons, and it's saved on the item's prefab straight away. Uses the same rotation and resting
    /// box as placing in the game, so what's shown here is what you get.
    /// </summary>
    public class PlacementRotationWindow : EditorWindow
    {
        private const string SearchFolder = "Assets/MyAssets";
        private const float PlayerDistance = 1.0f; // how far in front of the item the player marker stands

        private PreviewRenderUtility _preview;
        private Item _target;
        private GameObject _instance;
        private Item _instanceItem;

        private readonly List<Item> _items = new List<Item>();
        private string[] _itemNames = new string[0];
        private bool _onlyUnset;

        private bool _showBox = true;
        private bool _showPlayer = true;
        private float _orbitYaw = 35.0f;
        private float _orbitPitch = 25.0f;
        private float _zoom = 1.0f;

        private Mesh _quad, _capsule;
        private Material _floorMaterial, _playerMaterial, _lineMaterial;

        [MenuItem("Tools/Placement Rotation")]
        private static void Open()
        {
            var window = GetWindow<PlacementRotationWindow>("Placement Rotation");
            window.minSize = new Vector2(360, 460);
        }

        private void OnEnable()
        {
            _preview = new PreviewRenderUtility();
            _preview.camera.fieldOfView = 30.0f;
            _preview.camera.nearClipPlane = 0.01f;
            _preview.camera.farClipPlane = 100.0f;
            _preview.camera.clearFlags = CameraClearFlags.SolidColor;
            _preview.camera.backgroundColor = new Color(0.17f, 0.18f, 0.2f);
            _preview.lights[0].intensity = 1.2f;
            _preview.lights[0].transform.rotation = Quaternion.Euler(50.0f, 30.0f, 0.0f);
            _preview.lights[1].intensity = 0.6f;
            _preview.ambientColor = new Color(0.35f, 0.35f, 0.38f);

            _quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            _capsule = Resources.GetBuiltinResource<Mesh>("New-Capsule.fbx");
            _floorMaterial = MakeMaterial(new Color(0.42f, 0.43f, 0.45f));
            _playerMaterial = MakeMaterial(new Color(0.3f, 0.5f, 0.9f));

            RefreshList();
            Undo.undoRedoPerformed += OnUndoRedo;
            OnSelectionChange();
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            DestroyInstance();
            _preview?.Cleanup();
            _preview = null;
            if (_floorMaterial != null) DestroyImmediate(_floorMaterial);
            if (_playerMaterial != null) DestroyImmediate(_playerMaterial);
            if (_lineMaterial != null) DestroyImmediate(_lineMaterial);
        }

        private static Material MakeMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, color = color };
            return material;
        }

        private void OnUndoRedo() => Repaint();

        // picking an item in the Project or the scene shows it here. a scene copy of a prefab edits the prefab itself
        private void OnSelectionChange()
        {
            GameObject selected = Selection.activeGameObject;
            if (selected == null) return;

            Item item = selected.GetComponentInParent<Item>();
            if (item == null) return;

            if (!EditorUtility.IsPersistent(item))
            {
                Item source = PrefabUtility.GetCorrespondingObjectFromSource(item);
                if (source != null) item = source;
            }

            SetTarget(item);
            Repaint();
        }

        private void RefreshList()
        {
            _items.Clear();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { SearchFolder }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                Item item = prefab != null ? prefab.GetComponent<Item>() : null;
                if (item != null) _items.Add(item);
            }

            _items.Sort((a, b) => string.Compare(a.name, b.name, System.StringComparison.OrdinalIgnoreCase));
            _itemNames = new string[_items.Count];
            for (int i = 0; i < _items.Count; i++)
            {
                _itemNames[i] = _items[i].name + (_items[i].PlaceRotation == Vector3.zero ? "" : "  (set)");
            }
        }

        private void SetTarget(Item item)
        {
            if (item == _target && _instance != null) return;

            _target = item;
            _zoom = 1.0f;
            DestroyInstance();
            if (_target == null) return;

            // a copy just for the preview: it never touches the scene
            _instance = Instantiate(_target.gameObject);
            _instance.name = _target.name + " (placement preview)";
            foreach (Transform part in _instance.GetComponentsInChildren<Transform>(true))
            {
                part.gameObject.hideFlags = HideFlags.HideAndDontSave;
            }
            _instanceItem = _instance.GetComponent<Item>();
            _preview.AddSingleGO(_instance);
        }

        private void DestroyInstance()
        {
            if (_instance != null) DestroyImmediate(_instance);
            _instance = null;
            _instanceItem = null;
        }

        private void OnGUI()
        {
            if (_preview == null) OnEnable();

            DrawPicker();

            if (_target == null)
            {
                EditorGUILayout.HelpBox("Pick an item above, or select an item prefab in the Project or an item in the scene.", MessageType.Info);
                return;
            }

            // a copy made while the game runs would start running its game scripts, so the preview waits for edit mode
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                DestroyInstance();
                EditorGUILayout.HelpBox("Exit play mode to set placement rotations.", MessageType.Info);
                return;
            }

            if (_instance == null) SetTarget(_target);

            DrawRotationControls();

            Rect previewRect = GUILayoutUtility.GetRect(200, 200, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            HandlePreviewInput(previewRect);
            DrawPreview(previewRect);

            EditorGUILayout.LabelField("The blue capsule is you. Drag to look around, scroll to zoom.", EditorStyles.centeredGreyMiniLabel);
        }

        private void DrawPicker()
        {
            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                int index = _items.IndexOf(_target);
                int picked = EditorGUILayout.Popup(index, _itemNames);
                if (picked != index && picked >= 0) SetTarget(_items[picked]);

                if (GUILayout.Button("◀", GUILayout.Width(28))) Step(-1);
                if (GUILayout.Button("▶", GUILayout.Width(28))) Step(1);
                if (GUILayout.Button("Refresh", GUILayout.Width(60))) RefreshList();
            }

            _onlyUnset = EditorGUILayout.ToggleLeft("Arrows skip items that already have a rotation", _onlyUnset);

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.ObjectField("Editing", _target, typeof(Item), false);
            }
        }

        // the next or previous item in the list, skipping ones already set if asked
        private void Step(int direction)
        {
            if (_items.Count == 0) return;

            int index = _items.IndexOf(_target);
            for (int tries = 0; tries < _items.Count; tries++)
            {
                index = (index + direction + _items.Count) % _items.Count;
                if (!_onlyUnset || _items[index].PlaceRotation == Vector3.zero || _items[index] == _target)
                {
                    SetTarget(_items[index]);
                    return;
                }
            }
        }

        private void DrawRotationControls()
        {
            EditorGUILayout.Space(4);
            Vector3 rotation = _target.PlaceRotation;

            EditorGUI.BeginChangeCheck();
            rotation = EditorGUILayout.Vector3Field("Place Rotation", rotation);
            if (EditorGUI.EndChangeCheck()) SetRotation(rotation);

            DrawAxisRow("Tip forward/back (X)", 0);
            DrawAxisRow("Turn (Y)", 1);
            DrawAxisRow("Roll onto side (Z)", 2);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Lay Flat", "Lies it on its flattest side. Press again for the next flattest way"))) LayFlat();
                if (GUILayout.Button(new GUIContent("Upright", "No extra rotation: stands upright, front facing you"))) SetRotation(Vector3.zero);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                _showBox = EditorGUILayout.ToggleLeft("Show placement box", _showBox, GUILayout.Width(150));
                _showPlayer = EditorGUILayout.ToggleLeft("Show player", _showPlayer);
            }
        }

        // turns are added on top of the current rotation, around the item's own axis
        private void DrawAxisRow(string label, int axis)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(label, GUILayout.Width(130));
                foreach (float step in new[] { -90.0f, -15.0f, 15.0f, 90.0f })
                {
                    if (GUILayout.Button((step > 0 ? "+" : "") + step.ToString("0"), EditorStyles.miniButton))
                    {
                        Vector3 axisVector = Vector3.zero;
                        axisVector[axis] = 1.0f;
                        Quaternion turned = Quaternion.Euler(_target.PlaceRotation) * Quaternion.AngleAxis(step, axisVector);
                        SetRotation(Tidy(turned.eulerAngles));
                    }
                }
            }
        }

        // angles like 89.99998 or 270 read as 90 and -90
        private static Vector3 Tidy(Vector3 euler)
        {
            for (int i = 0; i < 3; i++)
            {
                float angle = Mathf.Round(euler[i] * 100.0f) / 100.0f;
                angle = Mathf.Repeat(angle + 180.0f, 360.0f) - 180.0f;
                if (Mathf.Approximately(angle, -180.0f)) angle = 180.0f;
                euler[i] = angle;
            }
            return euler;
        }

        private void SetRotation(Vector3 rotation)
        {
            var serialized = new SerializedObject(_target);
            serialized.FindProperty(nameof(Item.PlaceRotation)).vector3Value = rotation;
            if (!serialized.ApplyModifiedProperties()) return;

            if (EditorUtility.IsPersistent(_target)) AssetDatabase.SaveAssetIfDirty(_target);

            int index = _items.IndexOf(_target);
            if (index >= 0) _itemNames[index] = _target.name + (rotation == Vector3.zero ? "" : "  (set)");
        }

        private void LayFlat()
        {
            SetRotation(NextFlatRotation(PlayerInteraction.PlacementBounds(_instanceItem), _target.PlaceRotation));
        }

        /// <summary>
        /// Lying an item on its flattest side: tries the 24 square-on ways of setting it down and keeps the lowest. Each
        /// side it can lie on counts once, turned whichever way is nearest to how it's turned now. Already on one of
        /// those sides, it gives the next side (a pistol flips onto its other side); otherwise the side nearest to now.
        /// </summary>
        public static Vector3 NextFlatRotation(Bounds bounds, Vector3 currentEuler)
        {
            var poses = new List<(Quaternion pose, float height)>();
            for (int x = 0; x < 4; x++)
            for (int y = 0; y < 4; y++)
            for (int z = 0; z < 4; z++)
            {
                Quaternion pose = Quaternion.Euler(x * 90.0f, y * 90.0f, z * 90.0f);
                if (poses.FindIndex(other => Quaternion.Angle(other.pose, pose) < 1.0f) < 0) poses.Add((pose, HeightOf(bounds, pose)));
            }

            float lowest = float.MaxValue;
            foreach (var entry in poses) lowest = Mathf.Min(lowest, entry.height);

            // the sides it can lie flat on, each as the item's own direction that ends up pointing down
            Quaternion current = Quaternion.Euler(currentEuler);
            var sides = new List<Vector3>();
            var best = new List<Quaternion>();
            foreach (var entry in poses)
            {
                if (entry.height > lowest * 1.05f + 0.001f) continue;

                Vector3 down = Snap(Quaternion.Inverse(entry.pose) * Vector3.down);
                int side = sides.IndexOf(down);
                if (side < 0) { sides.Add(down); best.Add(entry.pose); }
                else if (Quaternion.Angle(current, entry.pose) < Quaternion.Angle(current, best[side])) best[side] = entry.pose;
            }

            int now = sides.IndexOf(Snap(Quaternion.Inverse(current) * Vector3.down));
            int pick = 0;
            if (now >= 0)
            {
                pick = (now + 1) % sides.Count;
            }
            else
            {
                for (int i = 1; i < best.Count; i++)
                {
                    if (Quaternion.Angle(current, best[i]) < Quaternion.Angle(current, best[pick])) pick = i;
                }
            }

            return Tidy(best[pick].eulerAngles);
        }

        private static Vector3 Snap(Vector3 direction)
        {
            return new Vector3(Mathf.Round(direction.x), Mathf.Round(direction.y), Mathf.Round(direction.z));
        }

        private static float HeightOf(Bounds bounds, Quaternion pose)
        {
            Vector3 size = bounds.size;
            return Mathf.Abs((pose * Vector3.right).y) * size.x +
                   Mathf.Abs((pose * Vector3.up).y) * size.y +
                   Mathf.Abs((pose * Vector3.forward).y) * size.z;
        }

        private void HandlePreviewInput(Rect rect)
        {
            Event e = Event.current;
            if (!rect.Contains(e.mousePosition) && e.type != EventType.MouseUp) return;

            if (e.type == EventType.MouseDrag)
            {
                _orbitYaw += e.delta.x * 0.5f;
                _orbitPitch = Mathf.Clamp(_orbitPitch + e.delta.y * 0.5f, -5.0f, 89.0f);
                e.Use();
                Repaint();
            }
            else if (e.type == EventType.ScrollWheel)
            {
                _zoom = Mathf.Clamp(_zoom * (1.0f + e.delta.y * 0.05f), 0.25f, 6.0f);
                e.Use();
                Repaint();
            }
        }

        private void DrawPreview(Rect rect)
        {
            if (Event.current.type != EventType.Repaint || _instance == null) return;

            // placed in front of a player standing at +Z, the same way placing in the game works it out
            Quaternion rotation = PlayerInteraction.PlaceRotationFacing(Vector3.forward, Vector3.up, _target);
            Bounds bounds = PlayerInteraction.PlacementBounds(_instanceItem);

            float lowest = float.MaxValue;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = new Vector3((corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                                            (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                                            (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
                lowest = Mathf.Min(lowest, (rotation * point).y);
            }

            Vector3 middle = rotation * bounds.center;
            Vector3 position = new Vector3(-middle.x, -lowest, -middle.z);
            _instance.transform.SetPositionAndRotation(position, rotation);

            float height = HeightOf(bounds, rotation);
            float size = Mathf.Max(0.15f, bounds.size.magnitude);
            Vector3 focus = new Vector3(0.0f, height * 0.5f, 0.0f);
            float distance = size * 2.6f * _zoom;

            Quaternion orbit = Quaternion.Euler(_orbitPitch, _orbitYaw + 180.0f, 0.0f);
            _preview.camera.transform.SetPositionAndRotation(focus - orbit * Vector3.forward * distance, orbit);

            // always ended, even if something goes wrong part way: a preview left half rendered can take the editor down
            _preview.BeginPreview(rect, GUIStyle.none);
            Texture image;
            try
            {
                float floorSize = Mathf.Max(3.0f, size * 6.0f);
                _preview.DrawMesh(_quad, Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(90.0f, 0.0f, 0.0f), Vector3.one * floorSize), _floorMaterial, 0);

                if (_showPlayer && _capsule != null)
                {
                    _preview.DrawMesh(_capsule, Matrix4x4.TRS(new Vector3(0.0f, 0.9f, PlayerDistance + 0.3f), Quaternion.identity, new Vector3(0.6f, 0.9f, 0.6f)), _playerMaterial, 0);
                }

                _preview.Render(true);

                // the box it's placed by, as an outline drawn over the render
                if (_showBox) DrawWireBox(_preview.camera, position + rotation * bounds.center, rotation, bounds.size);
            }
            finally
            {
                image = _preview.EndPreview();
            }

            GUI.DrawTexture(rect, image, ScaleMode.StretchToFill, false);
        }

        // the 12 edges of a box, drawn straight onto what the preview camera just rendered
        private void DrawWireBox(Camera camera, Vector3 middle, Quaternion rotation, Vector3 size)
        {
            if (_lineMaterial == null)
            {
                _lineMaterial = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
                _lineMaterial.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            }

            Vector3 half = size * 0.5f;
            var corners = new Vector3[8];
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 local = new Vector3((corner & 1) == 0 ? -half.x : half.x, (corner & 2) == 0 ? -half.y : half.y, (corner & 4) == 0 ? -half.z : half.z);
                corners[corner] = middle + rotation * local;
            }

            GL.PushMatrix();
            GL.LoadProjectionMatrix(camera.projectionMatrix);
            GL.modelview = camera.worldToCameraMatrix;
            _lineMaterial.SetPass(0);
            GL.Begin(GL.LINES);
            GL.Color(new Color(0.55f, 0.9f, 1.0f, 1.0f));
            for (int a = 0; a < 8; a++)
            {
                for (int bit = 1; bit < 8; bit <<= 1)
                {
                    int b = a | bit;
                    if (b == a) continue;
                    GL.Vertex(corners[a]);
                    GL.Vertex(corners[b]);
                }
            }
            GL.End();
            GL.PopMatrix();
        }
    }
}
