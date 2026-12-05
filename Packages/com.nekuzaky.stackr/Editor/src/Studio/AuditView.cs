using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Editor
{
    internal sealed class AuditView : IStudioView
    {
        #region Public

        public VisualElement Root { get; }

        public int ProblemCount { get; private set; }

        public event System.Action Scanned;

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
            AuditBoot();
            AuditBuild(sets);
            AuditZones();
            AuditLoaders();
            AuditIds();
            AuditSharing(sets);

            _summary.text = ProblemCount == 0
                ? $"{Ui.Count(sets.Count, "Scene Set")}, nothing to fix."
                : $"{Ui.Count(sets.Count, "Scene Set")}, {Ui.Count(ProblemCount, "problem")} to fix.";
            Scanned?.Invoke();
        }

        private void AuditSets(List<SceneSet> sets)
        {
            _content.Add(Ui.GroupTitle(Glyphs.Sets, "Scene Sets"));
            var before = ProblemCount;
            foreach (var set in sets)
            {
                foreach (var problem in SceneSetTools.Validate(set))
                {
                    AddProblem($"{set.name}: {problem}", "Show", () => StudioWindow.Open(set), "error");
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
            var names = string.Join(", ", missing.Select(System.IO.Path.GetFileNameWithoutExtension));
            AddProblem($"{Ui.Count(missing.Count, "scene")} load in the editor but not in a player: {names}.", "Add All To Build", () =>
            {
                SceneSetTools.AddToBuild(missing);
                Scan();
            });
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
                AddProblem($"{zone.name} has no Scene Set: it never loads anything.", "Select", () => Selection.activeObject = target);
            }
            if (zones.Length > 0 && Object.FindObjectsByType<StreamingSource>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 0)
                _content.Add(Ui.Problem("The open scenes have Streaming Zones but no Streaming Source. Add one to the player, or check that another scene provides it.", tone: "info"));
            if (zones.Length == 0) _content.Add(Ui.Help("No Streaming Zone in the open scenes."));
            else if (ProblemCount == before) _content.Add(Ui.Ok($"{Ui.Count(zones.Length, "zone")}, each with a Scene Set."));
        }

        internal static bool MissesBootSet(StackrProjectSettings settings) =>
            settings != null && settings.m_loadBootSetOnStart && settings.m_bootSet == null;

        internal static List<SceneSetLoader> LoadersWithoutSet(IEnumerable<SceneSetLoader> loaders) =>
            loaders.Where(loader => loader != null && loader.m_sceneSet == null).OrderBy(loader => loader.name, System.StringComparer.Ordinal).ToList();

        internal static List<List<SceneObjectId>> DuplicateIds(IEnumerable<SceneObjectId> ids) => ids
            .Where(id => id != null && !string.IsNullOrEmpty(id.Id) && !EditorUtility.IsPersistent(id))
            .GroupBy(id => id.Id)
            .Where(group => group.Count() > 1)
            .Select(group => group.ToList())
            .ToList();

        internal static void GiveNewIds(List<SceneObjectId> duplicates)
        {
            for (var i = 1; i < duplicates.Count; i++)
            {
                var id = duplicates[i];
                if (id == null) continue;
                Undo.RecordObject(id, "New Scene Object Id");
                id.Regenerate();
                EditorUtility.SetDirty(id);
                if (id.gameObject.scene.IsValid()) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(id.gameObject.scene);
            }
        }

        private void AddProblem(string text, string fixLabel = null, System.Action fix = null, string tone = "warn")
        {
            _content.Add(Ui.Problem(text, fixLabel, fix, tone));
            ProblemCount++;
        }

        private void AuditBoot()
        {
            var settings = StackrSettingsProvider.Find();
            if (!MissesBootSet(settings)) return;
            _content.Add(Ui.GroupTitle(Glyphs.Persistent, "Boot set"));
            AddProblem("Load Boot Set On Start is on, but the project settings have no boot set: nothing loads with the game. Choose one in Quick Setup, or turn the option off.", "Quick Setup...", QuickSetupWindow.Open);
        }

        private void AuditLoaders()
        {
            var loaders = LoadersWithoutSet(Object.FindObjectsByType<SceneSetLoader>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            if (loaders.Count == 0) return;
            _content.Add(Ui.GroupTitle(Glyphs.Load, "Scene Set Loaders (open scenes)"));
            foreach (var loader in loaders)
            {
                var target = loader;
                AddProblem($"{loader.name} ({loader.gameObject.scene.name}) has no Scene Set: it loads nothing.", "Select", () =>
                {
                    Selection.activeObject = target;
                    EditorGUIUtility.PingObject(target);
                });
            }
        }

        private void AuditIds()
        {
            var duplicates = DuplicateIds(Object.FindObjectsByType<SceneObjectId>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            if (duplicates.Count == 0) return;
            _content.Add(Ui.GroupTitle(Glyphs.Reference, "Scene Object Ids (open scenes)"));
            foreach (var group in duplicates)
            {
                var names = string.Join(", ", group.Select(id => $"{id.name} ({id.gameObject.scene.name})"));
                AddProblem($"Same id on {names}: cross-scene references may resolve to the wrong one. New Ids keeps the first and gives the others a new id.", "New Ids", () =>
                {
                    GiveNewIds(group);
                    Scan();
                });
            }
        }

        private void AuditSharing(List<SceneSet> sets)
        {
            var shared = SceneSetTools.UsageMap(sets).Where(pair => SceneSetTools.Independent(pair.Value).Count > 1).OrderByDescending(pair => pair.Value.Count).ToList();
            if (shared.Count == 0) return;

            _content.Add(Ui.GroupTitle(Glyphs.Shared, "Shared scenes"));
            _content.Add(Ui.Help("These scenes are listed by several sets. Stackr loads them once and keeps them while any of those sets is loaded."));
            foreach (var (path, users) in shared.Select(pair => (pair.Key, pair.Value)))
                _content.Add(Ui.Problem($"{System.IO.Path.GetFileNameWithoutExtension(path)}: {string.Join(", ", users.Select(user => user.name))}", tone: "info"));
        }

        #endregion
    }
}
