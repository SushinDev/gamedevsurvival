using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>Shows the review writing guide at the top of a Review Database, plus buttons to check and try out the reviews.</summary>
    [CustomEditor(typeof(ReviewDatabase))]
    public class ReviewDatabaseEditor : Editor
    {
        private static bool _showGuide = true;
        private string _sample = "";

        public override void OnInspectorGUI()
        {
            ReviewDatabase database = (ReviewDatabase)target;

            _showGuide = EditorGUILayout.Foldout(_showGuide, "Writing Guide", true, EditorStyles.foldoutHeader);
            if (_showGuide)
            {
                GUIStyle style = new GUIStyle(EditorStyles.helpBox) { fontSize = 12, wordWrap = true, richText = false };
                EditorGUILayout.LabelField(ReviewDatabase.Guide, style);
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Check")) CheckAll(database);
            if (GUILayout.Button("Write Samples")) _sample = WriteSamples(database);
            EditorGUILayout.EndHorizontal();

            if (GUILayout.Button(new GUIContent("Remove Player Words Already In Banks",
                    "Takes the player's words that their bank already has (ignoring capitals) out of the player's words file")))
            {
                int removed = database.RemoveBuiltInPlayerWords();
                Debug.Log("[Review Database] Removed " + removed + " player word" + (removed == 1 ? "" : "s") + " the banks already have.", database);
            }

            if (_sample.Length > 0)
            {
                EditorGUILayout.HelpBox(_sample, MessageType.None);
                if (GUILayout.Button("Clear Samples")) _sample = "";
            }

            EditorGUILayout.Space();
            DrawDefaultInspector();
        }

        private static void CheckAll(ReviewDatabase database)
        {
            int count = 0;

            for (int complexity = 1; complexity <= 3; complexity++)
            {
                foreach (string rating in new[] { "Good", "Average", "Bad" })
                {
                    count += CheckList(database, database.ReviewList(complexity, rating), "Complexity " + complexity + " " + rating, complexity);
                }
            }

            for (int i = 0; i < database.GameTitles.Count; i++)
            {
                foreach (string problem in database.CheckTitle(database.GameTitles[i]))
                {
                    Debug.LogWarning("[Review Database] Game title " + (i + 1) + ": " + problem + "\n" + database.GameTitles[i], database);
                    count++;
                }
            }

            foreach (string problem in ReviewDatabase.CheckPairs(database.RandomMechanics, true)) { Debug.LogWarning("[Review Database] Random Mechanics: " + problem, database); count++; }
            foreach (string problem in ReviewDatabase.CheckPairs(database.RandomSubjects, false)) { Debug.LogWarning("[Review Database] Random Subjects: " + problem, database); count++; }

            foreach (string problem in database.CheckBanks()) { Debug.LogWarning("[Review Database] " + problem, database); count++; }
            foreach (string problem in database.CheckPlayerWords()) { Debug.LogWarning("[Review Database] " + problem, database); count++; }

            foreach (string line in ReviewDatabase.ParseLines(database.RandomCharacters))
            {
                ReviewDatabase.SplitPronoun(line, out string pronoun);
                if (pronoun == null) { Debug.LogWarning("[Review Database] Random Characters: '" + line + "' has no pronoun on the end, like (he), so it will be 'they'", database); count++; }
            }

            if (count == 0) Debug.Log("[Review Database] Everything looks fine.", database);
        }

        private static int CheckList(ReviewDatabase database, List<string> reviews, string label, int complexity)
        {
            int count = 0;

            for (int i = 0; i < reviews.Count; i++)
            {
                foreach (string problem in database.Check(reviews[i], complexity))
                {
                    Debug.LogWarning("[Review Database] " + label + " review " + (i + 1) + ": " + problem + "\n" + reviews[i], database);
                    count++;
                }

                foreach (string problem in database.MissingIdeas(reviews[i], complexity))
                {
                    Debug.LogWarning("[Review Database] " + label + " review " + (i + 1) + ": " + problem + "\n" + reviews[i], database);
                    count++;
                }
            }

            return count;
        }

        // one of each list, using a made up game
        private static string WriteSamples(ReviewDatabase database)
        {
            string Sample(string key, bool capital)
            {
                string word = key switch
                {
                    "game title" => "Rat Rampage",
                    "game verb" => "fight",
                    "game gerund" => "fighting",
                    "game noun" => "rat",
                    "game plural noun" => "rats",
                    "game location" => "a haunted mall",
                    "the game location" => "the haunted mall",
                    "game character" => "a store clerk",
                    "the game character" => "the store clerk",
                    "game style" => "gorey",
                    "game goal" => "kill god",
                    _ => key,
                };
                return capital ? char.ToUpperInvariant(word[0]) + word.Substring(1) : word;
            }

            string text = "Samples for 'Rat Rampage' (fight / fighting, rat / rats; complexity 2 adds a haunted mall and a store clerk (she); " +
                          "complexity 3 adds gorey and kill god):\n";

            for (int complexity = 1; complexity <= 3; complexity++)
            {
                foreach (string rating in new[] { "Good", "Average", "Bad" })
                {
                    string template = ReviewDatabase.PickFrom(database.ReviewPool(complexity, rating));
                    text += "\nC" + complexity + " " + rating.ToUpperInvariant() + ": " + (template != null ? database.Write(template, Sample, null, "she") : "(none)");
                }
                text += "\n";
            }

            text += "\n\nTITLES: ";
            for (int i = 0; i < 3; i++) text += (i > 0 ? ", " : "") + database.WriteTitle();
            return text;
        }
    }
}
