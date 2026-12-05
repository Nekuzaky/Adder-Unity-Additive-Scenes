using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Editor
{
    internal sealed class SetsView : IStudioView
    {
        #region Public

        public VisualElement Root { get; }

        #endregion


        #region Private and Protected

        private readonly VisualElement _list;
        private readonly Label _count;
        private readonly VisualElement _main;
        private readonly List<(SceneSet set, VisualElement row, Label state)> _rows = new();
        private List<SceneSet> _sets = new();
        private SceneSet _selected;
        private SceneSet _shown;
        private string _shownPath;
        private string _filter = string.Empty;
        private SerializedObject _serialized;
        private SceneSetPanel _panel;
        private VisualElement _actions;
        private string _actionKey;

        #endregion


        #region Main API

        public SetsView()
        {
            Root = Ui.Box("ad-body");
            var browser = Ui.Box("ad-browser");
            browser.Add(BuildSearch());

            var header = Ui.Box("ad-section-header");
            header.Add(Glyphs.Icon(Glyphs.Sets, "ad-icon--small", "ad-icon--dim"));
            header.Add(new Label("SCENE SETS"));
            _count = Ui.Styled(string.Empty, "ad-section-count");
            header.Add(_count);
            browser.Add(header);

            var scroll = new ScrollView { style = { flexGrow = 1f }, tooltip = "Drop scene assets here to create one Scene Set per scene." };
            _list = scroll.contentContainer;
            SceneDrop.Register(scroll, CreateSetsFor);
            browser.Add(scroll);
            browser.Add(BuildFooter());
            Root.Add(browser);

            _main = Ui.Box("ad-main");
            Root.Add(_main);
            ProjectChanged();
        }

        public void Select(SceneSet set)
        {
            _selected = set;
            BuildMain();
            UpdateSelection();
        }

        public void Refresh()
        {
            RefreshRowStates();
            RefreshActions();
        }

        public void ProjectChanged()
        {
            _sets = SceneSetTools.FindAll();
            if (_selected == null && _sets.Count > 0) _selected = _sets[0];
            if (_selected != null && !_sets.Contains(_selected)) _selected = _sets.Count > 0 ? _sets[0] : null;
            BuildList();
            if (_panel == null || _selected == null || _shown != _selected || _shownPath != AssetDatabase.GetAssetPath(_selected))
            {
                BuildMain();
                return;
            }
            _panel.Refresh(force: true);
            _actionKey = null;
            RefreshActions();
        }

        #endregion


        #region Tools and Utilities

        private VisualElement BuildSearch()
        {
            var search = Ui.Box("ad-search");
            search.Add(Glyphs.Icon(Glyphs.Search, "ad-icon--small", "ad-icon--dim"));
            var field = new TextField { tooltip = "Filter sets by name" };
            field.RegisterValueChangedCallback(change =>
            {
                _filter = change.newValue ?? string.Empty;
                BuildList();
            });
            search.Add(field);
            return search;
        }

        private VisualElement BuildFooter()
        {
            var footer = Ui.Box("ad-browser-footer");
            footer.Add(Ui.TextButton(Glyphs.Add, "From Open Scenes", () => EditorApplication.ExecuteMenuItem("Tools/Stackr/Create Scene Set From Open Scenes")));
            footer.Add(Ui.IconButton(Glyphs.Sets, "New empty Scene Set, in the folder selected in the Project window (or Assets)", CreateEmptySet));
            footer.Add(Ui.IconButton(Glyphs.Build, "Add the scenes of every set to the build", () => EditorApplication.ExecuteMenuItem("Tools/Stackr/Add Scene Sets To Build")));
            return footer;
        }

        private void BuildList()
        {
            _list.Clear();
            _rows.Clear();
            var shown = 0;
            foreach (var set in _sets)
            {
                if (set == null) continue;
                if (_filter.Length > 0 && set.name.IndexOf(_filter, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                _list.Add(BuildRow(set));
                shown++;
            }
            _count.text = shown == _sets.Count ? _sets.Count.ToString() : $"{shown}/{_sets.Count}";
            if (_sets.Count == 0) _list.Add(Ui.Help("No Scene Set yet. Create one from the open scenes, or with Assets > Create > Stackr > Scene Set."));
            UpdateSelection();
        }

        private VisualElement BuildRow(SceneSet set)
        {
            var row = Ui.Box("ad-row");
            row.Add(Glyphs.AssetImage("SceneSet", "ad-asset-icon"));
            row.Add(Ui.Styled(set.name, "ad-row-name"));
            if (set.m_persistent) row.Add(Glyphs.Icon(Glyphs.Persistent, "ad-icon--small", "ad-icon--dim"));
            var state = Ui.Chip(string.Empty, "good");
            row.Add(state);
            var scenes = SceneSetTools.ScenePaths(set).Count;
            row.Add(Ui.Styled(Ui.Count(scenes, "scene"), "ad-row-tag"));
            var problems = SceneSetTools.Validate(set).Count + SceneSetTools.MissingFromBuild(set).Count;
            if (problems > 0) row.Add(Glyphs.Icon(Glyphs.Warning, "ad-icon--small", "ad-icon--warn"));
            var problemText = problems > 0 ? $", {Ui.Count(problems, "problem")} (see Checks)" : string.Empty;
            row.tooltip = $"{Ui.Count(scenes, "scene")}{(set.m_persistent ? ", persistent" : string.Empty)}{problemText}. Double-click to ping the asset, right-click for more.";
            row.RegisterCallback<ClickEvent>(click =>
            {
                if (click.clickCount == 2) EditorGUIUtility.PingObject(set);
                else Select(set);
            });
            row.AddManipulator(new ContextualMenuManipulator(menu => FillMenu(menu, set, row)));
            _rows.Add((set, row, state));
            return row;
        }

        private void FillMenu(ContextualMenuPopulateEvent menu, SceneSet set, VisualElement row)
        {
            var editing = Application.isPlaying ? DropdownMenuAction.Status.Disabled : DropdownMenuAction.Status.Normal;
            menu.menu.AppendAction("Rename", _ => StartRename(set, row));
            menu.menu.AppendAction("Duplicate", _ =>
            {
                var copy = SceneSetWorkflow.Duplicate(set);
                if (copy != null) Show(copy);
            });
            menu.menu.AppendAction("Delete...", _ =>
            {
                if (SceneSetWorkflow.Delete(set)) ProjectChanged();
            });
            menu.menu.AppendSeparator();
            menu.menu.AppendAction("Update From Open Scenes", _ => SceneSetPanel.UpdateFromOpenScenes(set), editing);
            menu.menu.AppendSeparator();
            menu.menu.AppendAction("Ping", _ => EditorGUIUtility.PingObject(set));
            menu.menu.AppendAction(Application.platform == RuntimePlatform.OSXEditor ? "Reveal in Finder" : "Show in Explorer", _ => EditorUtility.RevealInFinder(AssetDatabase.GetAssetPath(set)));
            menu.StopPropagation();
        }

        private void StartRename(SceneSet set, VisualElement row)
        {
            var label = row.Q<Label>(className: "ad-row-name");
            if (label == null) return;
            var field = new TextField { value = set.name };
            field.AddToClassList("ad-row-rename");
            row.Insert(row.IndexOf(label), field);
            Ui.Show(label, false);
            var done = false;

            void Finish(bool commit)
            {
                if (done) return;
                done = true;
                var error = commit ? SceneSetWorkflow.Rename(set, field.value) : null;
                if (error != null) Debug.LogWarning($"[Stackr] Could not rename {set.name}: {error}", set);
                field.RemoveFromHierarchy();
                Ui.Show(label, true);
                if (commit) Show(set);
            }

            field.RegisterCallback<KeyDownEvent>(key =>
            {
                if (key.keyCode == KeyCode.Return || key.keyCode == KeyCode.KeypadEnter) Finish(commit: true);
                else if (key.keyCode == KeyCode.Escape) Finish(commit: false);
            }, TrickleDown.TrickleDown);
            field.RegisterCallback<FocusOutEvent>(_ => Finish(commit: true));
            field.schedule.Execute(() =>
            {
                field.Focus();
                field.SelectAll();
            });
        }

        private void CreateSetsFor(List<string> scenes)
        {
            var created = WorkflowMenus.CreateSetPerScene(scenes);
            if (created.Count == 0) return;
            Selection.objects = created.ToArray<Object>();
            Show(created[0]);
        }

        private void CreateEmptySet()
        {
            var set = SceneSetWorkflow.CreateEmptySet(SceneSetWorkflow.SelectedFolder());
            EditorGUIUtility.PingObject(set);
            Show(set);
        }

        private void Show(SceneSet set)
        {
            SceneSetCache.InvalidateAssets();
            _selected = set;
            ProjectChanged();
            BuildMain();
            UpdateSelection();
        }

        private void UpdateSelection()
        {
            foreach (var (set, row, _) in _rows) row.EnableInClassList("ad-row--selected", set == _selected);
        }

        private void RefreshRowStates()
        {
            foreach (var (set, _, state) in _rows)
            {
                var loaded = Application.isPlaying && Stackr.IsLoaded(set);
                var preloaded = Application.isPlaying && Stackr.IsPreloaded(set);
                var editState = Application.isPlaying ? SetOpenState.Closed : SceneSetCache.State(set);
                var open = editState == SetOpenState.Open;
                var partial = editState == SetOpenState.Partial && SceneSetCache.CanClose(set);
                state.text = loaded ? "Loaded" : preloaded ? "Preloaded" : open ? "Open" : partial ? "Partly open" : string.Empty;
                state.EnableInClassList("ad-chip--good", !partial);
                state.EnableInClassList("ad-chip--warn", partial);
                Ui.Show(state, loaded || preloaded || open || partial);
            }
        }

        private void BuildMain()
        {
            _main.Clear();
            _panel = null;
            _actions = null;
            _actionKey = null;
            _shown = _selected;
            _shownPath = _selected != null ? AssetDatabase.GetAssetPath(_selected) : null;
            if (_selected == null)
            {
                _main.Add(Ui.Empty(Glyphs.Sets, "No Scene Set", "A Scene Set lists scenes loaded together. Open the scenes of a level and click From Open Scenes, or create one from Assets > Create > Stackr > Scene Set."));
                return;
            }

            _main.Add(BuildToolbar());
            var scroll = new ScrollView { style = { flexGrow = 1f } };
            var content = Ui.Box("ad-content");
            _serialized = new SerializedObject(_selected);
            _panel = new SceneSetPanel(_serialized, withActions: false);
            content.Add(_panel.Root);
            scroll.Add(content);
            _main.Add(scroll);
        }

        private VisualElement BuildToolbar()
        {
            var toolbar = Ui.Box("ad-toolbar");
            toolbar.Add(Glyphs.AssetImage("SceneSet", "ad-asset-icon--large"));
            var titles = Ui.Box("ad-toolbar-titles");
            titles.Add(Ui.Styled(_selected.name, "ad-toolbar-title"));
            titles.Add(Ui.Styled(AssetDatabase.GetAssetPath(_selected), "ad-toolbar-subtitle"));
            toolbar.Add(titles);
            toolbar.Add(Ui.Spacer());
            _actions = new VisualElement { style = { flexDirection = FlexDirection.Row, flexShrink = 0f } };
            toolbar.Add(_actions);
            toolbar.Add(Ui.IconButton(Glyphs.Ping, "Select the asset", () => Selection.activeObject = _selected, "ad-button--flat"));
            RefreshActions();
            return toolbar;
        }

        private void RefreshActions()
        {
            if (_actions == null || _selected == null) return;
            var key = SceneSetPanel.ActionKey(_selected);
            if (key == _actionKey) return;
            _actionKey = key;
            _actions.Clear();
            var row = SceneSetPanel.ActionRow(_selected);
            row.style.flexDirection = FlexDirection.Row;
            _actions.Add(row);
        }

        #endregion
    }
}
