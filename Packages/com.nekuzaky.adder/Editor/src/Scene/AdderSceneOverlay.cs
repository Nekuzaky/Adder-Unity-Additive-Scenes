using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Overlays;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder.Editor
{
    /// <summary>
    /// The Adder overlay of the Scene view: open or add any Scene Set, see and close the open ones, show every
    /// Streaming Zone, and turn editor streaming on. Toggle it from the Scene view's Overlays menu.
    /// </summary>
    [Overlay(typeof(SceneView), Id, "Adder", defaultDisplay = true)]
    [Icon("Packages/com.nekuzaky.adder/Editor/Icons/Adder.png")]
    internal sealed class AdderSceneOverlay : Overlay
    {
        #region Private and Protected

        private const string Id = "adder-scene-overlay";

        private VisualElement _openSets;
        private DropdownField _picker;
        private List<SceneSet> _sets = new();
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
            pickRow.Add(Ui.IconButton(Glyphs.Open, "Open this set (close the other scenes)", () => OpenPicked(additive: false), "ad-button--small"));
            pickRow.Add(Ui.IconButton(Glyphs.Add, "Add this set to the open scenes", () => OpenPicked(additive: true), "ad-button--small"));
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

            root.Add(Ui.TextButton(Glyphs.Logo, "Adder Studio", StudioWindow.OpenFromMenu, "ad-button--small"));
            Refresh();
            root.schedule.Execute(Refresh).Every(1500);
            return root;
        }

        #endregion


        #region Tools and Utilities

        private void Refresh()
        {
            _sets = SceneSetTools.FindAll();
            var open = _sets.Where(SceneSetTools.IsOpen).ToList();
            var signature = string.Join("|", _sets.Select(set => set.name)) + "#" + string.Join("|", open.Select(set => set.name));
            if (signature == _signature) return;
            _signature = signature;

            var choices = _sets.Select(set => set.name).ToList();
            _picker.choices = choices;
            if (!choices.Contains(_picker.value)) _picker.SetValueWithoutNotify(choices.FirstOrDefault() ?? string.Empty);

            _openSets.Clear();
            foreach (var set in open)
            {
                var row = Ui.Box("ad-field-row");
                row.Add(Glyphs.AssetImage("SceneSet", "ad-asset-icon"));
                row.Add(new Label(set.name) { style = { flexGrow = 1f } });
                var target = set;
                row.Add(Ui.IconButton(Glyphs.Close, "Close this set's scenes", () => SceneSetTools.Close(target), "ad-button--small", "ad-button--flat"));
                _openSets.Add(row);
            }
        }

        private void OpenPicked(bool additive)
        {
            var set = _sets.FirstOrDefault(candidate => candidate.name == _picker.value);
            if (set != null) SceneSetTools.Open(set, additive);
        }

        #endregion
    }
}
