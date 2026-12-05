using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Dev
{
    public static class PackageAssetsBuilder
    {
        #region Private and Protected

        private const string Folder = "Packages/com.nekuzaky.stackr/Runtime/UI";

        #endregion


        #region Main API

        [MenuItem("Tools/Stackr/Dev/Build Package Assets")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>($"{Folder}/StackrRuntimeTheme.tss");
            var path = $"{Folder}/StackrPanelSettings.asset";
            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(settings, path);
            }
            settings.themeStyleSheet = theme;
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 0.5f;
            settings.sortingOrder = 1000f;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Stackr] Panel settings saved to {path}, theme {(theme != null ? "found" : "MISSING")}.");
        }

        #endregion
    }
}
