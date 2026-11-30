using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Adder.Editor
{
    /// <summary>
    /// Editor streaming: in Edit Mode, opens the sets of Streaming Zones near the Scene view camera and closes them
    /// when it flies away, like the editors of open-world engines. It only closes scenes it opened itself, and never
    /// a scene with unsaved changes, the active scene or a scene that holds Streaming Zones.
    /// </summary>
    [InitializeOnLoad]
    internal static class EditorStreaming
    {
        #region Public

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(EnabledKey, false);
            set
            {
                EditorPrefs.SetBool(EnabledKey, value);
                if (!value) CloseOpened();
            }
        }

        /// <summary>Scenes editor streaming opened and still has open.</summary>
        public static IReadOnlyCollection<string> Opened => _opened;

        #endregion


        #region Private and Protected

        private const string EnabledKey = "Adder.EditorStreaming";
        private const double Interval = 0.4;

        private static readonly HashSet<string> _opened = new();
        private static readonly List<string> _scratch = new();
        private static double _next;

        #endregion


        #region Unity API

        static EditorStreaming()
        {
            EditorApplication.update += Update;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode) _opened.Clear();
            };
        }

        #endregion


        #region Main API

        /// <summary>One pass: open what is near <paramref name="viewer"/>, close what editor streaming opened and is far.</summary>
        public static void Step(Vector3 viewer)
        {
            var zones = Object.FindObjectsByType<StreamingZone>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var wanted = new HashSet<string>();
            foreach (var zone in zones)
            {
                if (zone.m_sceneSet == null) continue;
                var distance = Mathf.Sqrt(zone.WorldBounds.SqrDistance(viewer));
                zone.m_sceneSet.CollectScenes(_scratch);
                var open = SceneSetTools.IsOpen(zone.m_sceneSet);
                var limit = open ? zone.m_unloadDistance : zone.m_loadDistance;
                if (distance > limit) continue;
                foreach (var path in _scratch) wanted.Add(path);
            }

            foreach (var path in wanted) Open(path);
            CloseUnwanted(wanted);
        }

        #endregion


        #region Tools and Utilities

        private static void Update()
        {
            if (!Enabled || Application.isPlaying || EditorApplication.isCompiling || EditorApplication.timeSinceStartup < _next) return;
            _next = EditorApplication.timeSinceStartup + Interval;
            var view = SceneView.lastActiveSceneView;
            if (view == null || view.camera == null) return;
            Step(view.camera.transform.position);
        }

        private static void Open(string path)
        {
            if (SceneManager.GetSceneByPath(path).isLoaded || AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) return;
            EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            _opened.Add(path);
        }

        private static void CloseUnwanted(HashSet<string> wanted)
        {
            _scratch.Clear();
            foreach (var path in _opened)
            {
                if (!wanted.Contains(path)) _scratch.Add(path);
            }
            foreach (var path in _scratch)
            {
                var scene = SceneManager.GetSceneByPath(path);
                if (!scene.isLoaded)
                {
                    _opened.Remove(path);
                    continue;
                }
                if (!CanClose(scene)) continue;
                EditorSceneManager.CloseScene(scene, removeScene: true);
                _opened.Remove(path);
            }
        }

        private static bool CanClose(Scene scene)
        {
            if (scene.isDirty || scene == SceneManager.GetActiveScene() || SceneManager.sceneCount <= 1) return false;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.GetComponentInChildren<StreamingZone>(includeInactive: true) != null) return false;
            }
            return true;
        }

        private static void CloseOpened()
        {
            CloseUnwanted(new HashSet<string>());
            _opened.Clear();
        }

        #endregion
    }
}
