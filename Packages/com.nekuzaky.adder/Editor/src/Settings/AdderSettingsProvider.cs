using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder.Editor
{
    /// <summary>
    /// Project Settings > Adder: creates the settings asset on demand, edits it, and keeps its catalog of Scene
    /// Sets up to date.
    /// </summary>
    internal static class AdderSettingsProvider
    {
        #region Private and Protected

        private const string PanelPath = "Packages/com.nekuzaky.adder/Runtime/UI/AdderPanelSettings.asset";

        #endregion


        #region Main API

        /// <summary>The project's settings asset, or null if it was never created.</summary>
        public static AdderProjectSettings Find()
        {
            var guid = AssetDatabase.FindAssets("t:" + nameof(AdderProjectSettings)).FirstOrDefault();
            return guid == null ? null : AssetDatabase.LoadAssetAtPath<AdderProjectSettings>(AssetDatabase.GUIDToAssetPath(guid));
        }

        /// <summary>The settings asset, created in Assets/Settings/Resources with sensible defaults if missing.</summary>
        public static AdderProjectSettings GetOrCreate()
        {
            var settings = Find();
            if (settings != null) return settings;

            Directory.CreateDirectory(Path.GetDirectoryName(AdderProjectSettings.DefaultAssetPath)!);
            AssetDatabase.Refresh();
            settings = ScriptableObject.CreateInstance<AdderProjectSettings>();
            settings.m_panelSettings = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(PanelPath);
            AssetDatabase.CreateAsset(settings, AdderProjectSettings.DefaultAssetPath);
            RefreshCatalog(settings);
            AdderProjectSettings.SetInstance(settings);
            return settings;
        }

        /// <summary>Lists every Scene Set of the project in the catalog. Returns true if it changed.</summary>
        public static bool RefreshCatalog(AdderProjectSettings settings = null)
        {
            settings ??= Find();
            if (settings == null) return false;
            var sets = SceneSetTools.FindAll().ToArray();
            if (settings.m_catalog != null && settings.m_catalog.SequenceEqual(sets)) return false;
            settings.m_catalog = sets;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
            return true;
        }

        [SettingsProvider]
        public static SettingsProvider Create() => new("Project/Adder", SettingsScope.Project)
        {
            label = "Adder",
            keywords = new[] { "additive", "scene", "streaming", "boot", "loading", "transition", "Scene Set" },
            activateHandler = (_, root) => Build(root),
        };

        #endregion


        #region Tools and Utilities

        private static void Build(VisualElement root)
        {
            Glyphs.Style(root);
            root.AddToClassList("ad-inspector");
            var content = new ScrollView { style = { paddingLeft = 10f, paddingRight = 10f, paddingTop = 6f } };
            root.Add(content);
            content.Add(InspectorKit.Card("Adder", "Adder", "Additive scene management: scheduling defaults, the boot set loaded at start, transitions, and the catalog of Scene Sets saves resolve against.", AdderLinks.Settings));

            var settings = Find();
            if (settings == null)
            {
                content.Add(Ui.Help("The project has no Adder settings yet. They live in a Resources folder so players read them too."));
                content.Add(Ui.TextButton(Glyphs.Add, "Create Adder Settings", () =>
                {
                    GetOrCreate();
                    root.Clear();
                    Build(root);
                }, "ad-button--primary"));
                return;
            }

            content.Add(new InspectorElement(settings));
            var row = Ui.Box("ad-button-row");
            row.Add(Ui.TextButton(Glyphs.Refresh, "Refresh Catalog", () => RefreshCatalog(settings)));
            row.Add(Ui.TextButton(Glyphs.Ping, "Select Asset", () => Selection.activeObject = settings));
            row.Add(Ui.TextButton(Glyphs.Fix, "Quick Setup...", QuickSetupWindow.Open));
            content.Add(row);

            content.Add(Ui.GroupTitle(Glyphs.Settings, "Editor (this computer)"));
            var labels = new Toggle("Show Sets In Hierarchy") { value = HierarchyLabels.Enabled, tooltip = "Write the Scene Sets containing each scene on its row of the Hierarchy." };
            labels.AddToClassList(Toggle.alignedFieldUssClassName);
            labels.RegisterValueChangedCallback(change => HierarchyLabels.Enabled = change.newValue);
            content.Add(labels);
        }

        #endregion
    }

    /// <summary>Keeps the catalog in sync when Scene Sets are created, deleted or moved.</summary>
    internal sealed class CatalogPostprocessor : AssetPostprocessor
    {
        #region Unity API

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            var touched = imported.Concat(deleted).Concat(moved).Any(path => path.EndsWith(".asset"));
            if (!touched) return;
            EditorApplication.delayCall -= Refresh;
            EditorApplication.delayCall += Refresh;
        }

        #endregion


        #region Tools and Utilities

        private static void Refresh() => AdderSettingsProvider.RefreshCatalog();

        #endregion
    }
}
