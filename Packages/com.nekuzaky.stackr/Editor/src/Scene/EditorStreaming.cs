using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Stackr.Editor
{
    [InitializeOnLoad]
    internal static class EditorStreaming
    {
        #region Public

        internal const string OpenedKey = "Stackr.EditorStreaming.Opened";

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(EnabledKey, false);
            set
            {
                EditorPrefs.SetBool(EnabledKey, value);
                if (!value && CanAct) CloseOpened();
            }
        }

        public static IReadOnlyCollection<string> Opened => _opened;

        #endregion


        #region Private and Protected

        private const double Interval = 0.4;

        private static readonly HashSet<string> _opened = new();
        private static readonly List<string> _scratch = new();
        private static double _next;

        private static string EnabledKey => "Stackr.EditorStreaming:" + Application.dataPath;

        private static bool CanAct =>
            !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && PrefabStageUtility.GetCurrentPrefabStage() == null;

        #endregion


        #region Unity API

        static EditorStreaming()
        {
            Restore();
            EditorApplication.update += Update;
        }

        #endregion


        #region Main API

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
                var limit = open ? zone.UnloadDistance : zone.LoadDistance;
                if (distance > limit) continue;
                foreach (var path in _scratch) wanted.Add(path);
            }

            foreach (var path in wanted) Open(path);
            CloseUnwanted(wanted);
        }

        internal static void Restore()
        {
            _opened.Clear();
            _opened.UnionWith(SessionState.GetString(OpenedKey, string.Empty).Split(new[] { '\n' }, System.StringSplitOptions.RemoveEmptyEntries));
        }

        #endregion


        #region Tools and Utilities

        private static void Update()
        {
            if (EditorApplication.timeSinceStartup < _next) return;
            _next = EditorApplication.timeSinceStartup + Interval;
            if (!CanAct) return;
            if (!Enabled)
            {
                if (_opened.Count > 0) CloseOpened();
                return;
            }
            var view = SceneView.lastActiveSceneView;
            if (view == null || view.camera == null) return;
            Step(view.camera.transform.position);
        }

        private static void Open(string path)
        {
            if (SceneManager.GetSceneByPath(path).isLoaded || AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) return;
            EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            _opened.Add(path);
            Save();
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
            Save();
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
            Save();
        }

        private static void Save() => SessionState.SetString(OpenedKey, string.Join("\n", _opened));

        #endregion
    }
}
