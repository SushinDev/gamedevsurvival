using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Draws a review, title or letter as a text box with a Preview button under it. Press it to see that one filled in with
    /// random words; Reroll tries again and Hide puts it away. Problems the Check button would find show in red.
    /// </summary>
    [CustomPropertyDrawer(typeof(ReviewPreviewAttribute))]
    public class ReviewPreviewDrawer : PropertyDrawer
    {
        private const float Gap = 2f;
        private const float ButtonHeight = 18f;

        // what's showing for each entry, kept while the inspector is open: the template it was made from and its filled in text
        private class Shown { public string Template, Text; }
        private static readonly Dictionary<string, Shown> ShownByEntry = new Dictionary<string, Shown>();

        private static string IdOf(SerializedProperty property) => property.serializedObject.targetObject.GetInstanceID() + property.propertyPath;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            ReviewPreviewAttribute info = (ReviewPreviewAttribute)attribute;
            float height = TextHeight(property, info) + Gap + ButtonHeight;

            if (ShownByEntry.TryGetValue(IdOf(property), out Shown shown))
            {
                float width = EditorGUIUtility.currentViewWidth - 40f;
                height += Gap + EditorStyles.helpBox.CalcHeight(new GUIContent(shown.Text), width);
                foreach (string problem in Problems(property, info)) height += EditorStyles.miniLabel.CalcHeight(new GUIContent(problem), width);
            }

            return height + Gap * 2;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            ReviewPreviewAttribute info = (ReviewPreviewAttribute)attribute;
            ReviewDatabase database = (ReviewDatabase)property.serializedObject.targetObject;
            string id = IdOf(property);

            // the text box
            Rect box = new Rect(position.x, position.y, position.width, TextHeight(property, info));
            EditorGUI.BeginChangeCheck();
            string text = EditorGUI.TextArea(box, property.stringValue, EditorStyles.textArea);
            if (EditorGUI.EndChangeCheck()) property.stringValue = text;

            // buttons
            float y = box.yMax + Gap;
            bool showing = ShownByEntry.TryGetValue(id, out Shown shown);
            Rect row = new Rect(position.x, y, position.width, ButtonHeight);
            float half = (position.width - Gap) / 2f;

            if (!showing)
            {
                if (GUI.Button(row, "Preview")) ShownByEntry[id] = Make(database, property.stringValue, info);
                return;
            }

            if (GUI.Button(new Rect(row.x, row.y, half, row.height), "Reroll")) { shown = Make(database, property.stringValue, info); ShownByEntry[id] = shown; }
            if (GUI.Button(new Rect(row.x + half + Gap, row.y, half, row.height), "Hide")) { ShownByEntry.Remove(id); return; }

            // editing the text and previewing again is a Reroll, so a stale preview is refilled
            if (shown.Template != property.stringValue) { shown = Make(database, property.stringValue, info); ShownByEntry[id] = shown; }

            y = row.yMax + Gap;
            float width = position.width;
            float boxHeight = EditorStyles.helpBox.CalcHeight(new GUIContent(shown.Text), width);
            EditorGUI.LabelField(new Rect(position.x, y, width, boxHeight), shown.Text, EditorStyles.helpBox);
            y += boxHeight;

            GUIStyle problemStyle = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true, normal = { textColor = new Color(0.9f, 0.3f, 0.3f) } };
            foreach (string problem in Problems(property, info))
            {
                float h = problemStyle.CalcHeight(new GUIContent(problem), width);
                EditorGUI.LabelField(new Rect(position.x, y, width, h), problem, problemStyle);
                y += h;
            }
        }

        private static float TextHeight(SerializedProperty property, ReviewPreviewAttribute info)
        {
            float line = EditorStyles.textArea.lineHeight;
            float needed = EditorStyles.textArea.CalcHeight(new GUIContent(property.stringValue), EditorGUIUtility.currentViewWidth - 40f);
            return Mathf.Clamp(needed, line * info.MinLines + 6f, line * info.MaxLines + 6f);
        }

        private static Shown Make(ReviewDatabase database, string template, ReviewPreviewAttribute info)
        {
            return new Shown
            {
                Template = template,
                Text = ReviewDatabaseEditor.Proofread(database, template ?? "", info.Complexity, info.Kind == ReviewPreviewKind.Title, info.Kind == ReviewPreviewKind.Letter),
            };
        }

        private static List<string> Problems(SerializedProperty property, ReviewPreviewAttribute info)
        {
            ReviewDatabase database = (ReviewDatabase)property.serializedObject.targetObject;
            string template = property.stringValue ?? "";

            if (info.Kind == ReviewPreviewKind.Title) return database.CheckTitle(template);
            if (info.Kind == ReviewPreviewKind.Letter) return database.Check(template.Replace("*?", "*"), info.Complexity);

            List<string> problems = database.Check(template, info.Complexity);
            problems.AddRange(database.MissingIdeas(template, info.Complexity));
            return problems;
        }
    }
}
