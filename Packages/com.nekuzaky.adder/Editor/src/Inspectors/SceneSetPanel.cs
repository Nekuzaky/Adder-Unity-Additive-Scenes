using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder.Editor
{
    /// <summary>
    /// The body of a Scene Set, shared by its inspector and the Sets tab of Adder Studio: the scenes, the active
    /// scene as a menu, the checks in plain words with their fixes, and the scenes shared with other sets.
    /// </summary>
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
        private string _signature;

        #endregion


        #region Main API

        public SceneSetPanel(SerializedObject serialized, bool withActions)
        {
            _serialized = serialized;
            _set = (SceneSet)serialized.targetObject;
            Root = new VisualElement();

            // Fields are built without PropertyField: it would draw the fields' [Header] above the panel's own titles.
            Root.Add(Ui.GroupTitle(Glyphs.Scene, "Scenes"));
            Root.Add(List(nameof(SceneSet.m_scenes)));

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
            Root.schedule.Execute(() => Refresh(force: false)).Every(400);
        }

        /// <summary>Rebuilds the parts that depend on the scenes when they changed (or always if forced).</summary>
        public void Refresh(bool force)
        {
            if (_set == null) return;
            var signature = Signature();
            if (!force && signature == _signature)
            {
                if (_actions.parent != null) RefreshActions();
                return;
            }
            _signature = signature;
            BuildActiveScene();
            BuildChecks();
            BuildUsage();
            RefreshActions();
        }

        #endregion


        #region Tools and Utilities

        private string Signature()
        {
            var parts = _set.m_scenes.Select(reference => reference?.Path ?? "-");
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
            foreach (var reference in _set.m_scenes)
            {
                if (reference == null || !reference.IsValid || !map.TryGetValue(reference.Path, out var users)) continue;
                var others = users.Where(user => user != _set).Select(user => user.name).ToList();
                if (others.Count > 0) shared.Add($"{reference.Name} is shared with {string.Join(", ", others)}: switching between them keeps it loaded.");
            }
            if (shared.Count == 0) return;

            _usage.Add(Ui.GroupTitle(Glyphs.Shared, "Shared scenes"));
            foreach (var line in shared) _usage.Add(Ui.Problem(line, tone: "info"));
        }

        private void RefreshActions()
        {
            var playing = Application.isPlaying;
            var key = playing ? $"play{Adder.IsLoaded(_set)}{Adder.IsPreloaded(_set)}" : (SceneSetTools.IsOpen(_set) ? "edit-open" : "edit");
            if ((string)_actions.userData == key) return;
            _actions.userData = key;
            _actions.Clear();
            _actions.Add(Ui.GroupTitle(playing ? Glyphs.Live : Glyphs.Open, playing ? "Play Mode" : "Edit Mode"));
            _actions.Add(ActionRow(_set));
        }

        /// <summary>Open / Add / Close in Edit Mode, Load / Switch To / Unload in Play Mode.</summary>
        public static VisualElement ActionRow(SceneSet set)
        {
            var row = Ui.Box("ad-button-row");
            if (Application.isPlaying)
            {
                row.Add(Ui.TextButton(Glyphs.Load, "Load", () => Adder.Load(set), "ad-button--primary"));
                row.Add(Ui.TextButton(Glyphs.Switch, "Switch To", () => Adder.SwitchTo(set)));
                row.Add(Ui.TextButton(Glyphs.Transition, "Fade To", () => Adder.SwitchTo(set, transition: null)));
                if (Adder.IsPreloaded(set)) row.Add(Ui.TextButton(Glyphs.Ok, "Activate", () => Adder.Activate(set)));
                else if (!Adder.IsLoaded(set)) row.Add(Ui.TextButton(Glyphs.Preload, "Preload", () => Adder.Preload(set)));
                var unload = Ui.TextButton(Glyphs.Unload, "Unload", () => Adder.Unload(set));
                unload.SetEnabled(Adder.IsLoaded(set));
                row.Add(unload);
                return row;
            }
            row.Add(Ui.TextButton(Glyphs.Open, "Open", () => SceneSetTools.Open(set, additive: false), "ad-button--primary"));
            row.Add(Ui.TextButton(Glyphs.Add, "Open Additive", () => SceneSetTools.Open(set, additive: true)));
            var close = Ui.TextButton(Glyphs.Close, "Close", () => SceneSetTools.Close(set));
            close.SetEnabled(SceneSetTools.IsOpen(set));
            row.Add(close);
            return row;
        }

        #endregion
    }
}
