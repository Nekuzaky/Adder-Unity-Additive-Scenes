using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Nekuzaky.Strata.Editor
{
    /// <summary>
    /// Streaming Zone inspector: a box handle in the Scene view, a button that fits the box to the set's
    /// renderers, and warnings for a zone that can never load.
    /// </summary>
    [CustomEditor(typeof(StreamingZone))]
    [CanEditMultipleObjects]
    internal sealed class StreamingZoneEditor : UnityEditor.Editor
    {
        #region Private and Protected

        private readonly BoxBoundsHandle _handle = new();

        #endregion


        #region Unity API

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var zone = (StreamingZone)target;

            if (zone.m_sceneSet == null) EditorGUILayout.HelpBox("Assign a Scene Set: this zone has nothing to load.", MessageType.Warning);
            if (Application.isPlaying && StreamingSystem.SourceCount == 0)
                EditorGUILayout.HelpBox("No Streaming Source is enabled, so zones keep their state. Add a Streaming Source to the player or the camera.", MessageType.Warning);
            if (Application.isPlaying) EditorGUILayout.LabelField("In range", zone.IsInRange ? "Yes (set held)" : "No");

            using (new EditorGUI.DisabledScope(zone.m_sceneSet == null || !SceneSetTools.IsOpen(zone.m_sceneSet) || Application.isPlaying))
            {
                if (GUILayout.Button(new GUIContent("Fit To Open Set", "Resize the box to the renderers of the set's scenes, which must be open in the editor.")))
                    FitToSet(zone);
            }
        }

        private void OnSceneGUI()
        {
            var zone = (StreamingZone)target;
            using (new Handles.DrawingScope(new Color(0.25f, 0.8f, 1f), zone.transform.localToWorldMatrix))
            {
                _handle.center = zone.m_center;
                _handle.size = zone.m_size;
                EditorGUI.BeginChangeCheck();
                _handle.DrawHandle();
                if (!EditorGUI.EndChangeCheck()) return;

                Undo.RecordObject(zone, "Resize Streaming Zone");
                zone.m_center = _handle.center;
                zone.m_size = _handle.size;
            }
        }

        #endregion


        #region Tools and Utilities

        private static void FitToSet(StreamingZone zone)
        {
            var bounds = new Bounds();
            var found = false;
            foreach (var reference in zone.m_sceneSet.m_scenes)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(reference?.Path ?? string.Empty);
                if (!scene.isLoaded) continue;
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var renderer in root.GetComponentsInChildren<Renderer>())
                    {
                        if (!found) bounds = renderer.bounds;
                        else bounds.Encapsulate(renderer.bounds);
                        found = true;
                    }
                }
            }
            if (!found) return;

            Undo.RecordObject(zone, "Fit Streaming Zone");
            var t = zone.transform;
            zone.m_center = t.InverseTransformPoint(bounds.center);
            var scale = t.lossyScale;
            zone.m_size = new Vector3(bounds.size.x / Mathf.Max(0.0001f, Mathf.Abs(scale.x)), bounds.size.y / Mathf.Max(0.0001f, Mathf.Abs(scale.y)), bounds.size.z / Mathf.Max(0.0001f, Mathf.Abs(scale.z)));
        }

        #endregion
    }
}
