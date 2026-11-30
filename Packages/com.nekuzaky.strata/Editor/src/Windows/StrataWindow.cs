using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Nekuzaky.Strata.Editor
{
    /// <summary>
    /// Every Scene Set of the project in one place. In Edit Mode: open, add or close them. In Play Mode:
    /// load, switch and unload them, and watch every scene Strata tracks with its state and holders.
    /// </summary>
    internal sealed class StrataWindow : EditorWindow
    {
        #region Private and Protected

        private const double RepaintInterval = 0.1;

        private readonly List<(string path, SceneState state, int references)> _scenes = new();
        private List<SceneSet> _sets = new();
        private Vector2 _scroll;
        private string _filter = string.Empty;
        private double _nextRepaint;
        private GUIStyle _stateStyle;

        #endregion


        #region Unity API

        [MenuItem("Tools/Strata/Strata Window %&s", priority = 0)]
        [MenuItem("Window/Strata", priority = 2100)]
        private static void Open()
        {
            var window = GetWindow<StrataWindow>();
            window.titleContent = new GUIContent("Strata", EditorGUIUtility.IconContent("SceneAsset Icon").image);
            window.minSize = new Vector2(320f, 240f);
        }

        private void OnEnable()
        {
            RefreshSets();
            EditorApplication.update += OnEditorUpdate;
            EditorApplication.projectChanged += RefreshSets;
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.projectChanged -= RefreshSets;
        }

        private void OnGUI()
        {
            _stateStyle ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight };
            DrawToolbar();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawSets();
            if (Application.isPlaying) DrawRuntime();
            EditorGUILayout.EndScrollView();
        }

        #endregion


        #region Tools and Utilities

        private void OnEditorUpdate()
        {
            if (!Application.isPlaying || EditorApplication.timeSinceStartup < _nextRepaint) return;
            _nextRepaint = EditorApplication.timeSinceStartup + RepaintInterval;
            Repaint();
        }

        private void RefreshSets()
        {
            _sets = SceneSetTools.FindAll();
            Repaint();
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                _filter = EditorGUILayout.TextField(_filter, EditorStyles.toolbarSearchField);
                if (GUILayout.Button("New Set From Open Scenes", EditorStyles.toolbarButton, GUILayout.Width(170f)))
                    EditorApplication.ExecuteMenuItem("Tools/Strata/Create Scene Set From Open Scenes");
                if (GUILayout.Button("Add All To Build", EditorStyles.toolbarButton, GUILayout.Width(110f)))
                    EditorApplication.ExecuteMenuItem("Tools/Strata/Add Scene Sets To Build");
            }
        }

        private void DrawSets()
        {
            EditorGUILayout.LabelField($"Scene Sets ({_sets.Count})", EditorStyles.boldLabel);
            if (_sets.Count == 0) EditorGUILayout.HelpBox("No Scene Set yet. Create one with Assets > Create > Strata > Scene Set, or from the open scenes.", MessageType.Info);

            foreach (var set in _sets)
            {
                if (set == null) continue;
                if (_filter.Length > 0 && set.name.IndexOf(_filter, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                DrawSetRow(set);
            }
        }

        private void DrawSetRow(SceneSet set)
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                var label = $"{set.name}  ({set.Count} scene{(set.Count == 1 ? string.Empty : "s")}{(set.m_persistent ? ", persistent" : string.Empty)})";
                if (GUILayout.Button(label, EditorStyles.label)) EditorGUIUtility.PingObject(set);
                GUILayout.FlexibleSpace();

                var problems = SceneSetTools.Validate(set).Count + SceneSetTools.MissingFromBuild(set).Count;
                if (problems > 0) GUILayout.Label(EditorGUIUtility.IconContent("console.warnicon.sml", "|Open the set's inspector to see what is wrong."), GUILayout.Width(20f));

                if (Application.isPlaying) DrawPlayButtons(set);
                else DrawEditButtons(set);
            }
        }

        private static void DrawEditButtons(SceneSet set)
        {
            if (GUILayout.Button("Open", EditorStyles.miniButtonLeft, GUILayout.Width(48f))) SceneSetTools.Open(set, additive: false);
            if (GUILayout.Button("Add", EditorStyles.miniButtonMid, GUILayout.Width(40f))) SceneSetTools.Open(set, additive: true);
            using (new EditorGUI.DisabledScope(!SceneSetTools.IsOpen(set)))
            {
                if (GUILayout.Button("Close", EditorStyles.miniButtonRight, GUILayout.Width(48f))) SceneSetTools.Close(set);
            }
        }

        private static void DrawPlayButtons(SceneSet set)
        {
            var loaded = Strata.IsLoaded(set);
            if (GUILayout.Button("Load", EditorStyles.miniButtonLeft, GUILayout.Width(48f))) Strata.Load(set);
            if (GUILayout.Button("Switch", EditorStyles.miniButtonMid, GUILayout.Width(52f))) Strata.SwitchTo(set);
            using (new EditorGUI.DisabledScope(!loaded))
            {
                if (GUILayout.Button("Unload", EditorStyles.miniButtonRight, GUILayout.Width(52f))) Strata.Unload(set);
            }
        }

        private void DrawRuntime()
        {
            EditorGUILayout.Space(8f);
            var status = Strata.IsBusy ? $"Busy, {Strata.Progress:P0}" : "Idle";
            EditorGUILayout.LabelField("Tracked scenes", status, EditorStyles.boldLabel);

            Strata.GetScenes(_scenes);
            if (_scenes.Count == 0) EditorGUILayout.LabelField("Nothing loaded through Strata yet.", EditorStyles.miniLabel);
            foreach (var (path, state, references) in _scenes)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(System.IO.Path.GetFileNameWithoutExtension(path), GUILayout.MinWidth(120f));
                    GUILayout.Label($"{state}  ·  {references} holder{(references == 1 ? string.Empty : "s")}", _stateStyle);
                }
            }
        }

        #endregion
    }
}
