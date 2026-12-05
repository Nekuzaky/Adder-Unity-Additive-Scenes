using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Editor
{
    [CustomEditor(typeof(SceneSetLoader))]
    [CanEditMultipleObjects]
    internal sealed class SceneSetLoaderEditor : UnityEditor.Editor
    {
        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var loader = (SceneSetLoader)target;
            var loaders = System.Array.ConvertAll(targets, item => (SceneSetLoader)item);
            var root = InspectorKit.Begin(this, "SceneSetLoader", "Scene Set Loader", "Loads a Scene Set on start, on enable, when the player walks into a trigger, or from a button.", StackrLinks.Components);
            InspectorKit.SetActions(root, nameof(SceneSetLoader.m_sceneSet), () => loader.m_sceneSet);
            InspectorKit.ShowWhen(root, nameof(SceneSetLoader.m_triggerTag), () => ShowsTriggerTag(loaders));
            root.Add(InspectorKit.Status(() => Status(loader)));
            root.Add(InspectorKit.Problems(() => Key(loader) + System.Array.Exists(loaders, NeedsTrigger), container => BuildProblems(loader, loaders, container)));
            return root;
        }

        #endregion


        #region Main API

        internal static void AddTriggers(SceneSetLoader[] loaders)
        {
            foreach (var loader in loaders)
            {
                if (!NeedsTrigger(loader)) continue;
                var collider = Undo.AddComponent<BoxCollider>(loader.gameObject);
                collider.isTrigger = true;
            }
        }

        internal static bool ShowsTriggerTag(SceneSetLoader[] loaders) =>
            System.Array.Exists(loaders, loader => loader != null && loader.m_timing == SceneSetLoader.Timing.OnTriggerEnter);

        #endregion


        #region Tools and Utilities

        private static (string, string, string) Status(SceneSetLoader loader)
        {
            if (!Application.isPlaying || loader.m_sceneSet == null) return (null, null, null);
            var operation = loader.Operation;
            if (operation != null && !operation.IsDone) return (Glyphs.Loading, $"Loading {operation.Progress:P0}", "busy");
            return Stackr.IsLoaded(loader.m_sceneSet)
                ? (Glyphs.Loaded, $"{loader.m_sceneSet.name} is loaded", "live")
                : (Glyphs.Unloaded, $"{loader.m_sceneSet.name} is not loaded", "idle");
        }

        private static string Key(SceneSetLoader loader) =>
            $"{loader.m_sceneSet != null}{loader.m_timing}{HasTrigger(loader)}{loader.m_mode}{loader.m_sceneSet?.m_persistent}";

        private static void BuildProblems(SceneSetLoader loader, SceneSetLoader[] loaders, VisualElement container)
        {
            if (loader.m_sceneSet == null) container.Add(Ui.Problem("Assign a Scene Set: this loader has nothing to load."));
            if (System.Array.Exists(loaders, NeedsTrigger))
                container.Add(Ui.Problem("On Trigger Enter needs a collider set as trigger on this object.", "Add Trigger", () => AddTriggers(loaders)));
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

        private static bool NeedsTrigger(SceneSetLoader loader) =>
            loader != null && loader.m_timing == SceneSetLoader.Timing.OnTriggerEnter && !HasTrigger(loader);

        #endregion
    }

    [CustomEditor(typeof(StreamingSource))]
    [CanEditMultipleObjects]
    internal sealed class StreamingSourceEditor : UnityEditor.Editor
    {
        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var root = InspectorKit.Begin(this, "StreamingSource", "Streaming Source", "What the world streams around: put it on the player or the camera. Several sources work (split screen).", StackrLinks.Streaming);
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

    [CustomEditor(typeof(LoadingProgress))]
    [CanEditMultipleObjects]
    internal sealed class LoadingProgressEditor : UnityEditor.Editor
    {
        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var root = InspectorKit.Begin(this, "LoadingProgress", "Loading Progress", "Shows a loading screen while Stackr works: connect On Started, On Progress (0 to 1) and On Finished to your UI.", StackrLinks.Components);
            root.Add(InspectorKit.Status(Status));
            return root;
        }

        #endregion


        #region Tools and Utilities

        private static (string, string, string) Status()
        {
            if (!Application.isPlaying) return (null, null, null);
            return Stackr.IsBusy ? (Glyphs.Loading, $"Busy, {Stackr.Progress:P0}", "busy") : (Glyphs.Ok, "Idle", "idle");
        }

        #endregion
    }

    [CustomEditor(typeof(LoadingScreen))]
    internal sealed class LoadingScreenEditor : UnityEditor.Editor
    {
        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var screen = (LoadingScreen)target;
            var root = InspectorKit.Begin(this, "LoadingScreen", "Loading Screen", "A ready-made loading screen. It shows for requests given to LoadingScreen.Track, Scene Set Loaders with Show Loading Screen, and transitions.", StackrLinks.Components);
            InspectorKit.ShowWhen(root, nameof(LoadingScreen.m_continueText), () => screen.m_waitForInput);
            root.Add(InspectorKit.Status(() => Status(screen)));
            root.Add(InspectorKit.Problems(() => $"{screen.m_panelSettings != null}{screen.transform.parent == null}{WaitsOnEveryLoad(screen)}", container =>
            {
                if (WaitsOnEveryLoad(screen))
                    container.Add(Ui.Problem("Wait For Input with Every Load: streaming loads show the screen too, and each one waits for a key before it hides.", tone: "info"));
                if (screen.m_panelSettings == null && StackrProjectSettings.Instance?.m_panelSettings == null)
                    container.Add(Ui.Problem("No Panel Settings: the screen has nothing to draw on.", "Use Stackr's", () =>
                    {
                        Undo.RecordObject(screen, "Assign Panel Settings");
                        screen.m_panelSettings = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>("Packages/com.nekuzaky.stackr/Runtime/UI/StackrPanelSettings.asset");
                    }));
                if (screen.m_dontDestroyOnLoad && screen.transform.parent != null)
                    container.Add(Ui.Problem("Dont Destroy On Load only works on a root object: move the screen to the root of its scene.", tone: "info"));
            }));
            return root;
        }

        #endregion


        #region Tools and Utilities

        internal static bool WaitsOnEveryLoad(LoadingScreen screen) =>
            screen != null && screen.m_waitForInput && screen.m_trigger == LoadingScreen.Trigger.EveryLoad;

        private static (string, string, string) Status(LoadingScreen screen)
        {
            if (!Application.isPlaying) return (null, null, null);
            if (screen.IsWaitingForInput) return (Glyphs.Ok, "Loaded, waiting for a key", "live");
            return screen.IsVisible ? (Glyphs.Loading, $"Visible, {screen.Progress:P0}", "busy") : (Glyphs.Ok, "Hidden", "idle");
        }

        #endregion
    }

    [CustomEditor(typeof(StackrDebugOverlay))]
    internal sealed class StackrDebugOverlayEditor : UnityEditor.Editor
    {
        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var overlay = (StackrDebugOverlay)target;
            var root = InspectorKit.Begin(this, "StackrDebugOverlay", "Stackr Debug Overlay", "What Stackr is doing, over the game: scenes and their states, streaming zones, counters and memory. For development builds and consoles.", StackrLinks.Components);
            root.Add(InspectorKit.Status(() => !Application.isPlaying ? (null, null, null) : overlay.Visible ? (Glyphs.Debug, $"Visible, {overlay.m_toggleKey} hides it", "live") : (Glyphs.Debug, $"Hidden, {overlay.m_toggleKey} shows it", "idle")));
            root.Add(InspectorKit.Problems(() => $"{overlay.m_panelSettings != null}{overlay.transform.parent == null}", container =>
            {
                if (overlay.m_panelSettings == null && StackrProjectSettings.Instance?.m_panelSettings == null)
                    container.Add(Ui.Problem("No Panel Settings: the overlay has nothing to draw on.", "Use Stackr's", () =>
                    {
                        Undo.RecordObject(overlay, "Assign Panel Settings");
                        overlay.m_panelSettings = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>("Packages/com.nekuzaky.stackr/Runtime/UI/StackrPanelSettings.asset");
                    }));
                if (overlay.m_dontDestroyOnLoad && overlay.transform.parent != null)
                    container.Add(Ui.Problem("Dont Destroy On Load only works on a root object: move the overlay to the root of its scene.", tone: "info"));
            }));
            return root;
        }

        #endregion
    }

    [CustomEditor(typeof(SceneEvents))]
    internal sealed class SceneEventsEditor : UnityEditor.Editor
    {
        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var events = (SceneEvents)target;
            var root = InspectorKit.Begin(this, "SceneEvents", "Scene Events", "Unity Events for this scene: when a set that contains it finished loading, and right before it unloads.", StackrLinks.Components);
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

    [CustomEditor(typeof(SceneObjectId))]
    internal sealed class SceneObjectIdEditor : UnityEditor.Editor
    {
        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var sceneObject = (SceneObjectId)target;
            var root = Ui.Box("ad-inspector");
            Glyphs.Style(root);
            root.Add(InspectorKit.Card("SceneObjectId", "Scene Object Id", "Lets objects in other scenes reference this one with a Cross Scene Reference. Added for you when you assign it to one.", StackrLinks.References));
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

    [CustomEditor(typeof(StackrTransition))]
    internal sealed class StackrTransitionEditor : UnityEditor.Editor
    {
        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var transition = (StackrTransition)target;
            var root = InspectorKit.Begin(this, "StackrTransition", "Transition", "Covers the screen (fade, wipe or circle), changes the scenes (with the Loading Screen if asked), uncovers it. Use it in Scene Set Loaders or Stackr.SwitchTo(set, transition).", StackrLinks.Transitions);
            InspectorKit.ShowWhen(root, nameof(StackrTransition.m_direction), () => transition.m_style == StackrTransition.Style.Wipe);
            var summary = Ui.Help(string.Empty);
            root.Add(summary);
            summary.schedule.Execute(() => summary.text = Describe(transition)).Every(300);
            summary.text = Describe(transition);
            return root;
        }

        #endregion


        #region Tools and Utilities

        internal static string Describe(StackrTransition transition)
        {
            var (cover, uncover) = transition.m_style switch
            {
                StackrTransition.Style.Wipe => ($"Wipe {transition.m_direction.ToString().ToLowerInvariant()}", "wipe away"),
                StackrTransition.Style.Circle => ("Circle closes", "open again"),
                _ => ("Fade out", "fade in"),
            };
            var image = transition.m_image != null ? $" with {transition.m_image.name} in the middle" : string.Empty;
            var content = transition.m_content != null ? $", showing {transition.m_content.name}" : string.Empty;
            var during = transition.m_showLoadingScreen ? "show the Loading Screen" : "stay covered";
            var paused = transition.m_pauseTime ? " (game paused)" : string.Empty;
            return System.FormattableString.Invariant($"{cover} in {transition.m_fadeOutDuration:0.##} s{image}{content}, {during} at least {transition.m_minimumDuration:0.##} s while the scenes change{paused}, {uncover} in {transition.m_fadeInDuration:0.##} s.");
        }

        #endregion
    }
}
