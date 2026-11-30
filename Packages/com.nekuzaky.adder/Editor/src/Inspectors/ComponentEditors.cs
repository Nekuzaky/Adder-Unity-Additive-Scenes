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
            return (Glyphs.Streaming, $"{inRange} of {StreamingSystem.ZoneCount} zones in range, {Ui.Count(StreamingSystem.SourceCount, "source")}", inRange > 0 ? "live" : "idle");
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

    /// <summary>Loading Screen: the live state in Play Mode, and a warning without a panel to draw on.</summary>
    [CustomEditor(typeof(LoadingScreen))]
    internal sealed class LoadingScreenEditor : UnityEditor.Editor
    {
        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var screen = (LoadingScreen)target;
            var root = InspectorKit.Begin(this, "LoadingScreen", "Loading Screen", "A ready-made loading screen. It shows for requests given to LoadingScreen.Track, Scene Set Loaders with Show Loading Screen, and transitions.", AdderLinks.Components);
            root.Add(InspectorKit.Status(() => !Application.isPlaying ? (null, null, null) : screen.IsVisible ? (Glyphs.Loading, $"Visible, {screen.Progress:P0}", "busy") : (Glyphs.Ok, "Hidden", "idle")));
            root.Add(InspectorKit.Problems(() => $"{screen.m_panelSettings != null}{screen.transform.parent == null}", container =>
            {
                if (screen.m_panelSettings == null && AdderProjectSettings.Instance?.m_panelSettings == null)
                    container.Add(Ui.Problem("No Panel Settings: the screen has nothing to draw on.", "Use Adder's", () =>
                    {
                        Undo.RecordObject(screen, "Assign Panel Settings");
                        screen.m_panelSettings = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>("Packages/com.nekuzaky.adder/Runtime/UI/AdderPanelSettings.asset");
                    }));
                if (screen.m_dontDestroyOnLoad && screen.transform.parent != null)
                    container.Add(Ui.Problem("Dont Destroy On Load only works on a root object: move the screen to the root of its scene.", tone: "info"));
            }));
            return root;
        }

        #endregion
    }

    /// <summary>Debug Overlay: visible or not, and the panel it draws on.</summary>
    [CustomEditor(typeof(AdderDebugOverlay))]
    internal sealed class AdderDebugOverlayEditor : UnityEditor.Editor
    {
        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var overlay = (AdderDebugOverlay)target;
            var root = InspectorKit.Begin(this, "AdderDebugOverlay", "Adder Debug Overlay", "What Adder is doing, over the game: scenes and their states, streaming zones, counters and memory. For development builds and consoles.", AdderLinks.Components);
            root.Add(InspectorKit.Status(() => !Application.isPlaying ? (null, null, null) : overlay.Visible ? (Glyphs.Debug, $"Visible, {overlay.m_toggleKey} hides it", "live") : (Glyphs.Debug, $"Hidden, {overlay.m_toggleKey} shows it", "idle")));
            root.Add(InspectorKit.Problems(() => $"{overlay.m_panelSettings != null}{overlay.transform.parent == null}", container =>
            {
                if (overlay.m_panelSettings == null && AdderProjectSettings.Instance?.m_panelSettings == null)
                    container.Add(Ui.Problem("No Panel Settings: the overlay has nothing to draw on.", "Use Adder's", () =>
                    {
                        Undo.RecordObject(overlay, "Assign Panel Settings");
                        overlay.m_panelSettings = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>("Packages/com.nekuzaky.adder/Runtime/UI/AdderPanelSettings.asset");
                    }));
                if (overlay.m_dontDestroyOnLoad && overlay.transform.parent != null)
                    container.Add(Ui.Problem("Dont Destroy On Load only works on a root object: move the overlay to the root of its scene.", tone: "info"));
            }));
            return root;
        }

        #endregion
    }

    /// <summary>Scene Events: which sets contain this scene.</summary>
    [CustomEditor(typeof(SceneEvents))]
    internal sealed class SceneEventsEditor : UnityEditor.Editor
    {
        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var events = (SceneEvents)target;
            var root = InspectorKit.Begin(this, "SceneEvents", "Scene Events", "Unity Events for this scene: when a set that contains it finished loading, and right before it unloads.", AdderLinks.Components);
            var path = events.gameObject.scene.path;
            var sets = SceneSetTools.FindAll().FindAll(set =>
            {
                var scenes = new System.Collections.Generic.List<string>();
                set.CollectScenes(scenes);
                return scenes.Contains(path);
            });
            root.Add(sets.Count == 0
                ? Ui.Problem("No Scene Set contains this scene yet: On Set Loaded will not be called.", tone: "info")
                : Ui.Help("Sets that contain this scene: " + string.Join(", ", sets.ConvertAll(set => set.name))));
            return root;
        }

        #endregion
    }

    /// <summary>Scene Object Id: the id, with a copy button and a warning about changing it.</summary>
    [CustomEditor(typeof(SceneObjectId))]
    internal sealed class SceneObjectIdEditor : UnityEditor.Editor
    {
        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var sceneObject = (SceneObjectId)target;
            var root = Ui.Box("ad-inspector");
            Glyphs.Style(root);
            root.Add(InspectorKit.Card("SceneObjectId", "Scene Object Id", "Lets objects in other scenes reference this one with a Cross Scene Reference. Added for you when you assign it to one.", AdderLinks.References));
            var row = Ui.Box("ad-field-row");
            var id = new TextField("Id") { value = sceneObject.Id, isReadOnly = true };
            id.AddToClassList(BaseField<string>.alignedFieldUssClassName);
            id.style.flexGrow = 1f;
            row.Add(id);
            row.Add(Ui.IconButton(Glyphs.Reference, "Copy the id", () => EditorGUIUtility.systemCopyBuffer = sceneObject.Id, "ad-button--small"));
            root.Add(row);
            root.Add(Ui.Help("Removing this component or changing its id breaks the cross-scene references to this object."));
            return root;
        }

        #endregion
    }

    /// <summary>Transition asset: what it does, in words.</summary>
    [CustomEditor(typeof(AdderTransition))]
    internal sealed class AdderTransitionEditor : UnityEditor.Editor
    {
        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var transition = (AdderTransition)target;
            var root = InspectorKit.Begin(this, "AdderTransition", "Transition", "Fades out, changes the scenes (with the Loading Screen if asked), fades back in. Use it in Scene Set Loaders or Adder.SwitchTo(set, transition).", AdderLinks.Transitions);
            var summary = Ui.Help(string.Empty);
            root.Add(summary);
            summary.schedule.Execute(() => summary.text = Describe(transition)).Every(300);
            summary.text = Describe(transition);
            return root;
        }

        #endregion


        #region Tools and Utilities

        private static string Describe(AdderTransition transition) =>
            $"Fade out in {transition.m_fadeOutDuration:0.##} s, {(transition.m_showLoadingScreen ? "show the Loading Screen" : "stay covered")} at least {transition.m_minimumDuration:0.##} s while the scenes change{(transition.m_pauseTime ? " (game paused)" : string.Empty)}, fade in in {transition.m_fadeInDuration:0.##} s.";

        #endregion
    }
}
