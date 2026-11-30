using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Strata.Editor
{
    /// <summary>
    /// Connects the runtime to the editor: scene references follow renames, and Play Mode can load scenes
    /// that are not in the build's scene list yet.
    /// </summary>
    [InitializeOnLoad]
    internal static class EditorHooks
    {
        #region Unity API

        static EditorHooks()
        {
            SceneReference.GuidResolver = AssetDatabase.GUIDToAssetPath;
            UnitySceneBackend.EditorLoader = LoadInPlayMode;
        }

        #endregion


        #region Tools and Utilities

        private static AsyncOperation LoadInPlayMode(string path)
        {
            var parameters = new LoadSceneParameters(LoadSceneMode.Additive);
            if (SceneUtility.GetBuildIndexByScenePath(path) >= 0) return SceneManager.LoadSceneAsync(path, parameters);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) return null;
            return EditorSceneManager.LoadSceneAsyncInPlayMode(path, parameters);
        }

        #endregion
    }
}
