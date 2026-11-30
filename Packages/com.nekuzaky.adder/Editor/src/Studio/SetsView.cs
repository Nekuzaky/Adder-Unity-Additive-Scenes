using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder.Editor
{
    /// <summary>
    /// The Scene Sets tab: every set of the project on the left, the selected set on the right with its scenes,
    /// checks and the buttons to open it (Edit Mode) or load it (Play Mode).
    /// </summary>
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

            var scroll = new ScrollView { style = { flexGrow = 1f } };
            _list = scroll.contentContainer;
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
            BuildMain();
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

        private static VisualElement BuildFooter()
        {
            var footer = Ui.Box("ad-browser-footer");
            footer.Add(Ui.TextButton(Glyphs.Add, "From Open Scenes", () => EditorApplication.ExecuteMenuItem("Tools/Adder/Create Scene Set From Open Scenes")));
            footer.Add(Ui.IconButton(Glyphs.Build, "Add the scenes of every set to the build", () => EditorApplication.ExecuteMenuItem("Tools/Adder/Add Scene Sets To Build")));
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
            if (_sets.Count == 0) _list.Add(Ui.Help("No Scene Set yet. Create one from the open scenes, or with Assets > Create > Adder > Scene Set."));
            UpdateSelection();
        }

        private VisualElement BuildRow(SceneSet set)
        {
            var row = Ui.Box("ad-row");
            row.Add(Glyphs.AssetImage("SceneSet", "ad-asset-icon"));
            row.Add(Ui.Styled(set.name, "ad-row-name"));
            if (set.m_persistent) row.Add(Glyphs.Icon(Glyphs.Persistent, "ad-icon--small", "ad-icon--dim"));
            if (SceneSetTools.Validate(set).Count + SceneSetTools.MissingFromBuild(set).Count > 0) row.Add(Glyphs.Icon(Glyphs.Warning, "ad-icon--small", "ad-icon--warn"));
            var state = Ui.Chip(string.Empty, "good");
            row.Add(state);
            row.Add(Ui.Styled(set.Count.ToString(), "ad-row-tag"));
            row.tooltip = $"{Ui.Count(set.Count, "scene")}{(set.m_persistent ? ", persistent" : string.Empty)}. Double-click to ping the asset.";
            row.RegisterCallback<ClickEvent>(click =>
            {
                if (click.clickCount == 2) EditorGUIUtility.PingObject(set);
                else Select(set);
            });
            _rows.Add((set, row, state));
            return row;
        }

        private void UpdateSelection()
        {
            foreach (var (set, row, _) in _rows) row.EnableInClassList("ad-row--selected", set == _selected);
        }

        private void RefreshRowStates()
        {
            foreach (var (set, _, state) in _rows)
            {
                var loaded = Application.isPlaying && Adder.IsLoaded(set);
                var preloaded = Application.isPlaying && Adder.IsPreloaded(set);
                var open = !Application.isPlaying && SceneSetTools.IsOpen(set);
                state.text = loaded ? "Loaded" : preloaded ? "Preloaded" : open ? "Open" : string.Empty;
                Ui.Show(state, loaded || preloaded || open);
            }
        }

        private void BuildMain()
        {
            _main.Clear();
            _panel = null;
            _actionKey = null;
            if (_selected == null)
            {
                _main.Add(Ui.Empty(Glyphs.Sets, "No Scene Set", "A Scene Set lists scenes loaded together. Open the scenes of a level and click From Open Scenes, or create one from Assets > Create > Adder > Scene Set."));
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
            var key = Application.isPlaying ? $"play{Adder.IsLoaded(_selected)}{Adder.IsPreloaded(_selected)}" : $"edit{SceneSetTools.IsOpen(_selected)}";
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
