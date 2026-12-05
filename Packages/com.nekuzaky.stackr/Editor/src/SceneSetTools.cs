using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Stackr.Editor
{
    internal enum SetOpenState
    {
        Closed,
        Partial,
        Open,
    }

    public static class SceneSetTools
    {
        #region Main API

        public static List<SceneSet> FindAll()
        {
            var sets = new List<SceneSet>();
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(SceneSet)))
            {
                var set = AssetDatabase.LoadAssetAtPath<SceneSet>(AssetDatabase.GUIDToAssetPath(guid));
                if (set != null) sets.Add(set);
            }
            sets.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return sets;
        }

        public static void Open(SceneSet set, bool additive)
        {
            if (set == null || EditorApplication.isPlayingOrWillChangePlaymode || !ScenePaths(set).Exists(SceneExists)) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            OpenScenes(set, additive);
        }

        public static void Close(SceneSet set)
        {
            if (set == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scenes = ScenesToClose(set, FindAll());
            if (scenes.Count == 0 || !EditorSceneManager.SaveModifiedScenesIfUserWantsTo(scenes.ToArray())) return;
            CloseScenes(scenes);
        }

        public static bool IsOpen(SceneSet set) => OpenState(set) == SetOpenState.Open;

        public static bool IsOpen(string path) => SceneManager.GetSceneByPath(path).isLoaded;

        public static bool Exists(SceneReference reference) => reference != null && SceneExists(reference.Path);

        public static bool SceneExists(string path) => !string.IsNullOrEmpty(path) && AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null;

        public static List<string> ScenePaths(SceneSet set)
        {
            var paths = new List<string>();
            if (set != null) set.CollectScenes(paths);
            return paths;
        }

        internal static SetOpenState OpenState(SceneSet set)
        {
            var open = false;
            var closed = false;
            foreach (var path in ScenePaths(set))
            {
                if (IsOpen(path)) open = true;
                else if (SceneExists(path)) closed = true;
            }
            if (!open) return SetOpenState.Closed;
            return closed ? SetOpenState.Partial : SetOpenState.Open;
        }

        internal static void OpenScenes(SceneSet set, bool additive)
        {
            var first = !additive;
            foreach (var path in ScenePaths(set))
            {
                if (!SceneExists(path) || (!first && IsOpen(path))) continue;
                EditorSceneManager.OpenScene(path, first ? OpenSceneMode.Single : OpenSceneMode.Additive);
                first = false;
            }

            var active = set.ActiveScene;
            if (Exists(active) && IsOpen(active.Path)) SceneManager.SetActiveScene(SceneManager.GetSceneByPath(active.Path));
        }

        internal static List<Scene> ScenesToClose(SceneSet set, IEnumerable<SceneSet> others)
        {
            var paths = ScenePaths(set);
            var closing = new HashSet<string>(paths);
            var needed = new HashSet<string>();
            foreach (var other in others)
            {
                if (other == null || other == set || !IsOpen(other)) continue;
                var used = ScenePaths(other).FindAll(IsOpen);
                if (!used.TrueForAll(closing.Contains)) needed.UnionWith(used);
            }

            var scenes = new List<Scene>();
            foreach (var path in paths)
            {
                if (!needed.Contains(path) && IsOpen(path)) scenes.Add(SceneManager.GetSceneByPath(path));
            }
            return scenes;
        }

        internal static void CloseScenes(List<Scene> scenes)
        {
            foreach (var scene in scenes)
            {
                if (SceneManager.sceneCount <= 1) break;
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        internal static List<SceneSet> Independent(List<SceneSet> users) =>
            users.FindAll(user => !users.Exists(other => other != user && other.CollectSets().Contains(user)));

        public static bool IsInBuild(string path) =>
            EditorBuildSettings.scenes.Any(scene => scene.enabled && scene.path == path);

        public static List<string> Validate(SceneSet set)
        {
            var problems = new List<string>();
            if (set.Count == 0 && ScenePaths(set).Count == 0) problems.Add("The set has no scenes.");

            var seen = new HashSet<string>();
            for (var i = 0; i < set.Count; i++)
            {
                var reference = set.m_scenes[i];
                if (reference == null || !reference.IsValid) problems.Add($"Slot {i} is empty.");
                else if (!Exists(reference)) problems.Add($"{reference.Path} no longer exists.");
                else if (!seen.Add(reference.Path)) problems.Add($"{reference.Name} is in the set twice.");
            }
            return problems;
        }

        public static List<string> MissingFromBuild(SceneSet set)
        {
            return ScenePaths(set).FindAll(path => SceneExists(path) && !IsInBuild(path));
        }

        public static List<string> MissingFrom(SceneSet set, ICollection<string> scenes)
        {
            var missing = new List<string>();
            foreach (var reference in set.m_scenes)
            {
                if (Exists(reference) && !scenes.Contains(reference.Path) && !missing.Contains(reference.Path)) missing.Add(reference.Path);
            }
            return missing;
        }

        public static int AddToBuild(IEnumerable<string> paths)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            var added = 0;
            foreach (var path in paths)
            {
                var index = scenes.FindIndex(scene => scene.path == path);
                if (index >= 0 && scenes[index].enabled) continue;
                if (index >= 0) scenes[index] = new EditorBuildSettingsScene(path, enabled: true);
                else scenes.Add(new EditorBuildSettingsScene(path, enabled: true));
                added++;
            }
            if (added > 0) EditorBuildSettings.scenes = scenes.ToArray();
            return added;
        }

        public static Dictionary<string, List<SceneSet>> UsageMap(IEnumerable<SceneSet> sets)
        {
            var map = new Dictionary<string, List<SceneSet>>();
            foreach (var set in sets)
            {
                if (set == null) continue;
                foreach (var path in ScenePaths(set))
                {
                    if (!map.TryGetValue(path, out var users)) map[path] = users = new List<SceneSet>();
                    if (!users.Contains(set)) users.Add(set);
                }
            }
            return map;
        }

        public static int RefreshPaths()
        {
            var changed = 0;
            foreach (var set in FindAll())
            {
                var dirty = false;
                foreach (var reference in set.m_scenes) dirty |= reference != null && reference.Refresh();
                if (!dirty) continue;
                EditorUtility.SetDirty(set);
                changed++;
            }
            if (changed > 0) AssetDatabase.SaveAssets();
            return changed;
        }

        #endregion


        #region Tools and Utilities

        [MenuItem("Tools/Stackr/Add Scene Sets To Build", priority = 20)]
        private static void AddAllToBuild()
        {
            var paths = FindAll().SelectMany(MissingFromBuild).Distinct().ToList();
            var added = AddToBuild(paths);
            Debug.Log(added == 0 ? "[Stackr] Every scene of every Scene Set is already in the build." : $"[Stackr] Added {Ui.Count(added, "scene")} to the build: {string.Join(", ", paths)}");
        }

        [MenuItem("Tools/Stackr/Create Scene Set From Open Scenes", priority = 21)]
        private static void CreateFromOpenScenes()
        {
            var references = new List<SceneReference>();
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (string.IsNullOrEmpty(scene.path)) continue;
                references.Add(new SceneReference(scene.path, AssetDatabase.AssetPathToGUID(scene.path)));
            }
            if (references.Count == 0)
            {
                EditorUtility.DisplayDialog("Stackr", "Save the open scenes first: a Scene Set refers to scene assets.", "OK");
                return;
            }

            var path = EditorUtility.SaveFilePanelInProject("New Scene Set", "SO_SceneSet", "asset", "Where to save the Scene Set?");
            if (string.IsNullOrEmpty(path)) return;

            var set = ScriptableObject.CreateInstance<SceneSet>();
            set.m_scenes = references.ToArray();
            set.m_activeScene = Mathf.Max(0, references.FindIndex(reference => reference.Path == SceneManager.GetActiveScene().path));
            AssetDatabase.CreateAsset(set, path);
            Selection.activeObject = set;
        }

        #endregion
    }
}
