using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace StarterAssets
{
    /// <summary>
    /// Tools > Sound > Set Up Sound. Makes the audio mixer (with its groups) and the Default Item Sounds set if they
    /// don't exist yet, and hooks both up to the Sound Manager on the Master. Safe to run again: it only fills in what's missing.
    /// </summary>
    public static class SoundSetup
    {
        public const string AudioFolder = "Assets/MyAssets/Audio";
        public const string MixerPath = AudioFolder + "/GameMixer.mixer";
        public const string SoundSetFolder = AudioFolder + "/SoundSets";
        public const string DefaultSetPath = SoundSetFolder + "/DefaultItemSounds.asset";

        // parent group (empty is Master) and name
        private static readonly string[,] Groups =
        {
            { "", "SFX" },
            { "SFX", "Player" },
            { "SFX", "Items" },
            { "", "Computer" },
            { "", "Ambience" },
            { "", "Music" },
        };

        [MenuItem("Tools/Sound/Set Up Sound")]
        public static void SetUp()
        {
            EnsureFolder(AudioFolder);
            EnsureFolder(SoundSetFolder);
            EnsureFolder(AudioFolder + "/SFX");

            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null) mixer = CreateMixer(MixerPath);
            if (mixer != null) EnsureGroups(mixer);

            ItemSoundSet defaults = AssetDatabase.LoadAssetAtPath<ItemSoundSet>(DefaultSetPath);
            if (defaults == null)
            {
                defaults = ScriptableObject.CreateInstance<ItemSoundSet>();
                AssetDatabase.CreateAsset(defaults, DefaultSetPath);
            }

            AssetDatabase.SaveAssets();

            SoundManager manager = UnityEngine.Object.FindFirstObjectByType<SoundManager>(FindObjectsInactive.Include);
            if (manager == null)
            {
                Debug.LogWarning("[SoundSetup] No Sound Manager in the scene. Add one to the Master, then run this again to hook it up.");
                return;
            }

            Undo.RecordObject(manager, "Set Up Sound");
            if (manager.DefaultItemSounds == null) manager.DefaultItemSounds = defaults;
            if (mixer != null)
            {
                if (manager.Mixer == null) manager.Mixer = mixer;
                if (manager.PlayerGroup == null) manager.PlayerGroup = FindGroup(mixer, "Player");
                if (manager.ItemsGroup == null) manager.ItemsGroup = FindGroup(mixer, "Items");
                if (manager.ComputerGroup == null) manager.ComputerGroup = FindGroup(mixer, "Computer");
                if (manager.AmbienceGroup == null) manager.AmbienceGroup = FindGroup(mixer, "Ambience");
                if (manager.MusicGroup == null) manager.MusicGroup = FindGroup(mixer, "Music");
            }
            EditorUtility.SetDirty(manager);

            Debug.Log("[SoundSetup] Sound is set up: " + MixerPath + " and " + DefaultSetPath);
        }

        public static AudioMixerGroup FindGroup(AudioMixer mixer, string name)
        {
            foreach (AudioMixerGroup group in mixer.FindMatchingGroups(name))
            {
                if (group.name == name) return group;
            }
            return null;
        }

        // ---------- mixer creation, through Unity's internal mixer API (there's no public one) ----------

        private static Type ControllerType => typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.Audio.AudioMixerController");

        private static AudioMixer CreateMixer(string path)
        {
            MethodInfo create = ControllerType?.GetMethod("CreateMixerControllerAtPath", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (create == null)
            {
                Debug.LogError("[SoundSetup] Couldn't make the mixer automatically in this Unity version. Make one by hand: Create > Audio Mixer at " + path +
                               ", add groups SFX (with Player and Items inside), Computer, Ambience and Music, then run Tools > Sound > Set Up Sound again.");
                return null;
            }

            create.Invoke(null, new object[] { path });
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<AudioMixer>(path);
        }

        private static void EnsureGroups(AudioMixer mixer)
        {
            Type controllerType = ControllerType;
            if (controllerType == null || !controllerType.IsInstanceOfType(mixer)) return;

            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            MethodInfo createGroup = controllerType.GetMethod("CreateNewGroup", flags);
            MethodInfo addChild = controllerType.GetMethod("AddChildToParent", flags);
            PropertyInfo masterProperty = controllerType.GetProperty("masterGroup", flags);

            if (createGroup == null || addChild == null || masterProperty == null)
            {
                Debug.LogError("[SoundSetup] Couldn't add mixer groups automatically. Add SFX (with Player and Items inside), Computer, Ambience and Music to " + MixerPath + " by hand.");
                return;
            }

            object master = masterProperty.GetValue(mixer);

            for (int i = 0; i < Groups.GetLength(0); i++)
            {
                string parentName = Groups[i, 0];
                string name = Groups[i, 1];
                if (FindGroup(mixer, name) != null) continue;

                object parent = string.IsNullOrEmpty(parentName) ? master : FindGroup(mixer, parentName);
                if (parent == null) continue;

                object group = createGroup.Invoke(mixer, new object[] { name, false });
                addChild.Invoke(mixer, new[] { group, parent });
            }

            EditorUtility.SetDirty(mixer);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
