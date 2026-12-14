using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Tools > Held Item View: shows an item the way the player sees it in their hand, through the first person camera,
    /// or at their mouth while it's being eaten, and sets where it sits. Pick an item from the list (or select one in the
    /// Project or the scene), move and turn it, and it's saved on the item's prefab straight away. Uses the player
    /// prefab's own camera, Hold Point, Mouth Offset and chewing, so what's shown here is what you get.
    /// </summary>
    public class HeldItemViewWindow : EditorWindow
    {
        private const string SearchFolder = "Assets/MyAssets";
        private const string PlayerPrefabPath = "Assets/MyAssets/Prefabs/Player Variant.prefab";
        private const float Aspect = 16.0f / 9.0f;

        private enum ViewMode { Held, Eating }

        private PreviewRenderUtility _preview;
        private Item _target;       // picked in the list
        private Item _shown;        // what's shown and edited: the target, or what it turns into once bitten while eating
        private GameObject _root;   // stands in for the camera, at the origin looking down +Z
        private Transform _holdPoint;
        private GameObject _instance;

        private readonly List<Item> _items = new List<Item>();
        private string[] _itemNames = new string[0];
        private bool _onlyEaten;

        private ViewMode _mode = ViewMode.Held;
        private bool _chew = true;
        private bool _showRoom = true;
        private double _lastRepaint;

        // the player's own settings, read from the player prefab
        private bool _playerFound;
        private Vector3 _holdPointPosition = new Vector3(0.25f, 0.0f, 0.75f);
        private Quaternion _holdPointRotation = Quaternion.identity;
        private float _fieldOfView = 75.0f, _nearClip = 0.2f, _eyeHeight = 1.4f;
        private Vector3 _mouthOffset = new Vector3(0.0f, -0.18f, 0.45f);
        private float _chewSpeed = 4.0f, _chewBob = 0.035f, _chewTilt = 8.0f;

        private Mesh _quad;
        private Material _floorMaterial, _wallMaterial;

        [MenuItem("Tools/Held Item View")]
        private static void Open()
        {
            var window = GetWindow<HeldItemViewWindow>("Held Item View");
            window.minSize = new Vector2(380, 520);
        }

        // the Item component's right-click menu
        [MenuItem("CONTEXT/Item/Held Item View")]
        private static void OpenFromInspector(MenuCommand command) => ShowItem(command.context as Item, false);

        /// <summary>Opens the window on an item, in its hand or at the mouth. A scene copy of a prefab shows the prefab.</summary>
        public static HeldItemViewWindow ShowItem(Item item, bool eating)
        {
            var window = GetWindow<HeldItemViewWindow>("Held Item View");
            window.minSize = new Vector2(380, 520);
            if (item != null && !EditorUtility.IsPersistent(item))
            {
                Item source = PrefabUtility.GetCorrespondingObjectFromSource(item);
                if (source != null) item = source;
            }

            window._mode = eating ? ViewMode.Eating : ViewMode.Held;
            window.SetTarget(item);
            window.Repaint();
            return window;
        }

        private void OnEnable()
        {
            ReadPlayer();

            _preview = new PreviewRenderUtility();
            _preview.camera.fieldOfView = _fieldOfView;
            _preview.camera.nearClipPlane = _nearClip;
            _preview.camera.farClipPlane = 100.0f;
            _preview.camera.clearFlags = CameraClearFlags.SolidColor;
            _preview.camera.backgroundColor = new Color(0.17f, 0.18f, 0.2f);
            _preview.lights[0].intensity = 1.2f;
            _preview.lights[0].transform.rotation = Quaternion.Euler(50.0f, 30.0f, 0.0f);
            _preview.lights[1].intensity = 0.6f;
            _preview.ambientColor = new Color(0.35f, 0.35f, 0.38f);

            _quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            _floorMaterial = MakeMaterial(new Color(0.42f, 0.43f, 0.45f));
            _wallMaterial = MakeMaterial(new Color(0.55f, 0.53f, 0.5f));

            RefreshList();
            Undo.undoRedoPerformed += OnUndoRedo;
            EditorApplication.update += OnEditorUpdate;
            OnSelectionChange();
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            EditorApplication.update -= OnEditorUpdate;
            DestroyRoot();
            _preview?.Cleanup();
            _preview = null;
            if (_floorMaterial != null) DestroyImmediate(_floorMaterial);
            if (_wallMaterial != null) DestroyImmediate(_wallMaterial);
        }

        private static Material MakeMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            return new Material(shader) { hideFlags = HideFlags.HideAndDontSave, color = color };
        }

        private void OnUndoRedo() => Repaint();

        // chewing moves, so keep redrawing while it's shown, about 30 times a second
        private void OnEditorUpdate()
        {
            if (_mode != ViewMode.Eating || !_chew || _instance == null) return;
            if (EditorApplication.timeSinceStartup - _lastRepaint < 1.0 / 30.0) return;

            _lastRepaint = EditorApplication.timeSinceStartup;
            Repaint();
        }

        /// <summary>
        /// Where the Hold Point sits from the camera, the camera's lens, the mouth and the chewing, all from the player
        /// prefab. In the game the camera sits on the player's Camera Transform, which the Mouth Offset is measured from.
        /// </summary>
        private void ReadPlayer()
        {
            _playerFound = false;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            PlayerInteraction player = prefab != null ? prefab.GetComponentInChildren<PlayerInteraction>(true) : null;
            if (player == null || player.HoldPoint == null) return;

            Transform hold = player.HoldPoint;
            Camera camera = hold.GetComponentInParent<Camera>(true);
            Transform eye = camera != null ? camera.transform : hold.parent;
            if (eye == null) return;

            _holdPointPosition = eye.InverseTransformPoint(hold.position);
            _holdPointRotation = Quaternion.Inverse(eye.rotation) * hold.rotation;
            if (camera != null)
            {
                _fieldOfView = camera.fieldOfView;
                _nearClip = camera.nearClipPlane;
            }

            Transform cameraRoot = player.CameraTransform != null ? player.CameraTransform : eye;
            _eyeHeight = Mathf.Max(0.5f, cameraRoot.position.y - player.transform.position.y);
            _mouthOffset = player.MouthOffset;
            _chewSpeed = player.ChewSpeed;
            _chewBob = player.ChewBob;
            _chewTilt = player.ChewTilt;
            _playerFound = true;
        }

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
                if (item != null && (!_onlyEaten || item.HoldToConsume)) _items.Add(item);
            }

            _items.Sort((a, b) => string.Compare(a.name, b.name, System.StringComparison.OrdinalIgnoreCase));
            _itemNames = new string[_items.Count];
            for (int i = 0; i < _items.Count; i++)
            {
                _itemNames[i] = _items[i].name + (_items[i].HoldToConsume ? "  (eaten)" : "");
            }
        }

        // eating turns some items into something else the moment it starts (a live rat into a dead one), so that's what's at the mouth
        private Item ShownFor(Item target)
        {
            if (target == null || _mode != ViewMode.Eating || target.BittenPrefab == null) return target;

            Item bitten = target.BittenPrefab.GetComponent<Item>();
            return bitten != null ? bitten : target;
        }

        private void SetTarget(Item item)
        {
            Item shown = ShownFor(item);
            if (item == _target && shown == _shown && _instance != null) return;

            _target = item;
            _shown = shown;
            DestroyRoot();
            if (_shown == null || _preview == null) return;

            // copies just for the preview: they never touch the scene
            _root = new GameObject("Held Item View camera");
            _holdPoint = new GameObject("Hold Point").transform;
            _holdPoint.SetParent(_root.transform, false);
            _holdPoint.SetLocalPositionAndRotation(_holdPointPosition, _holdPointRotation);

            _instance = Instantiate(_shown.gameObject, _holdPoint, false);
            _instance.name = _shown.name + " (held preview)";
            foreach (Transform part in _root.GetComponentsInChildren<Transform>(true))
            {
                part.gameObject.hideFlags = HideFlags.HideAndDontSave;
            }
            _preview.AddSingleGO(_root);
        }

        private void DestroyRoot()
        {
            if (_root != null) DestroyImmediate(_root);
            _root = null;
            _holdPoint = null;
            _instance = null;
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
                DestroyRoot();
                EditorGUILayout.HelpBox("Exit play mode to preview held items.", MessageType.Info);
                return;
            }

            if (!_playerFound)
            {
                EditorGUILayout.HelpBox("Couldn't read the camera and Hold Point from " + PlayerPrefabPath + ", so the view uses guesses.", MessageType.Warning);
            }

            if (_instance == null || ShownFor(_target) != _shown) SetTarget(_target);

            DrawControls();

            Rect area = GUILayoutUtility.GetRect(200, 200, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            DrawPreview(Fit(area));

            EditorGUILayout.LabelField("Through the player's camera (" + _fieldOfView.ToString("0") + "° view, " + Aspect.ToString("0.##") +
                                       " screen). Drag a field's label to slide it.", EditorStyles.centeredGreyMiniLabel);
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
                if (GUILayout.Button("Refresh", GUILayout.Width(60)))
                {
                    ReadPlayer();
                    RefreshList();
                    DestroyRoot();
                }
            }

            EditorGUI.BeginChangeCheck();
            _onlyEaten = EditorGUILayout.ToggleLeft("Only list items that are eaten bit by bit (Hold To Consume)", _onlyEaten);
            if (EditorGUI.EndChangeCheck()) RefreshList();

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.ObjectField("Editing", _shown != null ? _shown : _target, typeof(Item), false);
            }
        }

        private void Step(int direction)
        {
            if (_items.Count == 0) return;

            int index = _items.IndexOf(_target);
            index = (index + direction + _items.Count) % _items.Count;
            SetTarget(_items[index]);
        }

        private void DrawControls()
        {
            EditorGUILayout.Space(4);
            _mode = (ViewMode)GUILayout.Toolbar((int)_mode, new[] { "Held", "Eating" });

            if (_mode == ViewMode.Eating)
            {
                if (!_target.HoldToConsume)
                {
                    EditorGUILayout.HelpBox(_target.name + " isn't Hold To Consume, so it never goes to the mouth in the game.", MessageType.None);
                }
                if (_shown != _target)
                {
                    EditorGUILayout.HelpBox(_target.name + " turns into " + _shown.name + " once it's bitten, so that's what's shown and edited here.", MessageType.None);
                }
            }

            var serialized = new SerializedObject(_shown);
            serialized.Update();

            if (_mode == ViewMode.Held)
            {
                DrawVector(serialized, nameof(Item.HoldPosition), "Hold Position", false);
                DrawVector(serialized, nameof(Item.HoldRotation), "Hold Rotation", true);
            }
            else
            {
                DrawVector(serialized, nameof(Item.MouthPosition), "Mouth Position", false);
                DrawVector(serialized, nameof(Item.MouthRotation), "Mouth Rotation", true);
                EditorGUILayout.LabelField("Mouth Position is from the player's Mouth Offset, along the camera. Mouth Rotation is added on top of Hold Rotation.",
                                           EditorStyles.wordWrappedMiniLabel);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Reset " + (_mode == ViewMode.Held ? "Hold" : "Mouth")))
                {
                    if (_mode == ViewMode.Held)
                    {
                        serialized.FindProperty(nameof(Item.HoldPosition)).vector3Value = Vector3.zero;
                        serialized.FindProperty(nameof(Item.HoldRotation)).vector3Value = Vector3.zero;
                    }
                    else
                    {
                        serialized.FindProperty(nameof(Item.MouthPosition)).vector3Value = Vector3.zero;
                        serialized.FindProperty(nameof(Item.MouthRotation)).vector3Value = Vector3.zero;
                    }
                }
            }

            if (serialized.ApplyModifiedProperties() && EditorUtility.IsPersistent(_shown)) AssetDatabase.SaveAssetIfDirty(_shown);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(_mode != ViewMode.Eating))
                {
                    _chew = EditorGUILayout.ToggleLeft("Chewing", _chew, GUILayout.Width(80));
                }
                _showRoom = EditorGUILayout.ToggleLeft("Show floor and wall", _showRoom);
            }

            string clipping = ClipWarning();
            if (clipping != null) EditorGUILayout.HelpBox(clipping, MessageType.Warning);
        }

        // a vector field, then a row of nudges for each axis
        private static void DrawVector(SerializedObject serialized, string property, string label, bool rotation)
        {
            SerializedProperty field = serialized.FindProperty(property);
            EditorGUILayout.PropertyField(field, new GUIContent(label));

            float[] steps = rotation ? new[] { -15.0f, -5.0f, 5.0f, 15.0f } : new[] { -0.05f, -0.01f, 0.01f, 0.05f };
            string[] axes = rotation ? new[] { "X tip", "Y turn", "Z roll" } : new[] { "X right", "Y up", "Z fwd" };

            using (new EditorGUILayout.HorizontalScope())
            {
                for (int axis = 0; axis < 3; axis++)
                {
                    GUILayout.Label(axes[axis], EditorStyles.miniLabel, GUILayout.Width(40));
                    for (int i = 0; i < steps.Length; i++)
                    {
                        float step = steps[i];
                        string text = rotation ? (step > 0 ? "+" : "") + step.ToString("0") : (step > 0 ? "+" : "") + (step * 100.0f).ToString("0");
                        if (GUILayout.Button(new GUIContent(text, rotation ? "degrees" : "centimeters"), EditorStyles.miniButton, GUILayout.MinWidth(20)))
                        {
                            Vector3 value = field.vector3Value;
                            value[axis] = Mathf.Round((value[axis] + step) * 1000.0f) / 1000.0f;
                            field.vector3Value = value;
                        }
                    }
                }
            }
        }

        // where the item sits in the Hold Point's space, the same way PlayerInteraction works it out
        private void Pose(bool withChew, out Vector3 position, out Quaternion rotation)
        {
            position = _shown.HoldPosition;
            rotation = Quaternion.Euler(_shown.HoldRotation);
            if (_mode != ViewMode.Eating) return;

            // the camera stand-in is at the origin facing +Z, so a point from the camera is already in its space
            position = _holdPoint.InverseTransformPoint(_root.transform.TransformPoint(_mouthOffset + _shown.MouthPosition));
            rotation = Quaternion.Euler(_shown.MouthRotation) * rotation;

            if (withChew && _chew)
            {
                float phase = (float)EditorApplication.timeSinceStartup * _chewSpeed * Mathf.PI;
                Vector3 wiggle = new Vector3(Mathf.Sin(phase * 0.5f) * _chewBob * 0.35f, Mathf.Abs(Mathf.Sin(phase)) * _chewBob, 0.0f);
                position += _holdPoint.InverseTransformVector(_root.transform.TransformVector(wiggle));
                rotation *= Quaternion.Euler(0.0f, 0.0f, Mathf.Sin(phase) * _chewTilt);
            }
        }

        /// <summary>
        /// The camera doesn't draw anything closer than its near clip plane, so any part of the item nearer than that is cut
        /// off. Checked at rest, without the chewing, using each mesh's own box.
        /// </summary>
        private string ClipWarning()
        {
            if (_instance == null) return null;

            Pose(false, out Vector3 position, out Quaternion rotation);
            _instance.transform.SetLocalPositionAndRotation(position, rotation);

            float nearest = float.MaxValue;
            foreach (Renderer renderer in _instance.GetComponentsInChildren<Renderer>())
            {
                if (!(renderer is MeshRenderer || renderer is SkinnedMeshRenderer) || !renderer.enabled) continue;

                Bounds local = renderer.localBounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 point = new Vector3((corner & 1) == 0 ? local.min.x : local.max.x,
                                                (corner & 2) == 0 ? local.min.y : local.max.y,
                                                (corner & 4) == 0 ? local.min.z : local.max.z);
                    nearest = Mathf.Min(nearest, renderer.transform.TransformPoint(point).z);
                }
            }

            if (nearest >= _nearClip) return null;
            return "Part of it is " + (nearest * 100.0f).ToString("0") + " cm from the camera, closer than the near clip plane (" +
                   (_nearClip * 100.0f).ToString("0") + " cm), so it may be cut off. (Checked with boxes, so it can warn a little early.)";
        }

        // the biggest 16:9 box that fits, centred
        private static Rect Fit(Rect area)
        {
            float width = area.width, height = area.width / Aspect;
            if (height > area.height)
            {
                height = area.height;
                width = height * Aspect;
            }
            return new Rect(area.x + (area.width - width) * 0.5f, area.y + (area.height - height) * 0.5f, width, height);
        }

        private void DrawPreview(Rect rect)
        {
            if (Event.current.type != EventType.Repaint || _instance == null) return;

            Pose(true, out Vector3 position, out Quaternion rotation);
            _instance.transform.SetLocalPositionAndRotation(position, rotation);

            _preview.camera.fieldOfView = _fieldOfView;
            _preview.camera.nearClipPlane = _nearClip;
            _preview.camera.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            // always ended, even if something goes wrong part way: a preview left half rendered can take the editor down
            _preview.BeginPreview(rect, GUIStyle.none);
            Texture image;
            try
            {
                if (_showRoom)
                {
                    _preview.DrawMesh(_quad, Matrix4x4.TRS(new Vector3(0.0f, -_eyeHeight, 2.5f), Quaternion.Euler(90.0f, 0.0f, 0.0f), Vector3.one * 8.0f), _floorMaterial, 0);
                    _preview.DrawMesh(_quad, Matrix4x4.TRS(new Vector3(0.0f, 0.0f, 4.0f), Quaternion.identity, Vector3.one * 8.0f), _wallMaterial, 0);
                }
                _preview.Render(true);
            }
            finally
            {
                image = _preview.EndPreview();
            }

            GUI.DrawTexture(rect, image, ScaleMode.StretchToFill, false);

            // the crosshair, to judge where the item sits on screen
            Vector2 middle = rect.center;
            EditorGUI.DrawRect(new Rect(middle.x - 2, middle.y - 2, 4, 4), new Color(1.0f, 1.0f, 1.0f, 0.8f));
        }
    }
}
