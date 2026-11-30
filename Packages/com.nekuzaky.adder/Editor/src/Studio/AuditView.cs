using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder.Editor
{
    /// <summary>
    /// The Audit tab: everything that would break a player build or waste memory, in plain words, with one-click
    /// fixes. Broken sets, scenes missing from the build, zones without a set, and what sets share.
    /// </summary>
    internal sealed class AuditView : IStudioView
    {
        #region Public

        public VisualElement Root { get; }

        /// <summary>Problems found by the last scan (notes not counted).</summary>
        public int ProblemCount { get; private set; }

        #endregion


        #region Private and Protected

        private readonly VisualElement _content;
        private readonly Label _summary;
        private bool _scannedInPlayMode;

        #endregion


        #region Main API

        public AuditView()
        {
            Root = Ui.Box("ad-main");
            var toolbar = Ui.Box("ad-toolbar");
            toolbar.Add(Glyphs.Icon(Glyphs.Warning, "ad-icon--title"));
            var titles = new VisualElement();
            titles.Add(Ui.Styled("Audit", "ad-toolbar-title"));
            _summary = Ui.Styled(string.Empty, "ad-toolbar-subtitle");
            titles.Add(_summary);
            toolbar.Add(titles);
            toolbar.Add(Ui.Spacer());
            toolbar.Add(Ui.TextButton(Glyphs.Refresh, "Scan Again", Scan));
            Root.Add(toolbar);

            var scroll = new ScrollView { style = { flexGrow = 1f } };
            _content = Ui.Box("ad-content");
            scroll.Add(_content);
            Root.Add(scroll);
            Scan();
        }

        /// <summary>Zones change with the open scenes: scan again when Play Mode starts or ends.</summary>
        public void Refresh()
        {
            if (_scannedInPlayMode != Application.isPlaying) Scan();
        }

        public void ProjectChanged() => Scan();

        #endregion


        #region Tools and Utilities

        private void Scan()
        {
            _content.Clear();
            ProblemCount = 0;
            _scannedInPlayMode = Application.isPlaying;
            var sets = SceneSetTools.FindAll();

            AuditSets(sets);
            AuditBuild(sets);
            AuditZones();
            AuditSharing(sets);

            _summary.text = ProblemCount == 0
                ? $"{Ui.Count(sets.Count, "Scene Set")}, nothing to fix."
                : $"{Ui.Count(sets.Count, "Scene Set")}, {Ui.Count(ProblemCount, "problem")} to fix.";
        }

        private void AuditSets(List<SceneSet> sets)
        {
            _content.Add(Ui.GroupTitle(Glyphs.Sets, "Scene Sets"));
            var before = ProblemCount;
            foreach (var set in sets)
            {
                foreach (var problem in SceneSetTools.Validate(set))
                {
                    _content.Add(Ui.Problem($"{set.name}: {problem}", "Show", () => StudioWindow.Open(set), "error"));
                    ProblemCount++;
                }
            }
            if (sets.Count == 0) _content.Add(Ui.Problem("No Scene Set in the project yet.", tone: "info"));
            else if (ProblemCount == before) _content.Add(Ui.Ok("Every set has scenes, and every scene exists."));
        }

        private void AuditBuild(List<SceneSet> sets)
        {
            _content.Add(Ui.GroupTitle(Glyphs.Build, "Build"));
            var missing = sets.SelectMany(SceneSetTools.MissingFromBuild).Distinct().ToList();
            if (missing.Count == 0)
            {
                _content.Add(Ui.Ok("Every scene used by a set is in the build's scene list."));
                return;
            }
            ProblemCount += missing.Count;
            var names = string.Join(", ", missing.Select(System.IO.Path.GetFileNameWithoutExtension));
            _content.Add(Ui.Problem($"{Ui.Count(missing.Count, "scene")} load in the editor but not in a player: {names}.", "Add All To Build", () =>
            {
                SceneSetTools.AddToBuild(missing);
                Scan();
            }));
        }

        private void AuditZones()
        {
            _content.Add(Ui.GroupTitle(Glyphs.Zone, "Streaming Zones (open scenes)"));
            var zones = Object.FindObjectsByType<StreamingZone>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var before = ProblemCount;
            foreach (var zone in zones)
            {
                if (zone.m_sceneSet != null) continue;
                var target = zone;
                _content.Add(Ui.Problem($"{zone.name} has no Scene Set: it never loads anything.", "Select", () => Selection.activeObject = target));
                ProblemCount++;
            }
            if (zones.Length > 0 && Object.FindObjectsByType<StreamingSource>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 0)
                _content.Add(Ui.Problem("The open scenes have Streaming Zones but no Streaming Source. Add one to the player, or check that another scene provides it.", tone: "info"));
            if (zones.Length == 0) _content.Add(Ui.Help("No Streaming Zone in the open scenes."));
            else if (ProblemCount == before) _content.Add(Ui.Ok($"{Ui.Count(zones.Length, "zone")}, each with a Scene Set."));
        }

        private void AuditSharing(List<SceneSet> sets)
        {
            var shared = SceneSetTools.UsageMap(sets).Where(pair => pair.Value.Count > 1).OrderByDescending(pair => pair.Value.Count).ToList();
            if (shared.Count == 0) return;

            _content.Add(Ui.GroupTitle(Glyphs.Shared, "Shared scenes"));
            _content.Add(Ui.Help("These scenes are listed by several sets. Adder loads them once and keeps them while any of those sets is loaded."));
            foreach (var (path, users) in shared.Select(pair => (pair.Key, pair.Value)))
                _content.Add(Ui.Problem($"{System.IO.Path.GetFileNameWithoutExtension(path)}: {string.Join(", ", users.Select(user => user.name))}", tone: "info"));
        }

        #endregion
    }
}
