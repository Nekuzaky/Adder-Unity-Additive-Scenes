using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Stackr.Editor
{
    [InitializeOnLoad]
    internal static class HierarchyLabels
    {
        #region Public

        public const string PreferenceKey = "Stackr.ShowSetsInHierarchy";

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(PreferenceKey, true);
            set
            {
                EditorPrefs.SetBool(PreferenceKey, value);
                EditorApplication.RepaintHierarchyWindow();
            }
        }

        #endregion


        #region Private and Protected

        private static Dictionary<string, string> _labels;
        private static GUIStyle _style;

        #endregion


        #region Unity API

        static HierarchyLabels()
        {
            EditorApplication.hierarchyWindowItemOnGUI += OnItem;
            EditorApplication.projectChanged += Invalidate;
            ObjectChangeEvents.changesPublished += OnChanges;
        }

        #endregion


        #region Main API

        public static void Invalidate() => _labels = null;

        public static string LabelFor(string scenePath)
        {
            if (string.IsNullOrEmpty(scenePath)) return null;
            _labels ??= Build();
            return _labels.TryGetValue(scenePath, out var label) ? label : null;
        }

        #endregion


        #region Tools and Utilities

        private static void OnChanges(ref ObjectChangeEventStream stream)
        {
            for (var i = 0; i < stream.length; i++)
            {
                if (stream.GetEventType(i) != ObjectChangeKind.ChangeAssetObjectProperties) continue;
                stream.GetChangeAssetObjectPropertiesEvent(i, out var change);
                if (AssetDatabase.GetMainAssetTypeAtPath(AssetDatabase.GUIDToAssetPath(change.guid)) == typeof(SceneSet)) Invalidate();
            }
        }

        private static void OnItem(int id, Rect rect)
        {
            if (!Enabled || Event.current.type != EventType.Repaint) return;

            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.handle != id) continue;
                var label = LabelFor(scene.path);
                if (label == null) return;
                if (Application.isPlaying)
                {
                    var state = Stackr.GetState(scene.path);
                    if (state != SceneState.Unloaded) label = $"{label}  ({state})";
                }
                Draw(rect, label);
                return;
            }
        }

        private static void Draw(Rect rect, string label)
        {
            _style ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight, normal = { textColor = new Color(0.36f, 0.75f, 0.52f) } };
            var content = new GUIContent(label);
            var width = Mathf.Min(_style.CalcSize(content).x, rect.width * 0.5f);
            GUI.Label(new Rect(rect.xMax - width - 4f, rect.y, width, rect.height), content, _style);
        }

        private static Dictionary<string, string> Build()
        {
            var labels = new Dictionary<string, string>();
            foreach (var (path, sets) in SceneSetTools.UsageMap(SceneSetTools.FindAll()))
            {
                var names = new List<string>(sets.Count);
                foreach (var set in sets) names.Add(set.name);
                names.Sort(string.CompareOrdinal);
                labels[path] = string.Join(", ", names);
            }
            return labels;
        }

        #endregion
    }
}
