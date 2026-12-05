using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Stackr
{
    /// <summary>
    /// Loads scenes from Addressables. Mark your scenes Addressable (their default address is their path, which is
    /// what Scene Sets use), then install the backend before the first request:
    /// <code>Stackr.SetBackend(new AddressablesSceneBackend());</code>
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
        private AsyncOperationHandle<IResourceLocator> _initialization;
        private bool _initializing;

        #endregion


        #region Main API

        /// <inheritdoc />
        public bool IsLoaded(string key) => _handles.TryGetValue(key, out var handle) ? IsLoaded(handle) : _fallback.IsLoaded(key);

        /// <inheritdoc />
        public ISceneHandle Load(string key) => IsInitialized() ? Start(key, preload: false) : new Pending(this, key, preload: false);

        /// <inheritdoc />
        public IPreloadHandle Preload(string key) => IsInitialized() ? Start(key, preload: true) : new Pending(this, key, preload: true);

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

        private bool IsInitialized()
        {
            if (!_initializing)
            {
                _initializing = true;
                _initialization = Addressables.InitializeAsync(false);
            }
            return !_initialization.IsValid() || _initialization.IsDone;
        }

        private IPreloadHandle Start(string key, bool preload)
        {
            if (!IsAddressable(key))
            {
                if (!m_fallbackToBuildScenes) return null;
                return preload ? _fallback.Preload(key) : (IPreloadHandle)_fallback.Load(key);
            }
            var handle = Addressables.LoadSceneAsync(key, LoadSceneMode.Additive, activateOnLoad: !preload);
            _handles[key] = handle;
            return new Handle(handle, preload);
        }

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
                    if (_handle.IsDone && _handle.Status != AsyncOperationStatus.Succeeded) return true;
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

        private sealed class Pending : IPreloadHandle
        {
            private readonly AddressablesSceneBackend _backend;
            private readonly string _key;
            private readonly bool _preload;
            private IPreloadHandle _inner;
            private bool _started;
            private bool _activate;

            public Pending(AddressablesSceneBackend backend, string key, bool preload)
            {
                _backend = backend;
                _key = key;
                _preload = preload;
            }

            public bool IsDone => TryStart() && (_inner == null || _inner.IsDone);

            public float Progress => _inner?.Progress ?? 0f;

            public bool IsReady => _preload && TryStart() && _inner is { IsReady: true };

            public void Activate()
            {
                _activate = true;
                _inner?.Activate();
            }

            private bool TryStart()
            {
                if (_started) return true;
                if (!_backend.IsInitialized()) return false;

                _started = true;
                _inner = _backend.Start(_key, _preload);
                if (_activate) _inner?.Activate();
                return true;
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
