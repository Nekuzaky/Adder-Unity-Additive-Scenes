using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Editor
{
    internal static class StackrSettingsProvider
    {
        #region Private and Protected

        private const string PanelPath = "Packages/com.nekuzaky.stackr/Runtime/UI/StackrPanelSettings.asset";

        #endregion


        #region Main API

        public static StackrProjectSettings Find()
        {
            var guid = AssetDatabase.FindAssets("t:" + nameof(StackrProjectSettings)).FirstOrDefault();
            return guid == null ? null : AssetDatabase.LoadAssetAtPath<StackrProjectSettings>(AssetDatabase.GUIDToAssetPath(guid));
        }

        public static StackrProjectSettings GetOrCreate()
        {
            var settings = Find();
            if (settings != null) return settings;

            Directory.CreateDirectory(Path.GetDirectoryName(StackrProjectSettings.DefaultAssetPath)!);
            AssetDatabase.Refresh();
            settings = ScriptableObject.CreateInstance<StackrProjectSettings>();
            settings.m_panelSettings = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(PanelPath);
            AssetDatabase.CreateAsset(settings, StackrProjectSettings.DefaultAssetPath);
            RefreshCatalog(settings);
            StackrProjectSettings.SetInstance(settings);
            return settings;
        }

        public static bool RefreshCatalog(StackrProjectSettings settings = null)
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
        public static SettingsProvider Create() => new("Project/Stackr", SettingsScope.Project)
        {
            label = "Stackr",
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
            content.Add(InspectorKit.Card("Stackr", "Stackr", "Additive scene management: scheduling defaults, the boot set loaded at start, transitions, and the catalog of Scene Sets saves resolve against.", StackrLinks.Settings));

            var settings = Find();
            if (settings == null)
            {
                content.Add(Ui.Help("The project has no Stackr settings yet. They live in a Resources folder so players read them too."));
                content.Add(Ui.TextButton(Glyphs.Add, "Create Stackr Settings", () =>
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

        private static void Refresh() => StackrSettingsProvider.RefreshCatalog();

        #endregion
    }
}
