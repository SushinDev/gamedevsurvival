using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace StarterAssets
{
    /// <summary>
    /// Builds the pause menu (with its settings and credits screens) in the open scene, all wired up, as a prefab in
    /// Assets/MyAssets/Prefabs/UI. Tools &gt; Menus &gt; Build Pause Menu. Once built, restyle it freely in the prefab; running this
    /// again replaces it.
    /// </summary>
    public static class PauseMenuBuilder
    {
        private const string PrefabFolder = "Assets/MyAssets/Prefabs/UI";
        private const string PrefabPath = PrefabFolder + "/PauseMenu.prefab";

        private static readonly Color PanelColor = new Color(0.08f, 0.08f, 0.1f, 0.95f);
        private static readonly Color ButtonColor = new Color(0.22f, 0.22f, 0.26f, 1.0f);
        private static readonly Color Accent = new Color(0.95f, 0.75f, 0.3f, 1.0f);
        private static readonly Color Dim = new Color(0.0f, 0.0f, 0.0f, 0.6f);

        private static TMP_FontAsset _font;
        private static Sprite _sprite;
        private static Sprite _background;
        private static Sprite _knob;

        [MenuItem("Tools/Menus/Build Pause Menu")]
        public static void Build()
        {
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/MyAssets/Fonts/Retron2000.asset");
            _sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            _background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
            _knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            GameObject old = GameObject.Find("PauseMenu");
            if (old != null) Object.DestroyImmediate(old);

            // ---------- canvas ----------
            GameObject root = new GameObject("PauseMenu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            PauseMenu pause = root.AddComponent<PauseMenu>();
            SettingsApplier applier = root.AddComponent<SettingsApplier>();
            applier.Mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/MyAssets/Audio/GameMixer.mixer");
            applier.AmbientOcclusionFeature = FindAmbientOcclusion();

            // ---------- fps counter ----------
            RectTransform fps = Make("FPS Counter", root.transform);
            fps.anchorMin = fps.anchorMax = fps.pivot = new Vector2(1, 1);
            fps.anchoredPosition = new Vector2(-20, -20);
            fps.sizeDelta = new Vector2(200, 40);
            TMP_Text fpsText = Text(fps, "0 FPS", 26, TextAlignmentOptions.TopRight);
            Stretch(fpsText.rectTransform);
            fps.gameObject.AddComponent<FpsCounter>().Text = fpsText;
            fps.gameObject.SetActive(false);
            applier.FpsCounter = fps.gameObject;

            // ---------- the paused screens ----------
            RectTransform menu = Make("Menu", root.transform);
            Stretch(menu);
            menu.gameObject.AddComponent<Image>().color = Dim;
            pause.Root = menu.gameObject;

            // main
            RectTransform main = Panel("Main", menu, new Vector2(560, 600));
            Text(Row(main, 110), "PAUSED", 72, TextAlignmentOptions.Center);
            pause.ResumeButton = MakeButton(main, "Resume", 440, 76);
            pause.SettingsButton = MakeButton(main, "Settings", 440, 76);
            MakeButton(main, "Full Screen", 440, 76).gameObject.AddComponent<FullScreenButton>();   // hides itself on PC
            pause.CreditsButton = MakeButton(main, "Credits", 440, 76);
            pause.QuitButton = MakeButton(main, "Quit Game", 440, 76);
            pause.MainScreen = main.gameObject;

            // settings
            RectTransform settingsPanel = Panel("Settings", menu, new Vector2(1100, 900));
            SettingsMenu settings = settingsPanel.gameObject.AddComponent<SettingsMenu>();
            pause.Settings = settings;
            pause.SettingsScreen = settingsPanel.gameObject;
            Text(Row(settingsPanel, 80), "SETTINGS", 56, TextAlignmentOptions.Center);

            RectTransform tabs = Row(settingsPanel, 64);
            HorizontalLayoutGroup tabLayout = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            tabLayout.spacing = 16;
            tabLayout.childAlignment = TextAnchor.MiddleCenter;
            tabLayout.childControlWidth = tabLayout.childControlHeight = true;
            tabLayout.childForceExpandWidth = tabLayout.childForceExpandHeight = false;
            settings.GraphicsTab = MakeTab(tabs, "Graphics");
            settings.ControlsTab = MakeTab(tabs, "Controls");
            settings.SoundTab = MakeTab(tabs, "Sound");

            RectTransform pages = Row(settingsPanel, 590);
            RectTransform graphics = Page("Graphics Page", pages);
            settings.DisplayMode = Option(graphics, "Display Mode");
            settings.Resolution = Option(graphics, "Resolution");
            settings.VSync = Option(graphics, "VSync");
            settings.FrameCap = Option(graphics, "Frame Limit (VSync off)");
            settings.RenderScale = SliderRow(graphics, "Resolution Scale", "{0:0}%", 1);
            settings.Shadows = Option(graphics, "Shadows");
            settings.AntiAliasing = Option(graphics, "Anti-Aliasing");
            settings.AmbientOcclusion = Option(graphics, "Ambient Occlusion");
            settings.FieldOfView = SliderRow(graphics, "Field of View", "{0:0}", 1);
            settings.ShowFps = Option(graphics, "Show FPS");
            settings.GraphicsPage = graphics.gameObject;

            RectTransform controls = Page("Controls Page", pages);
            settings.MouseSensitivity = SliderRow(controls, "Mouse Sensitivity", "{0:0.00}x", 1);
            settings.InvertY = Option(controls, "Invert Look Y");
            settings.ControllerSensitivity = SliderRow(controls, "Controller Sensitivity", "{0:0.00}x", 1);
            Text(Row(controls, 50), "KEYS", 32, TextAlignmentOptions.MidlineLeft).color = Accent;
            TMP_Text keys = Text(Row(controls, 380), "", 26, TextAlignmentOptions.TopLeft);
            keys.lineSpacing = 20;
            settings.KeyList = keys;
            settings.ControlsPage = controls.gameObject;
            controls.gameObject.SetActive(false);

            RectTransform sound = Page("Sound Page", pages);
            settings.MasterVolume = SliderRow(sound, "Master Volume", "{0:0}%", 1);
            settings.MusicVolume = SliderRow(sound, "Music", "{0:0}%", 1);
            settings.EffectsVolume = SliderRow(sound, "Sound Effects", "{0:0}%", 1);
            settings.AmbienceVolume = SliderRow(sound, "Ambience", "{0:0}%", 1);
            settings.SoundPage = sound.gameObject;
            sound.gameObject.SetActive(false);

            RectTransform bottom = Row(settingsPanel, 70);
            HorizontalLayoutGroup bottomLayout = bottom.gameObject.AddComponent<HorizontalLayoutGroup>();
            bottomLayout.spacing = 30;
            bottomLayout.childAlignment = TextAnchor.MiddleCenter;
            bottomLayout.childControlWidth = bottomLayout.childControlHeight = true;
            bottomLayout.childForceExpandWidth = bottomLayout.childForceExpandHeight = false;
            settings.ResetButton = MakeButton(bottom, "Reset to Defaults", 360, 66);
            settings.BackButton = MakeButton(bottom, "Back", 360, 66);
            settingsPanel.gameObject.SetActive(false);

            // credits
            RectTransform credits = Panel("Credits", menu, new Vector2(900, 760));
            Text(Row(credits, 80), "CREDITS", 56, TextAlignmentOptions.Center);
            Text(Row(credits, 480),
                "<b>GAME DEV GAME</b>\n\n" +
                "Made by\n<color=#F2BF4D>Your Name</color>\n\n" +
                "Made with Unity\n\n" +
                "Font: Retron2000\n" +
                "Thanks for playing!",
                30, TextAlignmentOptions.Top);
            pause.CreditsBackButton = MakeButton(credits, "Back", 360, 66);
            pause.CreditsScreen = credits.gameObject;
            credits.gameObject.SetActive(false);

            menu.gameObject.SetActive(false);

            // ---------- save as a prefab, and keep it in the scene ----------
            if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/MyAssets/Prefabs", "UI");
            PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.AutomatedAction);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = root;
            Debug.Log("[PauseMenu] Built the pause menu and saved it as " + PrefabPath, root);
        }

        // ---------- pieces ----------

        private static ScriptableRendererFeature FindAmbientOcclusion()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:UniversalRendererData"))
            {
                var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data == null || !AssetDatabase.GetAssetPath(data).Contains("PC_")) continue;
                foreach (ScriptableRendererFeature feature in data.rendererFeatures)
                {
                    if (feature != null && feature.GetType().Name.Contains("AmbientOcclusion")) return feature;
                }
            }
            return null;
        }

        private static RectTransform Make(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static RectTransform Panel(string name, Transform parent, Vector2 size)
        {
            RectTransform panel = Make(name, parent);
            panel.sizeDelta = size;
            Image image = panel.gameObject.AddComponent<Image>();
            image.sprite = _sprite;
            image.type = Image.Type.Sliced;
            image.color = PanelColor;

            VerticalLayoutGroup layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(40, 40, 30, 30);
            layout.spacing = 16;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            return panel;
        }

        // a full-width strip of a set height in a panel or page
        private static RectTransform Row(Transform parent, float height)
        {
            RectTransform row = Make("Row", parent);
            LayoutElement element = row.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = height;
            element.flexibleWidth = 1;
            return row;
        }

        private static RectTransform Page(string name, RectTransform pages)
        {
            RectTransform page = Make(name, pages);
            Stretch(page);
            VerticalLayoutGroup layout = page.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            return page;
        }

        private static TMP_Text Text(Transform parent, string text, float size, TextAlignmentOptions align)
        {
            RectTransform rect = Make("Text", parent);
            Stretch(rect);
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (_font != null) label.font = _font;
            label.text = text;
            label.fontSize = size;
            label.alignment = align;
            label.color = Color.white;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            return label;
        }

        private static Button MakeButton(Transform parent, string label, float width, float height)
        {
            RectTransform rect = Make(label + " Button", parent);
            LayoutElement element = rect.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = width;
            element.preferredHeight = height;

            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = _sprite;
            image.type = Image.Type.Sliced;
            image.color = Color.white;

            Button button = rect.gameObject.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = ButtonColor;
            colors.highlightedColor = Accent;
            colors.selectedColor = Accent;
            colors.pressedColor = Accent * 0.8f;
            colors.disabledColor = ButtonColor * 0.6f;
            colors.colorMultiplier = 1;
            button.colors = colors;

            Text(rect, label, Mathf.Min(34, height * 0.45f), TextAlignmentOptions.Center);
            return button;
        }

        private static Button MakeTab(Transform parent, string label)
        {
            Button tab = MakeButton(parent, label, 300, 60);
            ColorBlock colors = tab.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.85f, 0.85f, 0.85f, 1);
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1);
            tab.colors = colors;
            tab.targetGraphic.color = ButtonColor;
            return tab;
        }

        // label on the left, control on the right
        private static RectTransform SettingRow(Transform parent, string label, out RectTransform control, out TMP_Text labelText)
        {
            RectTransform row = Row(parent, 50);
            HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 20;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            RectTransform labelArea = Make("Label", row);
            LayoutElement labelElement = labelArea.gameObject.AddComponent<LayoutElement>();
            labelElement.preferredWidth = 440;
            labelElement.preferredHeight = 50;
            labelText = Text(labelArea, label, 28, TextAlignmentOptions.MidlineLeft);

            control = Make("Control", row);
            LayoutElement controlElement = control.gameObject.AddComponent<LayoutElement>();
            controlElement.preferredWidth = 480;
            controlElement.preferredHeight = 50;
            return row;
        }

        private static OptionRow Option(Transform parent, string label)
        {
            RectTransform row = SettingRow(parent, label, out RectTransform control, out TMP_Text labelText);
            row.name = label;
            OptionRow option = row.gameObject.AddComponent<OptionRow>();
            option.Label = labelText;
            option.Group = control.gameObject.AddComponent<CanvasGroup>();

            HorizontalLayoutGroup layout = control.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            option.Previous = MakeButton(control, "<", 60, 48);
            RectTransform valueArea = Make("Value", control);
            LayoutElement valueElement = valueArea.gameObject.AddComponent<LayoutElement>();
            valueElement.preferredWidth = 320;
            valueElement.preferredHeight = 48;
            option.Value = Text(valueArea, "-", 28, TextAlignmentOptions.Center);
            option.Value.color = Accent;
            option.Next = MakeButton(control, ">", 60, 48);
            return option;
        }

        private static SliderRow SliderRow(Transform parent, string label, string format, float multiplier)
        {
            RectTransform row = SettingRow(parent, label, out RectTransform control, out TMP_Text labelText);
            row.name = label;
            SliderRow sliderRow = row.gameObject.AddComponent<SliderRow>();
            sliderRow.Label = labelText;
            sliderRow.Format = format;
            sliderRow.DisplayMultiplier = multiplier;

            HorizontalLayoutGroup layout = control.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 16;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            DefaultControls.Resources resources = new DefaultControls.Resources { standard = _sprite, background = _background, knob = _knob };
            GameObject sliderObject = DefaultControls.CreateSlider(resources);
            sliderObject.layer = LayerMask.NameToLayer("UI");
            sliderObject.transform.SetParent(control, false);
            LayoutElement sliderElement = sliderObject.AddComponent<LayoutElement>();
            sliderElement.preferredWidth = 340;
            sliderElement.preferredHeight = 28;
            Slider slider = sliderObject.GetComponent<Slider>();
            sliderRow.Slider = slider;

            // the default slider's colours, to match the menu
            foreach (Image image in sliderObject.GetComponentsInChildren<Image>(true))
            {
                if (image.name == "Background") image.color = ButtonColor;
                else if (image.name == "Fill") image.color = Accent;
                else if (image.name == "Handle") image.color = Color.white;
            }
            ColorBlock colors = slider.colors;
            colors.highlightedColor = Accent;
            colors.selectedColor = Accent;
            slider.colors = colors;

            RectTransform valueArea = Make("Value", control);
            LayoutElement valueElement = valueArea.gameObject.AddComponent<LayoutElement>();
            valueElement.preferredWidth = 110;
            valueElement.preferredHeight = 48;
            sliderRow.Value = Text(valueArea, "0", 28, TextAlignmentOptions.MidlineRight);
            sliderRow.Value.color = Accent;
            return sliderRow;
        }
    }
}
