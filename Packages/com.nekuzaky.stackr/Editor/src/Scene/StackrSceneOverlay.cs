using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Overlays;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Editor
{
    [Overlay(typeof(SceneView), Id, "Stackr", defaultDisplay = true)]
    [Icon("Packages/com.nekuzaky.stackr/Editor/Icons/Stackr.png")]
    internal sealed class StackrSceneOverlay : Overlay
    {
        #region Private and Protected

        private const string Id = "stackr-scene-overlay";

        private VisualElement _openSets;
        private DropdownField _picker;
        private Button _open;
        private Button _add;
        private IReadOnlyList<SceneSet> _sets = new List<SceneSet>();
        private string _signature;

        #endregion


        #region Main API

        public override VisualElement CreatePanelContent()
        {
            var root = new VisualElement { style = { minWidth = 230f, paddingTop = 2f, paddingBottom = 2f } };
            Glyphs.Style(root);
            root.AddToClassList("ad-inspector");

            var pickRow = Ui.Box("ad-field-row");
            _picker = new DropdownField { style = { flexGrow = 1f, marginLeft = 0f } };
            pickRow.Add(_picker);
            _open = Ui.IconButton(Glyphs.Open, string.Empty, () => OpenPicked(additive: false), "ad-button--small");
            _add = Ui.IconButton(Glyphs.Add, string.Empty, () => OpenPicked(additive: true), "ad-button--small");
            pickRow.Add(_open);
            pickRow.Add(_add);
            root.Add(pickRow);

            _openSets = new VisualElement { style = { marginTop = 4f } };
            root.Add(_openSets);

            var zones = new Toggle("Show all zones") { value = StreamingZone.ShowAllGizmos, tooltip = "Draw every Streaming Zone's box and distances, not only the selected one." };
            zones.RegisterValueChangedCallback(change =>
            {
                StreamingZone.ShowAllGizmos = change.newValue;
                SceneView.RepaintAll();
            });
            root.Add(zones);

            var streaming = new Toggle("Editor streaming") { value = EditorStreaming.Enabled, tooltip = "Open the sets of zones near the Scene view camera and close them when it flies away. Only scenes it opened, never unsaved ones." };
            streaming.RegisterValueChangedCallback(change => EditorStreaming.Enabled = change.newValue);
            root.Add(streaming);

            root.Add(Ui.TextButton(Glyphs.Logo, "Stackr Studio", StudioWindow.OpenFromMenu, "ad-button--small"));
            _signature = null;
            Refresh();
            root.schedule.Execute(Refresh).Every(500);
            return root;
        }

        #endregion


        #region Tools and Utilities

        private void Refresh()
        {
            var playing = Application.isPlaying;
            _sets = SceneSetCache.Sets;
            var rows = new List<(SceneSet set, bool partial, bool canClose)>();
            foreach (var set in _sets)
            {
                if (playing)
                {
                    if (Stackr.IsLoaded(set)) rows.Add((set, false, true));
                    continue;
                }
                var state = SceneSetCache.State(set);
                if (state == SetOpenState.Closed) continue;
                var canClose = SceneSetCache.CanClose(set);
                if (state == SetOpenState.Open || canClose) rows.Add((set, state == SetOpenState.Partial, canClose));
            }

            var signature = $"{playing}#{string.Join("|", _sets.Select(set => set.name))}#{string.Join("|", rows.Select(row => $"{row.set.name}{row.partial}{row.canClose}"))}";
            if (signature == _signature) return;
            _signature = signature;

            _open.tooltip = playing ? "Switch to this set (Stackr.SwitchTo)" : "Open this set (close the other scenes)";
            _add.tooltip = playing ? "Load this set (Stackr.Load)" : "Add this set to the open scenes";
            var choices = _sets.Select(set => set.name).ToList();
            _picker.choices = choices;
            if (!choices.Contains(_picker.value)) _picker.SetValueWithoutNotify(choices.FirstOrDefault() ?? string.Empty);

            _openSets.Clear();
            foreach (var (set, partial, canClose) in rows)
            {
                var row = Ui.Box("ad-field-row");
                row.Add(Glyphs.AssetImage("SceneSet", "ad-asset-icon"));
                row.Add(new Label(set.name) { style = { flexGrow = 1f } });
                if (partial) row.Add(Ui.Chip("Partly open", "warn"));
                var target = set;
                var close = Ui.IconButton(Glyphs.Close, playing ? "Unload this set (Stackr.Unload)" : "Close this set's scenes", () => CloseSet(target), "ad-button--small", "ad-button--flat");
                close.SetEnabled(canClose);
                row.Add(close);
                _openSets.Add(row);
            }
        }

        private void OpenPicked(bool additive)
        {
            var set = _sets.FirstOrDefault(candidate => candidate != null && candidate.name == _picker.value);
            if (set == null) return;
            if (!Application.isPlaying) SceneSetTools.Open(set, additive);
            else if (additive) Stackr.Load(set);
            else Stackr.SwitchTo(set);
        }

        private static void CloseSet(SceneSet set)
        {
            if (set == null) return;
            if (Application.isPlaying) Stackr.Unload(set);
            else SceneSetTools.Close(set);
        }

        #endregion
    }
}
