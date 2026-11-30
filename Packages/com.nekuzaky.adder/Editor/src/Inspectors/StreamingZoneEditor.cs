using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder.Editor
{
    /// <summary>
    /// Streaming Zone inspector: a box handle in the Scene view, the distance to the closest source in Play Mode,
    /// a button that fits the box to the set's renderers, and warnings for a zone that can never load.
    /// </summary>
    [CustomEditor(typeof(StreamingZone))]
    [CanEditMultipleObjects]
    internal sealed class StreamingZoneEditor : UnityEditor.Editor
    {
        #region Private and Protected

        private readonly BoxBoundsHandle _handle = new();

        #endregion


        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var zone = (StreamingZone)target;
            var root = InspectorKit.Begin(this, "StreamingZone", "Streaming Zone", "Loads its Scene Set while a Streaming Source is near the box, unloads it farther away. Drag the box handles in the Scene view.", AdderLinks.Streaming);
            root.Add(InspectorKit.Status(() => Status(zone)));
            root.Add(InspectorKit.Problems(() => Key(zone), container => BuildProblems(zone, container)));

            var fit = Ui.TextButton(Glyphs.Zone, "Fit To Open Set", () => FitToSet(zone));
            fit.tooltip = "Resize the box to the renderers of the set's scenes, which must be open in the editor.";
            fit.style.marginTop = 6f;
            fit.schedule.Execute(() => fit.SetEnabled(!Application.isPlaying && zone.m_sceneSet != null && SceneSetTools.IsOpen(zone.m_sceneSet))).Every(500);
            root.Add(fit);
            return root;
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

        private static (string, string, string) Status(StreamingZone zone)
        {
            if (!Application.isPlaying || zone.m_sceneSet == null) return (null, null, null);
            var distance = StreamingSystem.DistanceToClosestSource(zone);
            var where = float.IsInfinity(distance) ? "no source" : $"closest source {distance:0.0} m away";
            if (zone.IsInRange) return (Glyphs.Loaded, $"In range, {where}", "live");
            if (zone.HoldsProxy) return (Glyphs.Proxy, $"Showing its proxy, {where}", "live");
            return (Glyphs.Unloaded, $"Out of range, {where}", "idle");
        }

        private static string Key(StreamingZone zone) => $"{zone.m_sceneSet != null}{Application.isPlaying && StreamingSystem.SourceCount == 0}{zone.m_size.x * zone.m_size.y * zone.m_size.z <= 0f}";

        private static void BuildProblems(StreamingZone zone, VisualElement container)
        {
            if (zone.m_sceneSet == null) container.Add(Ui.Problem("Assign a Scene Set: this zone has nothing to load."));
            if (zone.m_size.x * zone.m_size.y * zone.m_size.z <= 0f) container.Add(Ui.Problem("The box is flat: give it a size on every axis."));
            if (Application.isPlaying && StreamingSystem.SourceCount == 0)
                container.Add(Ui.Problem("No Streaming Source is enabled, so zones keep their state. Add a Streaming Source to the player or the camera."));
        }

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
