using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Tools > Sound > Trim Silence, or right-click audio clips (or a folder of them) > Trim Silence...
    /// Finds the quiet bit at the start (and optionally the end) of each clip and cuts it off, writing a WAV.
    /// "New file" mode saves "name_trimmed.wav" next to the original with the same import settings.
    /// "Replace original" mode swaps the clip in place so everything that uses it keeps working, after copying the
    /// original into AudioTrimBackups/ in the project folder (outside Assets, so Unity ignores it).
    /// </summary>
    public class SilenceTrimmer : EditorWindow
    {
        public enum OutputMode { NewFile, ReplaceOriginal }

        [Serializable]
        public class Settings
        {
            [Tooltip("Anything quieter than this counts as silence. -50 dB catches most noise floors; raise it (e.g. -40) for noisy recordings")]
            public float ThresholdDb = -50.0f;
            [Tooltip("How much of the quiet bit to keep before the sound starts, so soft attacks aren't clipped")]
            public float PreRollMs = 5.0f;
            [Tooltip("Short fade at the new start so the cut doesn't click")]
            public float FadeInMs = 2.0f;
            [Tooltip("Also cut the silence at the end")]
            public bool TrimEnd = false;
            [Tooltip("How much quiet to keep after the sound ends, so tails aren't chopped")]
            public float EndPaddingMs = 30.0f;
            [Tooltip("Fade at the new end so the cut doesn't click")]
            public float FadeOutMs = 10.0f;
            public OutputMode Mode = OutputMode.NewFile;
        }

        public struct Analysis
        {
            public bool Ok;
            public string Error;
            public int Frames, Channels, Frequency;
            public int FirstLoud, LastLoud;   // frame indexes, -1 if the clip is silent
            public float ThresholdDb;

            public float LeadMs => Ok && FirstLoud >= 0 ? FirstLoud * 1000.0f / Frequency : 0.0f;
            public float TailMs => Ok && LastLoud >= 0 ? (Frames - 1 - LastLoud) * 1000.0f / Frequency : 0.0f;
            public float LengthMs => Ok ? Frames * 1000.0f / Frequency : 0.0f;
        }

        private Settings _settings = new Settings();
        private readonly List<AudioClip> _clips = new List<AudioClip>();
        private readonly Dictionary<string, Analysis> _results = new Dictionary<string, Analysis>();
        private Vector2 _scroll;

        // ---------- menus ----------

        [MenuItem("Tools/Sound/Trim Silence")]
        private static void Open()
        {
            SilenceTrimmer window = GetWindow<SilenceTrimmer>("Trim Silence");
            window.TakeSelection();
        }

        [MenuItem("Assets/Trim Silence...", false, 2000)]
        private static void OpenFromAssets() => Open();

        [MenuItem("Assets/Trim Silence...", true)]
        private static bool ValidateOpenFromAssets() => SelectedClips().Length > 0;

        private static AudioClip[] SelectedClips() => Selection.GetFiltered<AudioClip>(SelectionMode.DeepAssets);

        private void OnSelectionChange()
        {
            // follow the selection, but keep the current list if nothing audio is selected
            if (SelectedClips().Length > 0)
            {
                TakeSelection();
                Repaint();
            }
        }

        private void TakeSelection()
        {
            _clips.Clear();
            _clips.AddRange(SelectedClips());
            _clips.Sort((a, b) => string.CompareOrdinal(AssetDatabase.GetAssetPath(a), AssetDatabase.GetAssetPath(b)));
        }

        // ---------- window ----------

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Detection", EditorStyles.boldLabel);
            _settings.ThresholdDb = EditorGUILayout.Slider(new GUIContent("Silence Threshold (dB)", "Anything quieter than this counts as silence. Raise it (e.g. -40) for noisy recordings"), _settings.ThresholdDb, -90.0f, -10.0f);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Start", EditorStyles.boldLabel);
            _settings.PreRollMs = Mathf.Max(0, EditorGUILayout.FloatField(new GUIContent("Keep Before Sound (ms)", "How much of the quiet bit to keep before the sound starts, so soft attacks aren't clipped"), _settings.PreRollMs));
            _settings.FadeInMs = Mathf.Max(0, EditorGUILayout.FloatField(new GUIContent("Fade In (ms)", "Short fade at the new start so the cut doesn't click"), _settings.FadeInMs));

            EditorGUILayout.Space();
            _settings.TrimEnd = EditorGUILayout.ToggleLeft(new GUIContent("Also Trim The End", "Cut the silence after the sound too"), _settings.TrimEnd, EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(!_settings.TrimEnd))
            {
                _settings.EndPaddingMs = Mathf.Max(0, EditorGUILayout.FloatField(new GUIContent("Keep After Sound (ms)", "How much quiet to keep after the sound ends, so tails aren't chopped"), _settings.EndPaddingMs));
                _settings.FadeOutMs = Mathf.Max(0, EditorGUILayout.FloatField(new GUIContent("Fade Out (ms)", "Fade at the new end so the cut doesn't click"), _settings.FadeOutMs));
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Output", EditorStyles.boldLabel);
            _settings.Mode = (OutputMode)EditorGUILayout.EnumPopup(new GUIContent("Mode"), _settings.Mode);
            EditorGUILayout.HelpBox(_settings.Mode == OutputMode.NewFile
                ? "Saves name_trimmed.wav next to each original, with the same import settings. You'll need to assign the new clips yourself."
                : "Swaps each clip for its trimmed version in place, so every Sound Set and slot using it keeps working. Originals are copied to AudioTrimBackups/ in the project folder first. MP3/OGG clips become WAVs.",
                MessageType.None);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField(_clips.Count == 0 ? "Select audio clips or a folder of them in the Project window." : _clips.Count + " clip(s) selected", EditorStyles.miniBoldLabel);

            DrawList();

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            using (new EditorGUI.DisabledScope(_clips.Count == 0))
            {
                if (GUILayout.Button("Analyze", GUILayout.Height(28))) AnalyzeAll();
                if (GUILayout.Button("Trim " + _clips.Count + " Clip(s)", GUILayout.Height(28))) TrimAll();
            }
        }

        private void DrawList()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("Clip", EditorStyles.miniLabel, GUILayout.ExpandWidth(true));
                GUILayout.Label("Silent start", EditorStyles.miniLabel, GUILayout.Width(75));
                GUILayout.Label("Silent end", EditorStyles.miniLabel, GUILayout.Width(70));
                GUILayout.Label("Length", EditorStyles.miniLabel, GUILayout.Width(60));
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.MinHeight(120), GUILayout.ExpandHeight(true));

            foreach (AudioClip clip in _clips)
            {
                if (clip == null) continue;
                string path = AssetDatabase.GetAssetPath(clip);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(clip.name, EditorStyles.label, GUILayout.ExpandWidth(true))) EditorGUIUtility.PingObject(clip);

                    if (_results.TryGetValue(path, out Analysis a))
                    {
                        if (!a.Ok)
                        {
                            GUILayout.Label(a.Error, EditorStyles.miniLabel, GUILayout.Width(205));
                        }
                        else
                        {
                            bool stale = !Mathf.Approximately(a.ThresholdDb, _settings.ThresholdDb);
                            GUIStyle style = new GUIStyle(EditorStyles.miniLabel);
                            if (!stale && a.LeadMs > 20.0f) style.fontStyle = FontStyle.Bold;
                            GUILayout.Label(stale ? "analyze again" : a.LeadMs.ToString("0") + " ms", style, GUILayout.Width(75));
                            GUILayout.Label(stale ? "" : a.TailMs.ToString("0") + " ms", EditorStyles.miniLabel, GUILayout.Width(70));
                            GUILayout.Label(a.LengthMs.ToString("0") + " ms", EditorStyles.miniLabel, GUILayout.Width(60));
                        }
                    }
                    else
                    {
                        GUILayout.Label("", GUILayout.Width(205));
                    }
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private void AnalyzeAll()
        {
            try
            {
                for (int i = 0; i < _clips.Count; i++)
                {
                    if (_clips[i] == null) continue;
                    EditorUtility.DisplayProgressBar("Trim Silence", "Analyzing " + _clips[i].name, (float)i / _clips.Count);
                    _results[AssetDatabase.GetAssetPath(_clips[i])] = Analyze(_clips[i], _settings.ThresholdDb, out _);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private void TrimAll()
        {
            if (_settings.Mode == OutputMode.ReplaceOriginal &&
                !EditorUtility.DisplayDialog("Trim Silence", "Replace " + _clips.Count + " clip(s) with trimmed versions?\n\nThe originals are copied to AudioTrimBackups/ in your project folder first.", "Replace", "Cancel"))
            {
                return;
            }

            var paths = new List<string>();
            var report = new StringBuilder();
            int trimmed = 0;

            try
            {
                for (int i = 0; i < _clips.Count; i++)
                {
                    if (_clips[i] == null) continue;
                    EditorUtility.DisplayProgressBar("Trim Silence", "Trimming " + _clips[i].name, (float)i / _clips.Count);

                    bool ok = TrimClip(_clips[i], _settings, out string message, out string resultPath);
                    if (ok) trimmed++;
                    report.AppendLine(message);
                    paths.Add(resultPath ?? AssetDatabase.GetAssetPath(_clips[i]));
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Debug.Log("[Trim Silence] Trimmed " + trimmed + " of " + _clips.Count + " clip(s):\n" + report);

            // the clip objects may have been swapped out, so reload them from disk
            _results.Clear();
            _clips.Clear();
            foreach (string path in paths)
            {
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null && !_clips.Contains(clip)) _clips.Add(clip);
            }

            AnalyzeAll();
        }

        // ---------- the actual work (public so it can be scripted) ----------

        /// <summary>Measures the silence at the start and end of a clip.</summary>
        public static Analysis Analyze(AudioClip clip, float thresholdDb, out float[] samples)
        {
            var result = new Analysis { ThresholdDb = thresholdDb, FirstLoud = -1, LastLoud = -1 };
            samples = null;

            if (!ReadSamples(clip, out samples, out result.Channels, out result.Frequency, out result.Error)) return result;

            result.Ok = true;
            result.Frames = samples.Length / result.Channels;

            float threshold = Mathf.Pow(10.0f, thresholdDb / 20.0f);
            int channels = result.Channels;

            for (int f = 0; f < result.Frames && result.FirstLoud < 0; f++)
            {
                for (int c = 0; c < channels; c++)
                {
                    if (Mathf.Abs(samples[f * channels + c]) >= threshold) { result.FirstLoud = f; break; }
                }
            }

            for (int f = result.Frames - 1; f >= 0 && result.LastLoud < 0; f--)
            {
                for (int c = 0; c < channels; c++)
                {
                    if (Mathf.Abs(samples[f * channels + c]) >= threshold) { result.LastLoud = f; break; }
                }
            }

            if (result.FirstLoud < 0) { result.Ok = false; result.Error = "silent (nothing above threshold)"; }
            return result;
        }

        /// <summary>Trims one clip. resultPath is the asset path of the trimmed clip.</summary>
        public static bool TrimClip(AudioClip clip, Settings settings, out string message, out string resultPath)
        {
            resultPath = null;
            string assetPath = AssetDatabase.GetAssetPath(clip);
            Analysis a = Analyze(clip, settings.ThresholdDb, out float[] samples);

            if (!a.Ok)
            {
                message = "  " + clip.name + ": skipped, " + a.Error;
                return false;
            }

            int ch = a.Channels;
            int perMs = Mathf.Max(1, a.Frequency / 1000);
            int start = Mathf.Max(0, a.FirstLoud - Mathf.RoundToInt(settings.PreRollMs * perMs));
            int end = settings.TrimEnd ? Mathf.Min(a.Frames, a.LastLoud + 1 + Mathf.RoundToInt(settings.EndPaddingMs * perMs)) : a.Frames;

            if (start == 0 && end == a.Frames)
            {
                message = "  " + clip.name + ": nothing to trim";
                return false;
            }

            int frames = end - start;
            var output = new float[frames * ch];
            Array.Copy(samples, start * ch, output, 0, output.Length);

            // fades only where something was cut, so untouched edges stay exactly as they were
            if (start > 0) Fade(output, ch, frames, Mathf.RoundToInt(settings.FadeInMs * perMs), true);
            if (end < a.Frames) Fade(output, ch, frames, Mathf.RoundToInt(settings.FadeOutMs * perMs), false);

            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string fullPath = Path.Combine(projectRoot, assetPath);
            string extension = Path.GetExtension(assetPath).ToLowerInvariant();
            string cutInfo = (start * 1000.0f / a.Frequency).ToString("0") + " ms off the start" +
                             (end < a.Frames ? ", " + ((a.Frames - end) * 1000.0f / a.Frequency).ToString("0") + " ms off the end" : "");

            if (settings.Mode == OutputMode.NewFile)
            {
                string newAssetPath = Path.Combine(Path.GetDirectoryName(assetPath), Path.GetFileNameWithoutExtension(assetPath) + "_trimmed.wav").Replace('\\', '/');
                WriteWav(Path.Combine(projectRoot, newAssetPath), output, ch, a.Frequency);
                AssetDatabase.ImportAsset(newAssetPath, ImportAssetOptions.ForceUpdate);

                if (AssetImporter.GetAtPath(assetPath) is AudioImporter from && AssetImporter.GetAtPath(newAssetPath) is AudioImporter to)
                {
                    CopyImportSettings(from, to);
                    to.SaveAndReimport();
                }

                resultPath = newAssetPath;
                message = "  " + clip.name + ": " + cutInfo + " -> " + newAssetPath;
                return true;
            }

            // replace: back up the original and its .meta first
            string backupDir = Path.Combine(projectRoot, "AudioTrimBackups", DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"), Path.GetDirectoryName(assetPath));
            Directory.CreateDirectory(backupDir);
            File.Copy(fullPath, Path.Combine(backupDir, Path.GetFileName(fullPath)), true);
            if (File.Exists(fullPath + ".meta")) File.Copy(fullPath + ".meta", Path.Combine(backupDir, Path.GetFileName(fullPath) + ".meta"), true);

            if (extension == ".wav")
            {
                // same file, same .meta, so the GUID and import settings stay put
                WriteWav(fullPath, output, ch, a.Frequency);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                resultPath = assetPath;
            }
            else
            {
                // MP3/OGG can't be written, so it becomes a WAV that takes over the old .meta (and with it the GUID,
                // so references still point at it)
                string newAssetPath = Path.ChangeExtension(assetPath, ".wav").Replace('\\', '/');
                string newFullPath = Path.Combine(projectRoot, newAssetPath);

                if (File.Exists(newFullPath))
                {
                    message = "  " + clip.name + ": skipped, " + newAssetPath + " already exists";
                    return false;
                }

                WriteWav(newFullPath, output, ch, a.Frequency);
                File.Move(fullPath + ".meta", newFullPath + ".meta");
                File.Delete(fullPath);
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                resultPath = newAssetPath;
            }

            message = "  " + clip.name + ": " + cutInfo + " (replaced, backup in AudioTrimBackups/)";
            return true;
        }

        // ---------- helpers ----------

        private static void Fade(float[] data, int channels, int frames, int fadeFrames, bool fadeIn)
        {
            fadeFrames = Mathf.Min(fadeFrames, frames);
            for (int i = 0; i < fadeFrames; i++)
            {
                float gain = (float)i / fadeFrames;
                int frame = fadeIn ? i : frames - 1 - i;
                for (int c = 0; c < channels; c++) data[frame * channels + c] *= gain;
            }
        }

        private static string ActivePlatform() => BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget).ToString();

        /// <summary>
        /// Gets the clip's full-quality samples. Compressed or streamed clips can't be read, so the clip is briefly
        /// re-imported as uncompressed PCM, then put back exactly as it was.
        /// </summary>
        private static bool ReadSamples(AudioClip clip, out float[] samples, out int channels, out int frequency, out string error)
        {
            samples = null;
            channels = 0;
            frequency = 0;
            error = null;

            string path = AssetDatabase.GetAssetPath(clip);
            if (!(AssetImporter.GetAtPath(path) is AudioImporter importer))
            {
                error = "not an imported audio file";
                return false;
            }

            string platform = ActivePlatform();
            AudioImporterSampleSettings saved = importer.defaultSampleSettings;
            bool hasOverride = importer.ContainsSampleSettingsOverride(platform);
            AudioImporterSampleSettings savedOverride = hasOverride ? importer.GetOverrideSampleSettings(platform) : default;
            bool savedMono = importer.forceToMono;
            bool savedBackground = importer.loadInBackground;

            AudioImporterSampleSettings active = hasOverride ? savedOverride : saved;
            bool needsReimport = active.loadType != AudioClipLoadType.DecompressOnLoad ||
                                 active.compressionFormat != AudioCompressionFormat.PCM ||
                                 active.sampleRateSetting != AudioSampleRateSetting.PreserveSampleRate ||
                                 savedMono || savedBackground;

            try
            {
                if (needsReimport)
                {
                    AudioImporterSampleSettings temp = saved;
                    temp.loadType = AudioClipLoadType.DecompressOnLoad;
                    temp.compressionFormat = AudioCompressionFormat.PCM;
                    temp.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                    temp.preloadAudioData = true;
                    importer.defaultSampleSettings = temp;
                    if (hasOverride) importer.ClearSampleSettingOverride(platform);
                    importer.forceToMono = false;
                    importer.loadInBackground = false;
                    importer.SaveAndReimport();
                    clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                }

                if (clip == null)
                {
                    error = "couldn't load the clip";
                    return false;
                }

                clip.LoadAudioData();
                channels = clip.channels;
                frequency = clip.frequency;
                samples = new float[clip.samples * clip.channels];

                if (channels < 1 || frequency < 1 || !clip.GetData(samples, 0))
                {
                    error = "couldn't read the clip's audio";
                    return false;
                }

                return true;
            }
            finally
            {
                if (needsReimport)
                {
                    importer.defaultSampleSettings = saved;
                    if (hasOverride) importer.SetOverrideSampleSettings(platform, savedOverride);
                    importer.forceToMono = savedMono;
                    importer.loadInBackground = savedBackground;
                    importer.SaveAndReimport();
                }
            }
        }

        private static void CopyImportSettings(AudioImporter from, AudioImporter to)
        {
            to.defaultSampleSettings = from.defaultSampleSettings;
            to.forceToMono = from.forceToMono;
            to.loadInBackground = from.loadInBackground;
            to.ambisonic = from.ambisonic;

            string platform = ActivePlatform();
            if (from.ContainsSampleSettingsOverride(platform)) to.SetOverrideSampleSettings(platform, from.GetOverrideSampleSettings(platform));
        }

        /// <summary>Writes 16-bit PCM WAV.</summary>
        private static void WriteWav(string fullPath, float[] samples, int channels, int frequency)
        {
            int dataBytes = samples.Length * 2;

            using (var stream = new FileStream(fullPath, FileMode.Create, FileAccess.Write))
            using (var w = new BinaryWriter(stream))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + dataBytes);
                w.Write(Encoding.ASCII.GetBytes("WAVE"));
                w.Write(Encoding.ASCII.GetBytes("fmt "));
                w.Write(16);                          // fmt chunk size
                w.Write((short)1);                    // PCM
                w.Write((short)channels);
                w.Write(frequency);
                w.Write(frequency * channels * 2);    // bytes per second
                w.Write((short)(channels * 2));       // block align
                w.Write((short)16);                   // bits per sample
                w.Write(Encoding.ASCII.GetBytes("data"));
                w.Write(dataBytes);

                for (int i = 0; i < samples.Length; i++)
                {
                    w.Write((short)Mathf.Clamp(Mathf.RoundToInt(samples[i] * 32767.0f), -32768, 32767));
                }
            }
        }
    }
}
