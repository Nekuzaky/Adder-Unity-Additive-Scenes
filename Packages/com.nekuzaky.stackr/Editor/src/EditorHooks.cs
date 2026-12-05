using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Stackr.Editor
{
    [InitializeOnLoad]
    internal static class EditorHooks
    {
        #region Unity API

        static EditorHooks()
        {
            SceneReference.GuidResolver = AssetDatabase.GUIDToAssetPath;
            UnitySceneBackend.EditorLoader = LoadInPlayMode;
            SceneObjectId.DirtyMarker = MarkDirty;
            SceneObjectId.IsStaged = IsStaged;
        }

        #endregion


        #region Tools and Utilities

        private static void MarkDirty(SceneObjectId id)
        {
            if (Application.isPlaying || id == null) return;
            EditorUtility.SetDirty(id);
            if (PrefabUtility.IsPartOfPrefabInstance(id)) PrefabUtility.RecordPrefabInstancePropertyModifications(id);
            var scene = id.gameObject.scene;
            if (scene.IsValid() && !string.IsNullOrEmpty(scene.path)) EditorSceneManager.MarkSceneDirty(scene);
        }

        private static bool IsStaged(SceneObjectId id) =>
            EditorUtility.IsPersistent(id) || PrefabStageUtility.GetPrefabStage(id.gameObject) != null;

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
