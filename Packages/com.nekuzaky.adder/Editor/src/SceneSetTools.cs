using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Adder.Editor
{
    /// <summary>
    /// Edit Mode helpers for Scene Sets: open them in the editor, check them, add them to the build.
    /// </summary>
    public static class SceneSetTools
    {
        #region Main API

        /// <summary>Every Scene Set asset in the project, sorted by name.</summary>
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

        /// <summary>Opens the set in the editor. <paramref name="additive"/> keeps the scenes already open.</summary>
        public static void Open(SceneSet set, bool additive)
        {
            if (set == null || set.Count == 0) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var first = !additive;
            foreach (var reference in set.m_scenes)
            {
                if (!Exists(reference)) continue;
                var mode = first ? OpenSceneMode.Single : OpenSceneMode.Additive;
                if (!first && IsOpen(reference.Path)) continue;
                EditorSceneManager.OpenScene(reference.Path, mode);
                first = false;
            }

            var active = set.ActiveScene;
            if (Exists(active)) SceneManager.SetActiveScene(SceneManager.GetSceneByPath(active.Path));
        }

        /// <summary>Closes the set's scenes in the editor, keeping at least one scene open.</summary>
        public static void Close(SceneSet set)
        {
            if (set == null) return;
            var scenes = new List<Scene>();
            foreach (var reference in set.m_scenes)
            {
                var scene = reference != null ? SceneManager.GetSceneByPath(reference.Path) : default;
                if (scene.IsValid() && scene.isLoaded) scenes.Add(scene);
            }
            if (scenes.Count == 0 || !EditorSceneManager.SaveModifiedScenesIfUserWantsTo(scenes.ToArray())) return;

            foreach (var scene in scenes)
            {
                if (SceneManager.sceneCount <= 1) break;
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        /// <summary>True if every scene of the set is open in the editor.</summary>
        public static bool IsOpen(SceneSet set)
        {
            if (set == null || set.Count == 0) return false;
            foreach (var reference in set.m_scenes)
            {
                if (Exists(reference) && !IsOpen(reference.Path)) return false;
            }
            return true;
        }

        public static bool IsOpen(string path) => SceneManager.GetSceneByPath(path).isLoaded;

        public static bool Exists(SceneReference reference) =>
            reference != null && reference.IsValid && AssetDatabase.LoadAssetAtPath<SceneAsset>(reference.Path) != null;

        public static bool IsInBuild(string path) =>
            EditorBuildSettings.scenes.Any(scene => scene.enabled && scene.path == path);

        /// <summary>Problems with the set, in plain words. Empty when the set is fine.</summary>
        public static List<string> Validate(SceneSet set)
        {
            var problems = new List<string>();
            if (set.Count == 0) problems.Add("The set has no scenes.");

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

        /// <summary>Scenes of the set missing from the build's scene list.</summary>
        public static List<string> MissingFromBuild(SceneSet set)
        {
            var missing = new List<string>();
            foreach (var reference in set.m_scenes)
            {
                if (Exists(reference) && !IsInBuild(reference.Path) && !missing.Contains(reference.Path)) missing.Add(reference.Path);
            }
            return missing;
        }

        /// <summary>The scenes of the set that exist but are not in <paramref name="scenes"/> (the scenes of a build).</summary>
        public static List<string> MissingFrom(SceneSet set, ICollection<string> scenes)
        {
            var missing = new List<string>();
            foreach (var reference in set.m_scenes)
            {
                if (Exists(reference) && !scenes.Contains(reference.Path) && !missing.Contains(reference.Path)) missing.Add(reference.Path);
            }
            return missing;
        }

        /// <summary>Adds scenes to the build's scene list (enables them if they are listed but disabled).</summary>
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

        /// <summary>For every scene path, the sets that list it.</summary>
        public static Dictionary<string, List<SceneSet>> UsageMap(IEnumerable<SceneSet> sets)
        {
            var map = new Dictionary<string, List<SceneSet>>();
            foreach (var set in sets)
            {
                if (set == null) continue;
                foreach (var reference in set.m_scenes)
                {
                    if (reference == null || !reference.IsValid) continue;
                    if (!map.TryGetValue(reference.Path, out var users)) map[reference.Path] = users = new List<SceneSet>();
                    if (!users.Contains(set)) users.Add(set);
                }
            }
            return map;
        }

        /// <summary>Rewrites the stored paths of every set from the scene GUIDs. Returns the number of sets changed.</summary>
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

        [MenuItem("Tools/Adder/Add Scene Sets To Build", priority = 20)]
        private static void AddAllToBuild()
        {
            var paths = FindAll().SelectMany(MissingFromBuild).Distinct().ToList();
            var added = AddToBuild(paths);
            Debug.Log(added == 0 ? "[Adder] Every scene of every Scene Set is already in the build." : $"[Adder] Added {Ui.Count(added, "scene")} to the build: {string.Join(", ", paths)}");
        }

        [MenuItem("Tools/Adder/Create Scene Set From Open Scenes", priority = 21)]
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
                EditorUtility.DisplayDialog("Adder", "Save the open scenes first: a Scene Set refers to scene assets.", "OK");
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
