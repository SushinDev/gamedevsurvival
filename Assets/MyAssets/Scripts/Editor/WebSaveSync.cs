using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// After a web build, turns on the page setting that writes the save files into the browser's storage as soon as they
    /// change. Unity's page template leaves it off, so saves could be lost when the page was closed, above all on phones.
    /// </summary>
    public static class WebSaveSync
    {
        private const string Setting = "config.autoSyncPersistentDataPath = true;";

        [PostProcessBuild]
        public static void AfterBuild(BuildTarget target, string folder)
        {
            if (target == BuildTarget.WebGL) Apply(Path.Combine(folder, "index.html"));
        }

        /// <summary>Switches the setting on in a built page.</summary>
        public static void Apply(string page)
        {
            string html = File.Exists(page) ? File.ReadAllText(page) : "";
            if (html.Contains("// " + Setting)) File.WriteAllText(page, html.Replace("// " + Setting, Setting));
            else if (!html.Contains(Setting))
                Debug.LogError("[WebSaveSync] Couldn't turn on automatic saving in " + page + ". Add \"" + Setting + "\" to the page by hand.");
        }
    }
}
