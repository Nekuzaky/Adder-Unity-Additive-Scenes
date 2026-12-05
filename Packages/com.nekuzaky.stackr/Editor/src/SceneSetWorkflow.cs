using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Stackr.Editor
{
    internal static class SceneSetWorkflow
    {
        #region Main API

        public static List<string> ScenePaths(IEnumerable<Object> objects) => objects == null
            ? new List<string>()
            : objects.OfType<SceneAsset>().Select(AssetDatabase.GetAssetPath).Where(path => !string.IsNullOrEmpty(path)).Distinct().ToList();

        public static int AppendScenes(SceneSet set, IEnumerable<string> scenePaths)
        {
            if (set == null || scenePaths == null) return 0;
            var scenes = (set.m_scenes ?? System.Array.Empty<SceneReference>()).ToList();
            var added = new List<SceneReference>();
            foreach (var path in scenePaths)
            {
                if (!SceneSetTools.SceneExists(path)) continue;
                if (scenes.Exists(reference => reference != null && reference.Path == path) || added.Exists(reference => reference.Path == path)) continue;
                added.Add(new SceneReference(path, AssetDatabase.AssetPathToGUID(path)));
            }
            if (added.Count == 0) return 0;

            Undo.RecordObject(set, added.Count == 1 ? "Add Scene To Scene Set" : "Add Scenes To Scene Set");
            scenes.AddRange(added);
            set.m_scenes = scenes.ToArray();
            EditorUtility.SetDirty(set);
            return added.Count;
        }

        public static List<string> OpenSavedScenes()
        {
            var paths = new List<string>();
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && !string.IsNullOrEmpty(scene.path) && !paths.Contains(scene.path)) paths.Add(scene.path);
            }
            return paths;
        }

        public static bool UpdateFromOpenScenes(SceneSet set) => UpdateFromScenes(set, OpenSavedScenes(), SceneManager.GetActiveScene().path);

        internal static bool UpdateFromScenes(SceneSet set, List<string> openScenes, string activeScene)
        {
            if (set == null) return false;
            var fromIncludes = new List<string>();
            foreach (var include in set.CollectSets())
            {
                if (include == set) continue;
                for (var i = 0; i < include.Count; i++)
                {
                    var path = include.m_scenes[i]?.Path;
                    if (!string.IsNullOrEmpty(path)) fromIncludes.Add(path);
                }
            }
            var own = openScenes.Where(path => SceneSetTools.SceneExists(path) && !fromIncludes.Contains(path)).Distinct().ToList();
            if (own.Count == 0) return false;

            Undo.RecordObject(set, "Update Scene Set From Open Scenes");
            set.m_scenes = own.Select(path => new SceneReference(path, AssetDatabase.AssetPathToGUID(path))).ToArray();
            set.m_activeScene = own.IndexOf(activeScene);
            EditorUtility.SetDirty(set);
            return true;
        }

        public static List<string> BuildScenesWithoutSet(IEnumerable<SceneSet> sets)
        {
            var used = new HashSet<string>();
            foreach (var set in sets)
            {
                if (set != null) used.UnionWith(SceneSetTools.ScenePaths(set));
            }
            return EditorBuildSettings.scenes
                .Where(scene => scene.enabled && SceneSetTools.SceneExists(scene.path) && !used.Contains(scene.path))
                .Select(scene => scene.path)
                .Distinct()
                .ToList();
        }

        public static List<SceneSet> ImportBuildScenes(string folder) => WorkflowMenus.CreateSetPerScene(BuildScenesWithoutSet(SceneSetTools.FindAll()), folder);

        public static void MakeBootSet(SceneSet set)
        {
            if (set == null) return;
            var settings = StackrSettingsProvider.GetOrCreate();
            Undo.RecordObjects(new Object[] { settings, set }, "Make Boot Set");
            set.m_persistent = true;
            settings.m_bootSet = set;
            settings.m_loadBootSetOnStart = true;
            EditorUtility.SetDirty(set);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        public static string SelectedFolder()
        {
            foreach (var selected in Selection.objects)
            {
                var path = AssetDatabase.GetAssetPath(selected);
                if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets")) continue;
                if (AssetDatabase.IsValidFolder(path)) return path;
                return Path.GetDirectoryName(path)!.Replace('\\', '/');
            }
            return "Assets";
        }

        public static SceneSet CreateEmptySet(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder)) folder = "Assets";
            var set = ScriptableObject.CreateInstance<SceneSet>();
            AssetDatabase.CreateAsset(set, AssetDatabase.GenerateUniqueAssetPath($"{folder}/SO_SceneSet.asset"));
            return set;
        }

        public static SceneSet Duplicate(SceneSet set)
        {
            var path = AssetDatabase.GetAssetPath(set);
            if (string.IsNullOrEmpty(path)) return null;
            var copy = AssetDatabase.GenerateUniqueAssetPath(path);
            return AssetDatabase.CopyAsset(path, copy) ? AssetDatabase.LoadAssetAtPath<SceneSet>(copy) : null;
        }

        public static string Rename(SceneSet set, string name)
        {
            var path = AssetDatabase.GetAssetPath(set);
            if (string.IsNullOrEmpty(path) || string.IsNullOrWhiteSpace(name) || name == set.name) return null;
            var error = AssetDatabase.RenameAsset(path, name.Trim());
            return string.IsNullOrEmpty(error) ? null : error;
        }

        public static bool Delete(SceneSet set)
        {
            var path = AssetDatabase.GetAssetPath(set);
            if (string.IsNullOrEmpty(path)) return false;
            if (!EditorUtility.DisplayDialog("Delete Scene Set", $"Move {set.name} to the trash?\n\n{path}\n\nIts scenes are kept. Loaders, zones and other sets that use it lose the reference.", "Delete", "Cancel")) return false;
            return AssetDatabase.MoveAssetToTrash(path);
        }

        #endregion


        #region Tools and Utilities

        [MenuItem("Tools/Stackr/Import Build Scenes...", priority = 24)]
        private static void ImportBuildScenesFromMenu()
        {
            var missing = BuildScenesWithoutSet(SceneSetTools.FindAll());
            if (missing.Count == 0)
            {
                EditorUtility.DisplayDialog("Stackr", "Every enabled scene of the build's scene list is already in a Scene Set.", "OK");
                return;
            }

            var absolute = EditorUtility.OpenFolderPanel($"Folder for {Ui.Count(missing.Count, "new Scene Set")}", "Assets", string.Empty);
            if (string.IsNullOrEmpty(absolute)) return;
            var folder = ProjectRelative(absolute);
            if (folder == null)
            {
                EditorUtility.DisplayDialog("Stackr", "Choose a folder inside the project's Assets folder.", "OK");
                return;
            }

            var created = WorkflowMenus.CreateSetPerScene(missing, folder);
            var report = $"Created {Ui.Count(created.Count, "Scene Set")} in {folder}: {string.Join(", ", created.Select(set => set.name))}.";
            var first = EditorBuildSettings.scenes.FirstOrDefault(scene => scene.enabled)?.path;
            var firstSet = created.FirstOrDefault(set => set.Contains(first));
            var settings = StackrSettingsProvider.Find();
            if (firstSet != null && settings?.m_bootSet != firstSet)
            {
                var replace = settings?.m_bootSet != null ? $" It replaces {settings.m_bootSet.name}." : string.Empty;
                if (EditorUtility.DisplayDialog("Stackr", $"Make {firstSet.name}, the first scene of the build, the persistent boot set loaded when the game starts?{replace}", "Make Boot Set", "No"))
                {
                    MakeBootSet(firstSet);
                    report += $" {firstSet.name} is the persistent boot set.";
                }
            }
            Debug.Log("[Stackr] " + report);
            Selection.objects = created.Cast<Object>().ToArray();
            if (created.Count > 0) EditorGUIUtility.PingObject(created[0]);
            EditorUtility.DisplayDialog("Stackr", report, "OK");
        }

        internal static string ProjectRelative(string absolute)
        {
            var full = absolute.Replace('\\', '/').TrimEnd('/');
            var assets = Application.dataPath.Replace('\\', '/');
            if (string.Equals(full, assets, System.StringComparison.OrdinalIgnoreCase)) return "Assets";
            if (!full.StartsWith(assets + "/", System.StringComparison.OrdinalIgnoreCase)) return null;
            return "Assets" + full.Substring(assets.Length);
        }

        #endregion
    }
}
