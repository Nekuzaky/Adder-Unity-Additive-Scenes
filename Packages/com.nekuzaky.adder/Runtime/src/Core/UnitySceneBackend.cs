using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Adder
{
    /// <summary>
    /// The default backend: <c>SceneManager</c>, additive mode. In the editor it can also load scenes that are
    /// not in the build's scene list, so a set works in Play Mode before anyone edits the build profile.
    /// </summary>
    internal sealed class UnitySceneBackend : IPreloadSceneBackend
    {
        #region Public

        /// <summary>Set by the editor assembly to load scenes missing from the build list in Play Mode.</summary>
        internal static Func<string, AsyncOperation> EditorLoader;

        public int LoadedSceneCount => SceneManager.loadedSceneCount;

        #endregion


        #region Private and Protected

        private static readonly System.Collections.Generic.HashSet<string> _warnedPreloads = new();

        #endregion


        #region Main API

        public bool IsLoaded(string path) => SceneManager.GetSceneByPath(path).isLoaded;

        public ISceneHandle Load(string path) => Wrap(Start(path));

        public IPreloadHandle Preload(string path)
        {
            if (EditorLoader != null && SceneUtility.GetBuildIndexByScenePath(path) < 0 && _warnedPreloads.Add(path))
                Debug.LogWarning($"[Adder] {path} is not in the build's scene list: in the editor it loads fully instead of preloading (Unity cannot hold such a scene before activation). Add it to the build to preload it.");
            var operation = Start(path);
            if (operation == null) return null;
            operation.allowSceneActivation = false;
            return new AsyncOperationHandle(operation);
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

        private static AsyncOperation Start(string path) => EditorLoader != null ? EditorLoader(path) : LoadFromBuild(path);

        private static AsyncOperation LoadFromBuild(string path)
        {
            if (SceneUtility.GetBuildIndexByScenePath(path) < 0) return null;
            return SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive);
        }

        private static ISceneHandle Wrap(AsyncOperation operation) => operation == null ? null : new AsyncOperationHandle(operation);

        private sealed class AsyncOperationHandle : IPreloadHandle
        {
            private readonly AsyncOperation _operation;

            public AsyncOperationHandle(AsyncOperation operation) => _operation = operation;

            public bool IsDone => _operation.isDone;

            public float Progress => _operation.progress;

            // Unity stops a load waiting for activation at 0.9.
            public bool IsReady => !_operation.allowSceneActivation && _operation.progress >= 0.9f;

            public void Activate() => _operation.allowSceneActivation = true;
        }

        #endregion
    }
}
