using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Editor
{
    internal sealed class SceneSetPanel
    {
        #region Public

        public VisualElement Root { get; }

        #endregion


        #region Private and Protected

        private readonly SceneSet _set;
        private readonly SerializedObject _serialized;
        private readonly VisualElement _activeRow;
        private readonly VisualElement _checks;
        private readonly VisualElement _usage;
        private readonly VisualElement _actions;
        private string[] _sceneKeys;
        private int _activeIndex;
        private string _signature;

        #endregion


        #region Main API

        public SceneSetPanel(SerializedObject serialized, bool withActions)
        {
            _serialized = serialized;
            _set = (SceneSet)serialized.targetObject;
            Root = new VisualElement();
            RememberScenes();

            Root.Add(Ui.GroupTitle(Glyphs.Scene, "Scenes"));
            var scenes = List(nameof(SceneSet.m_scenes));
            scenes.tooltip = "Drop scene assets here to add them to the set.";
            SceneDrop.Register(scenes, DropScenes);
            Root.Add(scenes);

            Root.Add(Ui.GroupTitle(Glyphs.Active, "Behaviour"));
            _activeRow = new VisualElement();
            Root.Add(_activeRow);
            Root.Add(new Toggle("Persistent") { bindingPath = nameof(SceneSet.m_persistent), tooltip = "Kept by SwitchTo and UnloadAll." });
            Root.Add(new EnumField("Priority") { bindingPath = nameof(SceneSet.m_priority) });

            Root.Add(Ui.GroupTitle(Glyphs.Shared, "Includes"));
            Root.Add(Ui.Help("Other sets loaded with this one, before its scenes: a shared terrain, the level's audio. Shared includes load once."));
            Root.Add(List(nameof(SceneSet.m_includes)));
            Root.Bind(serialized);

            Root.Add(Ui.GroupTitle(Glyphs.Ok, "Checks"));
            _checks = new VisualElement();
            Root.Add(_checks);

            _usage = new VisualElement();
            Root.Add(_usage);

            _actions = new VisualElement();
            if (withActions) Root.Add(_actions);

            Refresh(force: true);
            Root.TrackSerializedObjectValue(serialized, _ => Refresh(force: false));
            Root.RegisterCallback<AttachToPanelEvent>(_ => Undo.undoRedoPerformed += RememberScenes);
            Root.RegisterCallback<DetachFromPanelEvent>(_ => Undo.undoRedoPerformed -= RememberScenes);
            Root.schedule.Execute(() => Refresh(force: false)).Every(400);
        }

        public void Refresh(bool force)
        {
            if (_set == null) return;
            FollowActiveScene();
            var signature = Signature();
            if (!force && signature == _signature)
            {
                if (_actions.parent != null) RefreshActions();
                return;
            }
            _signature = signature;
            SceneSetCache.InvalidateStates();
            BuildActiveScene();
            BuildChecks();
            BuildUsage();
            RefreshActions();
        }

        public static string ActionKey(SceneSet set) => Application.isPlaying
            ? $"play{Stackr.IsLoaded(set)}{Stackr.IsPreloaded(set)}"
            : $"edit{SceneSetCache.State(set)}{SceneSetCache.CanClose(set)}";

        internal static int RemapActiveScene(string[] before, int active, string[] after, int current)
        {
            if (active < 0 || active >= before.Length || before[active].Length == 0) return current;
            var best = -1;
            for (var i = 0; i < after.Length; i++)
            {
                if (after[i] == before[active] && (best < 0 || Mathf.Abs(i - active) < Mathf.Abs(best - active))) best = i;
            }
            if (best >= 0) return best;
            return after.Length == before.Length ? current : -1;
        }

        #endregion


        #region Tools and Utilities

        internal static void UpdateFromOpenScenes(SceneSet set)
        {
            if (!SceneSetWorkflow.UpdateFromOpenScenes(set))
                EditorUtility.DisplayDialog("Stackr", "No open saved scene to put in the set (scenes its includes already load are left out). Save the open scenes first.", "OK");
            SceneSetCache.InvalidateStates();
        }

        private void DropScenes(List<string> paths)
        {
            if (SceneSetWorkflow.AppendScenes(_set, paths) == 0) return;
            _serialized.Update();
            Refresh(force: true);
        }

        private void RememberScenes()
        {
            if (_set == null) return;
            _sceneKeys = SceneKeys();
            _activeIndex = _set.m_activeScene;
        }

        private string[] SceneKeys() => (_set.m_scenes ?? System.Array.Empty<SceneReference>())
            .Select(reference => reference == null ? string.Empty : reference.Guid.Length > 0 ? reference.Guid : reference.Path)
            .ToArray();

        private void FollowActiveScene()
        {
            var keys = SceneKeys();
            if (!keys.SequenceEqual(_sceneKeys))
            {
                if (_set.m_activeScene != _activeIndex && _set.m_activeScene != Mathf.Clamp(_activeIndex, -1, Mathf.Max(0, keys.Length - 1)))
                {
                    _sceneKeys = keys;
                    _activeIndex = _set.m_activeScene;
                    return;
                }
                var index = RemapActiveScene(_sceneKeys, _activeIndex, keys, _set.m_activeScene);
                if (index != _set.m_activeScene)
                {
                    _serialized.Update();
                    _serialized.FindProperty(nameof(SceneSet.m_activeScene)).intValue = index;
                    _serialized.ApplyModifiedProperties();
                }
                _sceneKeys = keys;
            }
            _activeIndex = _set.m_activeScene;
        }

        private string Signature()
        {
            var parts = _set.m_scenes.Select(reference => reference?.Path ?? "-").Append("+").Concat(SceneSetTools.ScenePaths(_set));
            var build = string.Join("|", EditorBuildSettings.scenes.Select(scene => scene.enabled ? scene.path : string.Empty));
            return $"{string.Join(",", parts)}#{_set.m_activeScene}#{build.GetHashCode()}#{Application.isPlaying}";
        }

        private static ListView List(string path) => new()
        {
            bindingPath = path,
            reorderable = true,
            reorderMode = ListViewReorderMode.Animated,
            showAddRemoveFooter = true,
            showBorder = true,
            showBoundCollectionSize = false,
            showFoldoutHeader = false,
            virtualizationMethod = CollectionVirtualizationMethod.DynamicHeight,
        };

        private void BuildActiveScene()
        {
            _activeRow.Clear();
            var choices = new List<string> { "(keep the current active scene)" };
            for (var i = 0; i < _set.Count; i++) choices.Add($"{i}. {(_set.m_scenes[i]?.IsValid == true ? _set.m_scenes[i].Name : "(empty)")}");

            var index = Mathf.Clamp(_set.m_activeScene + 1, 0, choices.Count - 1);
            var field = new DropdownField("Active Scene", choices, index)
            {
                tooltip = "The scene made active once the set is loaded: its lighting settings apply and new objects are created in it.",
            };
            field.RegisterValueChangedCallback(_ =>
            {
                _serialized.Update();
                _serialized.FindProperty(nameof(SceneSet.m_activeScene)).intValue = field.index - 1;
                _serialized.ApplyModifiedProperties();
                _activeIndex = _set.m_activeScene;
            });
            _activeRow.Add(field);
        }

        private void BuildChecks()
        {
            _checks.Clear();
            var problems = SceneSetTools.Validate(_set);
            foreach (var problem in problems) _checks.Add(Ui.Problem(problem, tone: "error"));

            var missing = SceneSetTools.MissingFromBuild(_set);
            if (missing.Count > 0)
            {
                var names = string.Join(", ", missing.Select(System.IO.Path.GetFileNameWithoutExtension));
                _checks.Add(Ui.Problem($"Not in the build's scene list: {names}. They load in the editor, not in a player.", "Add To Build", () =>
                {
                    SceneSetTools.AddToBuild(missing);
                    Refresh(force: true);
                }));
            }
            if (problems.Count == 0 && missing.Count == 0) _checks.Add(Ui.Ok("Every scene exists and is in the build."));
        }

        private void BuildUsage()
        {
            _usage.Clear();
            var map = SceneSetTools.UsageMap(SceneSetTools.FindAll());
            var shared = new List<string>();
            var included = _set.CollectSets();
            foreach (var path in SceneSetTools.ScenePaths(_set))
            {
                if (!map.TryGetValue(path, out var users)) continue;
                var others = users.Where(user => !included.Contains(user) && !user.CollectSets().Contains(_set)).Select(user => user.name).ToList();
                if (others.Count > 0) shared.Add($"{System.IO.Path.GetFileNameWithoutExtension(path)} is shared with {string.Join(", ", others)}: switching between them keeps it loaded.");
            }
            if (shared.Count == 0) return;

            _usage.Add(Ui.GroupTitle(Glyphs.Shared, "Shared scenes"));
            foreach (var line in shared) _usage.Add(Ui.Problem(line, tone: "info"));
        }

        private void RefreshActions()
        {
            var playing = Application.isPlaying;
            var key = ActionKey(_set);
            if ((string)_actions.userData == key) return;
            _actions.userData = key;
            _actions.Clear();
            _actions.Add(Ui.GroupTitle(playing ? Glyphs.Live : Glyphs.Open, playing ? "Play Mode" : "Edit Mode"));
            _actions.Add(ActionRow(_set));
        }

        public static VisualElement ActionRow(SceneSet set) => ActionRow(set, compact: false);

        public static VisualElement ActionRow(SceneSet set, bool compact)
        {
            var row = Ui.Box("ad-button-row");
            if (compact)
            {
                if (Application.isPlaying)
                {
                    row.Add(Ui.TextButton(Glyphs.Load, "Load", () => Stackr.Load(set)));
                    var release = Ui.TextButton(Glyphs.Unload, "Unload", () => Stackr.Unload(set));
                    release.SetEnabled(Stackr.IsLoaded(set));
                    row.Add(release);
                }
                else
                {
                    row.Add(Ui.TextButton(Glyphs.Open, "Open", () => SceneSetTools.Open(set, additive: false)));
                    row.Add(Ui.TextButton(Glyphs.Add, "Add", () => SceneSetTools.Open(set, additive: true)));
                }
                row.Add(Ui.TextButton(Glyphs.Logo, "Show in Studio", () => StudioWindow.Open(set)));
                return row;
            }
            if (Application.isPlaying)
            {
                row.Add(Ui.TextButton(Glyphs.Load, "Load", () => Stackr.Load(set), "ad-button--primary"));
                row.Add(Ui.TextButton(Glyphs.Switch, "Switch To", () => Stackr.SwitchTo(set)));
                row.Add(Ui.TextButton(Glyphs.Transition, "Fade To", () => Stackr.SwitchTo(set, transition: null)));
                if (Stackr.IsPreloaded(set)) row.Add(Ui.TextButton(Glyphs.Ok, "Activate", () => Stackr.Activate(set)));
                else if (!Stackr.IsLoaded(set)) row.Add(Ui.TextButton(Glyphs.Preload, "Preload", () => Stackr.Preload(set)));
                var unload = Ui.TextButton(Glyphs.Unload, "Unload", () => Stackr.Unload(set));
                unload.SetEnabled(Stackr.IsLoaded(set));
                row.Add(unload);
                return row;
            }
            row.Add(Ui.TextButton(Glyphs.Open, "Open", () => SceneSetTools.Open(set, additive: false), "ad-button--primary"));
            row.Add(Ui.TextButton(Glyphs.Add, "Open Additive", () => SceneSetTools.Open(set, additive: true)));
            var close = Ui.TextButton(Glyphs.Close, "Close", () => SceneSetTools.Close(set));
            close.SetEnabled(SceneSetCache.CanClose(set));
            row.Add(close);
            var update = Ui.TextButton(Glyphs.Refresh, "Update From Open Scenes", () => UpdateFromOpenScenes(set));
            update.tooltip = "Replace the scenes of the set with the open saved scenes. Includes are kept; Undo reverts it.";
            row.Add(update);
            return row;
        }

        #endregion
    }
}
