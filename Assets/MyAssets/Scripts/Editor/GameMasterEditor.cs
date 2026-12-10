using System.IO;
using UnityEditor;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>Adds the debug tool buttons under the Game Master's settings.</summary>
    [CustomEditor(typeof(GameMaster))]
    public class GameMasterEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            GameMaster master = (GameMaster)target;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Save Data", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Erase Save Data") &&
                EditorUtility.DisplayDialog("Erase save data?", "Deletes every save file in\n" + GameMaster.SaveFolderPath + "\n\nThis can't be undone.", "Erase", "Cancel"))
            {
                GameMaster.EraseSaveData();
                if (Application.isPlaying) Debug.Log("[GameMaster] Nothing more is saved this play session. Stop and start play mode to begin fresh.");
            }
            if (GUILayout.Button("Erase Player Words") &&
                EditorUtility.DisplayDialog("Erase the player's words?", "Deletes every word the player has come up with (game ideas, titles, " +
                    "letters) that the Review Database mixes into its banks:\n" + PlayerWords.FilePath + "\n\nThis can't be undone.", "Erase", "Cancel"))
            {
                PlayerWords.EraseAll();
            }
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button("Save Now")) master.SaveNow();
            }
            if (GUILayout.Button("Open Save Folder"))
            {
                string folder = GameMaster.SaveFolderPath;
                if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
                EditorUtility.RevealInFinder(folder + Path.DirectorySeparatorChar);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Cheats (play mode)", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Fill Player Stats")) master.FillPlayerStats();
                if (GUILayout.Button("+$100")) master.AddMoney(100.0f);
                if (GUILayout.Button("Normal Speed")) master.GameSpeed = 1.0f;
                EditorGUILayout.EndHorizontal();
            }
        }
    }
}
