using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Editor
{
    internal sealed class SplitWindow : EditorWindow
    {
        #region Private and Protected

        private const int ListLimit = 30;

        private FloatField _cellSize;
        private FloatField _loadDistance;
        private FloatField _unloadDistance;
        private TextField _folder;
        private Toggle _openGroups;
        private Toggle _keepSelection;
        private Toggle _addToBuild;
        private Toggle _allowBroken;
        private Toggle _proxies;
        private VisualElement _report;

        #endregion


        #region Unity API

        private void CreateGUI()
        {
            var root = rootVisualElement;
            Glyphs.Style(root);
            root.AddToClassList("ad-root");
            var content = new ScrollView();
            content.AddToClassList("ad-content");
            root.Add(content);

            var defaults = new PartitionOptions();
            content.Add(InspectorKit.Card("StreamingZone", "Split Scene Into Cells", "Cuts the active scene into a grid of scenes, each with its Scene Set and Streaming Zone. The scene itself is never changed: a copy becomes the core.", StackrLinks.Streaming));
            content.Add(Ui.GroupTitle(Glyphs.Fix, "Grid"));
            _cellSize = new FloatField("Cell Size (m)") { value = defaults.m_cellSize };
            _loadDistance = new FloatField("Load Distance") { value = defaults.m_loadDistance };
            _unloadDistance = new FloatField("Unload Distance") { value = defaults.m_unloadDistance };
            _folder = new TextField("Output Folder") { value = DefaultFolder() };
            _openGroups = new Toggle("Open empty parent objects") { value = true, tooltip = "Split the children of objects that only group others, keeping the same parents in each cell." };
            _keepSelection = new Toggle("Keep the selected objects in the core");
            _addToBuild = new Toggle("Add the new scenes to the build") { value = true };
            _allowBroken = new Toggle("Split even if references break");
            _proxies = new Toggle("Generate far proxies") { value = true, tooltip = "Merge each cell's meshes into a light proxy scene, shown from afar while the cell is not loaded." };
            foreach (var field in new VisualElement[] { _cellSize, _loadDistance, _unloadDistance, _folder, _openGroups, _keepSelection, _addToBuild, _proxies, _allowBroken }) content.Add(field);

            var preview = Ui.TextButton(Glyphs.Docs, "Preview", Preview);
            preview.style.marginTop = 12f;
            content.Add(preview);
            var split = Ui.TextButton(Glyphs.Ok, "Split", Split, "ad-button--primary");
            split.style.height = 30f;
            content.Add(split);
            _report = new VisualElement { style = { marginTop = 8f } };
            content.Add(_report);
        }

        #endregion


        #region Main API

        [MenuItem("Tools/Stackr/Split Scene Into Cells...", priority = 23)]
        public static void Open()
        {
            var window = GetWindow<SplitWindow>(utility: true, title: "Split Scene Into Cells");
            window.minSize = new Vector2(480f, 520f);
            window.Show();
        }

        [MenuItem("Tools/Stackr/Split Scene Into Cells...", validate = true)]
        public static bool CanOpen() => !EditorApplication.isPlayingOrWillChangePlaymode;

        #endregion


        #region Tools and Utilities

        private void Preview()
        {
            _report.Clear();
            var scene = SceneManager.GetActiveScene();
            Show(ScenePartitioner.Plan(scene, ReadOptions()));
        }

        private void Split()
        {
            _report.Clear();
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var result = ScenePartitioner.Split(SceneManager.GetActiveScene().path, ReadOptions());
            if (!result.Succeeded) _report.Add(Ui.Problem(result.m_error));
            else
            {
                _report.Add(Ui.Ok($"Created {Ui.Count(result.m_cellPaths.Count, "cell")} and {result.m_proxies.Count} far {(result.m_proxies.Count == 1 ? "proxy" : "proxies")}, and opened the core, {result.m_corePath}."));
                _report.Add(Ui.Help("To start the game from any scene, make the core set the boot set in Project Settings > Stackr."));
                Selection.activeObject = result.m_coreSet;
            }
            if (result.m_plan != null) Show(result.m_plan);
        }

        private PartitionOptions ReadOptions()
        {
            var options = new PartitionOptions
            {
                m_cellSize = Mathf.Max(ScenePartitioner.MinimumCellSize, _cellSize.value),
                m_loadDistance = Mathf.Max(0f, _loadDistance.value),
                m_unloadDistance = Mathf.Max(0f, _unloadDistance.value),
                m_outputFolder = _folder.value.TrimEnd('/'),
                m_openGroups = _openGroups.value,
                m_addToBuild = _addToBuild.value,
                m_allowBrokenReferences = _allowBroken.value,
                m_generateProxies = _proxies.value,
            };
            if (_keepSelection.value) options.m_keep.AddRange(Selection.gameObjects);
            return options;
        }

        private void Show(PartitionPlan plan)
        {
            _report.Add(Ui.GroupTitle(Glyphs.Fix, $"{Ui.Count(plan.m_cells.Count, "cell")}, {Ui.Count(plan.ObjectCount, "object")} moved, {plan.m_core.Count} kept in the core"));
            foreach (var warning in plan.m_warnings) _report.Add(Ui.Problem(warning));
            AddList("References that would break", plan.m_brokenReferences);
            AddList("Cells", plan.m_cells.Select(cell => $"{cell.Label}: {Ui.Count(cell.m_objects.Count, "object")}").ToList());
            AddList("Kept in the core", plan.m_core.Where(item => item.target != null).Select(item => $"{item.target.name}: {item.reason}").ToList());
        }

        private void AddList(string title, System.Collections.Generic.IReadOnlyList<string> lines)
        {
            if (lines.Count == 0) return;
            var foldout = new Foldout { text = $"{title} ({lines.Count})", value = true };
            foreach (var line in lines.Take(ListLimit)) foldout.Add(new Label(line));
            if (lines.Count > ListLimit) foldout.Add(Ui.Help($"And {lines.Count - ListLimit} more."));
            _report.Add(foldout);
        }

        private static string DefaultFolder()
        {
            var path = SceneManager.GetActiveScene().path;
            if (string.IsNullOrEmpty(path)) return new PartitionOptions().m_outputFolder;
            return $"{System.IO.Path.GetDirectoryName(path)!.Replace('\\', '/')}/{System.IO.Path.GetFileNameWithoutExtension(path)}_Cells";
        }

        #endregion
    }
}
