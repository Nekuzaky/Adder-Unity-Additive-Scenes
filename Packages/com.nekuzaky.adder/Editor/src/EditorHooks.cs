using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Adder.Editor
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
            SceneObjectId.DirtyMarker = MarkDirty;
        }

        #endregion


        #region Tools and Utilities

        private static void MarkDirty(SceneObjectId id)
        {
            if (Application.isPlaying || id == null) return;
            EditorUtility.SetDirty(id);
            var scene = id.gameObject.scene;
            if (scene.IsValid() && !string.IsNullOrEmpty(scene.path)) EditorSceneManager.MarkSceneDirty(scene);
        }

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
