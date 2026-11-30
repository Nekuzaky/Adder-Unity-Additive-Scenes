using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Adder
{
    /// <summary>
    /// Loads scenes from Addressables. Mark your scenes Addressable (their default address is their path, which is
    /// what Scene Sets use), then install the backend before the first request:
    /// <code>Adder.SetBackend(new AddressablesSceneBackend());</code>
    /// Scenes that are not Addressable still load from the build's scene list.
    /// </summary>
    public sealed class AddressablesSceneBackend : IPreloadSceneBackend
    {
        #region Public

        /// <inheritdoc />
        public int LoadedSceneCount => SceneManager.loadedSceneCount;

        /// <summary>Load scenes that are not Addressable from the build's scene list (on by default).</summary>
        public bool m_fallbackToBuildScenes = true;

        #endregion


        #region Private and Protected

        private readonly Dictionary<string, AsyncOperationHandle<SceneInstance>> _handles = new();
        private readonly UnitySceneBackend _fallback = new();

        #endregion


        #region Main API

        /// <inheritdoc />
        public bool IsLoaded(string key) => _handles.TryGetValue(key, out var handle) ? IsLoaded(handle) : _fallback.IsLoaded(key);

        /// <inheritdoc />
        public ISceneHandle Load(string key)
        {
            if (!IsAddressable(key)) return m_fallbackToBuildScenes ? _fallback.Load(key) : null;
            var handle = Addressables.LoadSceneAsync(key, LoadSceneMode.Additive);
            _handles[key] = handle;
            return new Handle(handle, preload: false);
        }

        /// <inheritdoc />
        public IPreloadHandle Preload(string key)
        {
            if (!IsAddressable(key)) return m_fallbackToBuildScenes ? _fallback.Preload(key) : null;
            var handle = Addressables.LoadSceneAsync(key, LoadSceneMode.Additive, activateOnLoad: false);
            _handles[key] = handle;
            return new Handle(handle, preload: true);
        }

        /// <inheritdoc />
        public ISceneHandle Unload(string key)
        {
            if (!_handles.TryGetValue(key, out var handle)) return _fallback.Unload(key);
            _handles.Remove(key);
            return handle.IsValid() ? new UnloadHandle(Addressables.UnloadSceneAsync(handle)) : null;
        }

        /// <inheritdoc />
        public bool SetActive(string key)
        {
            if (!_handles.TryGetValue(key, out var handle)) return _fallback.SetActive(key);
            return IsLoaded(handle) && SceneManager.SetActiveScene(handle.Result.Scene);
        }

        /// <inheritdoc />
        public ISceneHandle UnloadUnusedAssets() => _fallback.UnloadUnusedAssets();

        #endregion


        #region Tools and Utilities

        private static bool IsAddressable(string key)
        {
            foreach (var locator in Addressables.ResourceLocators)
            {
                if (locator.Locate(key, typeof(SceneInstance), out _)) return true;
            }
            return false;
        }

        private static bool IsLoaded(AsyncOperationHandle<SceneInstance> handle) =>
            handle.IsValid() && handle.Status == AsyncOperationStatus.Succeeded && handle.Result.Scene.isLoaded;

        private sealed class Handle : IPreloadHandle
        {
            private readonly AsyncOperationHandle<SceneInstance> _handle;
            private readonly bool _preload;
            private AsyncOperation _activation;
            private bool _activate;

            public Handle(AsyncOperationHandle<SceneInstance> handle, bool preload)
            {
                _handle = handle;
                _preload = preload;
            }

            public bool IsDone
            {
                get
                {
                    if (!_preload) return _handle.IsDone;
                    TryActivate();
                    return _activation != null && _activation.isDone;
                }
            }

            public float Progress => _activation != null ? 0.9f + _activation.progress * 0.1f : _handle.PercentComplete * 0.9f;

            public bool IsReady => _preload && _activation == null && _handle.IsDone && _handle.Status == AsyncOperationStatus.Succeeded;

            public void Activate()
            {
                _activate = true;
                TryActivate();
            }

            private void TryActivate()
            {
                if (!_activate || _activation != null || !_handle.IsDone || _handle.Status != AsyncOperationStatus.Succeeded) return;
                _activation = _handle.Result.ActivateAsync();
            }
        }

        private sealed class UnloadHandle : ISceneHandle
        {
            private readonly AsyncOperationHandle<SceneInstance> _handle;

            public UnloadHandle(AsyncOperationHandle<SceneInstance> handle) => _handle = handle;

            public bool IsDone => !_handle.IsValid() || _handle.IsDone;

            public float Progress => _handle.IsValid() ? _handle.PercentComplete : 1f;
        }

        #endregion
    }
}
