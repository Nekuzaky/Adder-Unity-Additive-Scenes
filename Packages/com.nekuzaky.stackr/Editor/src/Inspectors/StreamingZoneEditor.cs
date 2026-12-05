using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Editor
{
    [CustomEditor(typeof(StreamingZone))]
    [CanEditMultipleObjects]
    internal sealed class StreamingZoneEditor : UnityEditor.Editor
    {
        #region Private and Protected

        private static readonly string[] _distances =
        {
            nameof(StreamingZone.m_loadDistance),
            nameof(StreamingZone.m_unloadDistance),
            nameof(StreamingZone.m_minimumLoadedTime),
            nameof(StreamingZone.m_proxyDistance),
        };

        private readonly BoxBoundsHandle _handle = new();

        #endregion


        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var zone = (StreamingZone)target;
            var root = InspectorKit.Begin(this, "StreamingZone", "Streaming Zone", "Loads its Scene Set while a Streaming Source is near the box, unloads it farther away. Drag the box handles in the Scene view.", StackrLinks.Streaming);
            InspectorKit.SetActions(root, nameof(StreamingZone.m_sceneSet), () => zone.m_sceneSet);
            BindLayer(root);
            root.Add(InspectorKit.Status(() => Status(zone)));
            root.Add(InspectorKit.Problems(() => Key(zone), container => BuildProblems(zone, container)));

            var fit = Ui.TextButton(Glyphs.Zone, "Fit To Set", FitSelected);
            fit.tooltip = "Resize each selected box to the renderers of its set's scenes. Closed scenes are opened for the measure, then closed again.";
            fit.style.marginTop = 6f;
            fit.SetEnabled(CanFitAny());
            fit.schedule.Execute(() => fit.SetEnabled(CanFitAny())).Every(500);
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

        internal static bool Fit(StreamingZone zone)
        {
            if (zone == null || zone.m_sceneSet == null || Application.isPlaying) return false;
            var toLocal = zone.transform.worldToLocalMatrix;
            var bounds = new Bounds();
            var found = false;
            var opened = new List<Scene>();
            foreach (var path in SceneSetTools.ScenePaths(zone.m_sceneSet))
            {
                var scene = SceneManager.GetSceneByPath(path);
                if (!scene.isLoaded)
                {
                    if (!SceneSetTools.SceneExists(path)) continue;
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    opened.Add(scene);
                }
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var renderer in root.GetComponentsInChildren<Renderer>()) Encapsulate(ref bounds, ref found, toLocal, renderer.bounds);
                }
            }
            foreach (var scene in opened) EditorSceneManager.CloseScene(scene, removeScene: true);
            if (!found) return false;

            Undo.RecordObject(zone, "Fit Streaming Zone");
            zone.m_center = bounds.center;
            zone.m_size = bounds.size;
            return true;
        }

        private static void Encapsulate(ref Bounds local, ref bool found, Matrix4x4 toLocal, Bounds world)
        {
            for (var i = 0; i < 8; i++)
            {
                var direction = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);
                var corner = toLocal.MultiplyPoint3x4(world.center + Vector3.Scale(world.extents, direction));
                if (!found) local = new Bounds(corner, Vector3.zero);
                else local.Encapsulate(corner);
                found = true;
            }
        }

        private static bool CanFit(StreamingZone zone) =>
            !Application.isPlaying && zone != null && zone.m_sceneSet != null && SceneSetTools.ScenePaths(zone.m_sceneSet).Exists(SceneSetTools.SceneExists);

        private void BindLayer(VisualElement root)
        {
            var fields = _distances.Select(name => InspectorKit.Field(root, name)).Where(field => field != null).ToList();
            if (fields.Count == 0) return;
            var note = Ui.Help("Distances from the layer: edit the Streaming Layer asset to change them.");
            var layer = InspectorKit.Field(root, nameof(StreamingZone.m_layer));
            var anchor = layer ?? fields[fields.Count - 1];
            anchor.parent.Insert(anchor.parent.IndexOf(anchor) + 1, note);

            void Update()
            {
                var fromLayer = targets.Any(item => item is StreamingZone target && target.m_layer != null);
                foreach (var field in fields) field.SetEnabled(!fromLayer);
                Ui.Show(note, fromLayer);
            }

            Update();
            root.schedule.Execute(Update).Every(250);
        }

        private bool CanFitAny()
        {
            foreach (var item in targets)
            {
                if (CanFit(item as StreamingZone)) return true;
            }
            return false;
        }

        private void FitSelected()
        {
            foreach (var item in targets)
            {
                var zone = item as StreamingZone;
                if (CanFit(zone)) Fit(zone);
            }
        }

        #endregion
    }
}
