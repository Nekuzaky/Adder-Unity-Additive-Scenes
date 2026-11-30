using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Strata
{
    /// <summary>
    /// The default backend: <c>SceneManager</c>, additive mode. In the editor it can also load scenes that are
    /// not in the build's scene list, so a set works in Play Mode before anyone edits the build profile.
    /// </summary>
    internal sealed class UnitySceneBackend : ISceneBackend
    {
        #region Public

        /// <summary>Set by the editor assembly to load scenes missing from the build list in Play Mode.</summary>
        internal static Func<string, AsyncOperation> EditorLoader;

        public int LoadedSceneCount => SceneManager.loadedSceneCount;

        #endregion


        #region Main API

        public bool IsLoaded(string path) => SceneManager.GetSceneByPath(path).isLoaded;

        public ISceneHandle Load(string path)
        {
            var operation = EditorLoader != null ? EditorLoader(path) : LoadFromBuild(path);
            return Wrap(operation);
        }

        public ISceneHandle Unload(string path)
        {
            var scene = SceneManager.GetSceneByPath(path);
            return scene.isLoaded ? Wrap(SceneManager.UnloadSceneAsync(scene)) : null;
        }

        public bool SetActive(string path)
        {
            var scene = SceneManager.GetSceneByPath(path);
            return scene.isLoaded && SceneManager.SetActiveScene(scene);
        }

        public ISceneHandle UnloadUnusedAssets() => Wrap(Resources.UnloadUnusedAssets());

        #endregion


        #region Tools and Utilities

        private static AsyncOperation LoadFromBuild(string path)
        {
            if (SceneUtility.GetBuildIndexByScenePath(path) < 0) return null;
            return SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive);
        }

        private static ISceneHandle Wrap(AsyncOperation operation) => operation == null ? null : new AsyncOperationHandle(operation);

        private sealed class AsyncOperationHandle : ISceneHandle
        {
            private readonly AsyncOperation _operation;

            public AsyncOperationHandle(AsyncOperation operation) => _operation = operation;

            public bool IsDone => _operation.isDone;

            public float Progress => _operation.progress;
        }

        #endregion
    }
}
