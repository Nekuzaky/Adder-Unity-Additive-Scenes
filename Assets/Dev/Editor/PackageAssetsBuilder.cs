using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder.Dev
{
    /// <summary>
    /// Creates the assets the package ships that are easier to make with the editor than by hand: the panel the
    /// Loading Screen draws on. Batch mode: -executeMethod Nekuzaky.Adder.Dev.PackageAssetsBuilder.Build
    /// </summary>
    public static class PackageAssetsBuilder
    {
        #region Private and Protected

        private const string Folder = "Packages/com.nekuzaky.adder/Runtime/UI";

        #endregion


        #region Main API

        [MenuItem("Tools/Adder/Dev/Build Package Assets")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>($"{Folder}/AdderRuntimeTheme.tss");
            var path = $"{Folder}/AdderPanelSettings.asset";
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
            Debug.Log($"[Adder] Panel settings saved to {path}, theme {(theme != null ? "found" : "MISSING")}.");
        }

        #endregion
    }
}
