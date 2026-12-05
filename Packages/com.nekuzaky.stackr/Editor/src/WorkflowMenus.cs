using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Stackr.Editor
{
    internal static class WorkflowMenus
    {
        #region Main API

        [MenuItem("Assets/Create/Stackr/Scene Set From Selected Scenes", priority = 199)]
        public static void CreateSetFromSelection()
        {
            var scenes = Selection.objects.OfType<SceneAsset>().Select(AssetDatabase.GetAssetPath).OrderBy(path => path).ToList();
            if (scenes.Count == 0) return;

            var folder = Path.GetDirectoryName(scenes[0])!.Replace('\\', '/');
            var set = ScriptableObject.CreateInstance<SceneSet>();
            set.m_scenes = scenes.Select(path => new SceneReference(path, AssetDatabase.AssetPathToGUID(path))).ToArray();
            var name = scenes.Count == 1 ? Path.GetFileNameWithoutExtension(scenes[0]).Replace("SC_", string.Empty) : Path.GetFileName(folder);
            var path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/SO_{name}.asset");
            AssetDatabase.CreateAsset(set, path);
            Selection.activeObject = set;
            EditorGUIUtility.PingObject(set);
        }

        [MenuItem("Assets/Create/Stackr/Scene Set From Selected Scenes", validate = true)]
        public static bool CanCreateSetFromSelection() => Selection.objects.OfType<SceneAsset>().Any();

        [MenuItem("Assets/Create/Stackr/One Scene Set Per Selected Scene", priority = 200)]
        public static void CreateSetPerSceneFromSelection()
        {
            var created = CreateSetPerScene(Selection.objects.OfType<SceneAsset>().Select(AssetDatabase.GetAssetPath));
            if (created.Count == 0) return;
            Selection.objects = created.Cast<Object>().ToArray();
            EditorGUIUtility.PingObject(created[0]);
        }

        [MenuItem("Assets/Create/Stackr/One Scene Set Per Selected Scene", validate = true)]
        public static bool CanCreateSetPerSceneFromSelection() => Selection.objects.OfType<SceneAsset>().Any();

        public static List<SceneSet> CreateSetPerScene(IEnumerable<string> scenePaths, string targetFolder = null)
        {
            var created = new List<SceneSet>();
            foreach (var scene in scenePaths.Distinct().OrderBy(path => path, System.StringComparer.Ordinal))
            {
                var folder = !string.IsNullOrEmpty(targetFolder) ? targetFolder : Path.GetDirectoryName(scene)!.Replace('\\', '/');
                var set = ScriptableObject.CreateInstance<SceneSet>();
                set.m_scenes = new[] { new SceneReference(scene, AssetDatabase.AssetPathToGUID(scene)) };
                var name = Path.GetFileNameWithoutExtension(scene).Replace("SC_", string.Empty);
                AssetDatabase.CreateAsset(set, AssetDatabase.GenerateUniqueAssetPath($"{folder}/SO_{name}.asset"));
                created.Add(set);
            }
            return created;
        }

        [MenuItem("Tools/Stackr/Create Streaming Zones For Selected Sets", priority = 22)]
        public static void CreateZonesForSelection()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var sets = Selection.objects.OfType<SceneSet>().ToList();
            if (sets.Count == 0)
            {
                EditorUtility.DisplayDialog("Stackr", "Select one or more Scene Sets in the Project window first. Each gets a Streaming Zone sized to the content of its scenes, in the active scene.", "OK");
                return;
            }
            var created = CreateZones(sets, SceneManager.GetActiveScene());
            Selection.objects = created.Select(zone => (Object)zone.gameObject).ToArray();
        }

        [MenuItem("Tools/Stackr/Create Streaming Zones For Selected Sets", validate = true)]
        public static bool CanCreateZonesForSelection() => !EditorApplication.isPlayingOrWillChangePlaymode;

        public static List<StreamingZone> CreateZones(IEnumerable<SceneSet> sets, Scene target)
        {
            var created = new List<StreamingZone>();
            if (Application.isPlaying) return created;
            var parent = FindOrCreateParent(target);
            foreach (var set in sets)
            {
                if (!TryMeasure(set, out var bounds))
                {
                    Debug.LogWarning($"[Stackr] {set.name} has no renderer or collider to measure: no zone created.", set);
                    continue;
                }

                var host = new GameObject($"Zone {set.name}");
                Undo.RegisterCreatedObjectUndo(host, "Create Streaming Zones");
                host.transform.SetParent(parent, worldPositionStays: false);
                host.transform.position = bounds.center;
                var zone = host.AddComponent<StreamingZone>();
                zone.m_sceneSet = set;
                zone.m_size = bounds.size;
                var reach = Mathf.Max(bounds.size.x, bounds.size.z);
                zone.m_loadDistance = Mathf.Round(Mathf.Max(10f, reach * 0.35f));
                zone.m_unloadDistance = Mathf.Round(zone.m_loadDistance * 1.6f);
                created.Add(zone);
            }
            if (created.Count > 0) EditorSceneManager.MarkSceneDirty(target);
            return created;
        }

        #endregion


        #region Tools and Utilities

        private static Transform FindOrCreateParent(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "Streaming Zones") return root.transform;
            }
            var parent = new GameObject("Streaming Zones");
            Undo.RegisterCreatedObjectUndo(parent, "Create Streaming Zones");
            SceneManager.MoveGameObjectToScene(parent, scene);
            return parent.transform;
        }

        private static bool TryMeasure(SceneSet set, out Bounds bounds)
        {
            bounds = new Bounds();
            var found = false;
            var opened = new List<Scene>();
            var paths = new List<string>();
            set.CollectScenes(paths);
            foreach (var path in paths)
            {
                var scene = SceneManager.GetSceneByPath(path);
                if (!scene.isLoaded)
                {
                    if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) continue;
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    opened.Add(scene);
                }
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var renderer in root.GetComponentsInChildren<Renderer>()) Grow(ref bounds, ref found, renderer.bounds);
                    foreach (var collider in root.GetComponentsInChildren<Collider>()) Grow(ref bounds, ref found, collider.bounds);
                }
            }
            foreach (var scene in opened) EditorSceneManager.CloseScene(scene, removeScene: true);
            return found;
        }

        private static void Grow(ref Bounds bounds, ref bool found, Bounds more)
        {
            if (!found) bounds = more;
            else bounds.Encapsulate(more);
            found = true;
        }

        #endregion
    }
}
