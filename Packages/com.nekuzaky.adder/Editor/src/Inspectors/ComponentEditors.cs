using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder.Editor
{
    /// <summary>Scene Set Loader: the set's live state in Play Mode and fixes for a loader that cannot work.</summary>
    [CustomEditor(typeof(SceneSetLoader))]
    [CanEditMultipleObjects]
    internal sealed class SceneSetLoaderEditor : UnityEditor.Editor
    {
        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var loader = (SceneSetLoader)target;
            var root = InspectorKit.Begin(this, "SceneSetLoader", "Scene Set Loader", "Loads a Scene Set on start, on enable, when the player walks into a trigger, or from a button.", AdderLinks.Components);
            root.Add(InspectorKit.Status(() => Status(loader)));
            root.Add(InspectorKit.Problems(() => Key(loader), container => BuildProblems(loader, container)));
            return root;
        }

        #endregion


        #region Tools and Utilities

        private static (string, string, string) Status(SceneSetLoader loader)
        {
            if (!Application.isPlaying || loader.m_sceneSet == null) return (null, null, null);
            var operation = loader.Operation;
            if (operation != null && !operation.IsDone) return (Glyphs.Loading, $"Loading {operation.Progress:P0}", "busy");
            return Adder.IsLoaded(loader.m_sceneSet)
                ? (Glyphs.Loaded, $"{loader.m_sceneSet.name} is loaded", "live")
                : (Glyphs.Unloaded, $"{loader.m_sceneSet.name} is not loaded", "idle");
        }

        private static string Key(SceneSetLoader loader) =>
            $"{loader.m_sceneSet != null}{loader.m_timing}{HasTrigger(loader)}{loader.m_mode}{loader.m_sceneSet?.m_persistent}";

        private static void BuildProblems(SceneSetLoader loader, VisualElement container)
        {
            if (loader.m_sceneSet == null) container.Add(Ui.Problem("Assign a Scene Set: this loader has nothing to load."));
            if (loader.m_timing == SceneSetLoader.Timing.OnTriggerEnter && !HasTrigger(loader))
                container.Add(Ui.Problem("On Trigger Enter needs a collider set as trigger on this object.", "Add Trigger", () => AddTrigger(loader)));
            if (loader.m_mode == SceneSetLoader.Mode.Replace && loader.m_sceneSet != null && loader.m_sceneSet.m_persistent)
                container.Add(Ui.Problem("Replace keeps persistent sets: this set is persistent, so Replace only removes the others.", tone: "info"));
        }

        private static bool HasTrigger(SceneSetLoader loader)
        {
            foreach (var collider in loader.GetComponents<Collider>())
            {
                if (collider.isTrigger) return true;
            }
            return false;
        }

        private static void AddTrigger(SceneSetLoader loader)
        {
            var collider = Undo.AddComponent<BoxCollider>(loader.gameObject);
            collider.isTrigger = true;
        }

        #endregion
    }

    /// <summary>Streaming Source: how many zones it keeps loaded in Play Mode.</summary>
    [CustomEditor(typeof(StreamingSource))]
    [CanEditMultipleObjects]
    internal sealed class StreamingSourceEditor : UnityEditor.Editor
    {
        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var root = InspectorKit.Begin(this, "StreamingSource", "Streaming Source", "What the world streams around: put it on the player or the camera. Several sources work (split screen).", AdderLinks.Streaming);
            root.Add(InspectorKit.Status(Status));
            return root;
        }

        #endregion


        #region Tools and Utilities

        private static (string, string, string) Status()
        {
            if (!Application.isPlaying) return (null, null, null);
            var inRange = 0;
            foreach (var zone in StreamingSystem.Zones) inRange += zone.IsInRange ? 1 : 0;
            return (Glyphs.Streaming, $"{inRange} of {StreamingSystem.ZoneCount} zones in range, {StreamingSystem.SourceCount} source(s)", inRange > 0 ? "live" : "idle");
        }

        #endregion
    }

    /// <summary>Loading Progress: what to connect, and the live progress in Play Mode.</summary>
    [CustomEditor(typeof(LoadingProgress))]
    [CanEditMultipleObjects]
    internal sealed class LoadingProgressEditor : UnityEditor.Editor
    {
        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var root = InspectorKit.Begin(this, "LoadingProgress", "Loading Progress", "Shows a loading screen while Adder works: connect On Started, On Progress (0 to 1) and On Finished to your UI.", AdderLinks.Components);
            root.Add(InspectorKit.Status(Status));
            return root;
        }

        #endregion


        #region Tools and Utilities

        private static (string, string, string) Status()
        {
            if (!Application.isPlaying) return (null, null, null);
            return Adder.IsBusy ? (Glyphs.Loading, $"Busy, {Adder.Progress:P0}", "busy") : (Glyphs.Ok, "Idle", "idle");
        }

        #endregion
    }
}
