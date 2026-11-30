using Unity.Profiling;
using UnityEngine;

namespace Nekuzaky.Adder
{
    /// <summary>The per-frame state machine of the director: every scene moves one step towards its target.</summary>
    internal sealed partial class SceneDirector
    {
        #region Private and Protected

        private static readonly ProfilerMarker _tickMarker = new("Adder.Tick");
        private static readonly LoadPriority[] _priorities = { LoadPriority.High, LoadPriority.Normal, LoadPriority.Low };

        #endregion


        #region Main API

        /// <summary>Advances every scene one step. Allocation free when nothing changes.</summary>
        public void Tick()
        {
            using (_tickMarker.Auto())
            {
                PollHandles();
                UpdateActivations();
                StartUnloads();
                UpdateCleanup();
                StartLoads();
                RemoveReleasedEntries();
                CompleteOperations();
                UpdateBusy();
            }
        }

        #endregion


        #region Tools and Utilities

        private void PollHandles()
        {
            // Index loops: event handlers may request scenes, which adds entries.
            for (var i = 0; i < _order.Count; i++)
            {
                var entry = _order[i];
                if (entry.m_handle == null) continue;

                if (entry.m_state == SceneState.Loading && entry.m_preloading && entry.m_handle is IPreloadHandle { IsReady: true } && !entry.m_handle.IsDone)
                {
                    entry.m_state = SceneState.Ready;
                    continue;
                }
                if (!entry.m_handle.IsDone) continue;
                entry.m_handle = null;
                entry.m_preloading = false;

                if (entry.m_state == SceneState.Loading || entry.m_state == SceneState.Ready)
                {
                    entry.m_state = SceneState.Loaded;
                    m_stats.RecordLoad(entry.m_path, entry.m_startedAt, CountInFlight(SceneState.Loaded));
                    SceneLoaded?.Invoke(entry.m_path);
                }
                else if (entry.m_state == SceneState.Unloading)
                {
                    entry.m_state = SceneState.Unloaded;
                    _unloadedSinceCleanup = true;
                    m_stats.RecordUnload(entry.m_path, entry.m_startedAt);
                    SceneUnloaded?.Invoke(entry.m_path);
                }
            }
        }

        /// <summary>Lets preloaded scenes finish when something wants them loaded, or when nothing wants them any more.</summary>
        private void UpdateActivations()
        {
            for (var i = 0; i < _order.Count; i++)
            {
                var entry = _order[i];
                var preloaded = entry.m_state == SceneState.Ready || (entry.m_state == SceneState.Loading && entry.m_preloading);
                if (!preloaded || entry.Target == SceneState.Ready) continue;
                if (entry.m_handle is IPreloadHandle preload) preload.Activate();
                entry.m_preloading = false;
                entry.m_state = SceneState.Loading;
                entry.m_startedAt = AdderStats.Now;
            }
        }

        private void StartUnloads()
        {
            var unloading = CountInFlight(SceneState.Unloading);
            for (var i = 0; i < _order.Count; i++)
            {
                var entry = _order[i];
                if (entry.m_state != SceneState.Loaded || entry.Target != SceneState.Unloaded || entry.m_detached) continue;

                // Unity cannot unload its last scene: wait until something replaces it.
                if (_backend.LoadedSceneCount - unloading <= 1)
                {
                    if (CountInFlight(SceneState.Loading) == 0 && !HasPendingLoads()) Detach(entry);
                    return;
                }

                SceneUnloading?.Invoke(entry.m_path);
                entry.m_handle = _backend.Unload(entry.m_path);
                if (entry.m_handle == null)
                {
                    entry.m_state = SceneState.Unloaded;
                    continue;
                }
                entry.m_state = SceneState.Unloading;
                entry.m_startedAt = AdderStats.Now;
                unloading++;
            }
        }

        private void StartLoads()
        {
            if (m_settings.m_unloadBeforeLoad && CountInFlight(SceneState.Unloading) > 0) return;
            if (_cleanup != null) return;

            var loading = CountInFlight(SceneState.Loading);
            var limit = Mathf.Max(1, m_settings.m_maxConcurrentLoads);
            foreach (var priority in _priorities)
            {
                for (var i = 0; i < _order.Count && loading < limit; i++)
                {
                    var entry = _order[i];
                    if (entry.m_priority != priority || entry.m_state != SceneState.Unloaded || entry.Target == SceneState.Unloaded || entry.m_failed) continue;
                    if (StartLoad(entry)) loading++;
                }
            }
        }

        private bool StartLoad(SceneEntry entry)
        {
            var preload = entry.Target == SceneState.Ready && _backend is IPreloadSceneBackend;
            entry.m_handle = preload ? ((IPreloadSceneBackend)_backend).Preload(entry.m_path) : _backend.Load(entry.m_path);
            if (entry.m_handle == null)
            {
                entry.m_failed = true;
                m_stats.RecordFailure(entry.m_path);
                Debug.LogError($"[Adder] Could not load {entry.m_path}. Check that the scene exists and is in the build's scene list (Tools > Adder > Add Scene Sets To Build).");
                return false;
            }
            entry.m_preloading = preload;
            entry.m_state = SceneState.Loading;
            entry.m_startedAt = AdderStats.Now;
            return true;
        }

        private void RemoveReleasedEntries()
        {
            for (var i = _order.Count - 1; i >= 0; i--)
            {
                var entry = _order[i];
                var released = entry.m_references + entry.m_preloads == 0 && entry.m_handle == null && (entry.m_state == SceneState.Unloaded || entry.m_detached);
                if (!released) continue;
                _order.RemoveAt(i);
                _entries.Remove(entry.m_path);
            }
        }

        private void UpdateCleanup()
        {
            if (_cleanup != null)
            {
                if (!_cleanup.IsDone) return;
                _cleanup = null;
                m_stats.RecordCleanup(_cleanupStartedAt);
                return;
            }
            // Between the unloads and the loads of a switch: the old level's assets go before the new ones come.
            if (!_unloadedSinceCleanup || CountInFlight(SceneState.Unloading) > 0 || CountInFlight(SceneState.Loading) > 0) return;

            _unloadedSinceCleanup = false;
            if (!m_settings.m_unloadUnusedAssets) return;
            _cleanupStartedAt = AdderStats.Now;
            _cleanup = _backend.UnloadUnusedAssets();
        }

        private void CompleteOperations()
        {
            _finished.Clear();
            for (var i = _operations.Count - 1; i >= 0; i--)
            {
                if (!_operations[i].IsSatisfied()) continue;
                _finished.Add(_operations[i]);
                _operations.RemoveAt(i);
            }

            // Oldest first, so the last request decides the active scene.
            for (var i = _finished.Count - 1; i >= 0; i--)
            {
                var operation = _finished[i];
                if (operation.ActiveScene != null && _backend.IsLoaded(operation.ActiveScene)) _backend.SetActive(operation.ActiveScene);
                m_stats.RecordRequest(operation.StartedAt);
                operation.Complete();
                RaiseSetEvents(operation);
            }
            _finished.Clear();
        }

        private void RaiseSetEvents(AdderOperation operation)
        {
            if (operation.ReleasedSet != null && HolderCount(operation.ReleasedSet) == 0) SetUnloaded?.Invoke(operation.ReleasedSet);
            if (operation.Set != null && HolderCount(operation.Set) > 0 && !operation.HasFailed) SetLoaded?.Invoke(operation.Set);
        }

        private void UpdateBusy()
        {
            var busy = _operations.Count > 0 || _cleanup != null || HasSceneWork();
            if (busy == IsBusy) return;

            IsBusy = busy;
            if (busy)
            {
                _idlePriority = Application.backgroundLoadingPriority;
                Application.backgroundLoadingPriority = m_settings.m_loadingPriority;
            }
            else Application.backgroundLoadingPriority = _idlePriority;
            BusyChanged?.Invoke(busy);
        }

        private bool HasPendingLoads()
        {
            foreach (var entry in _order)
            {
                if (entry.m_state == SceneState.Unloaded && entry.Target != SceneState.Unloaded && !entry.m_failed) return true;
            }
            return false;
        }

        private static void Detach(SceneEntry entry)
        {
            entry.m_detached = true;
            Debug.LogWarning($"[Adder] {entry.m_path} is the last loaded scene and nothing replaces it, so it stays loaded. Adder no longer tracks it.");
        }

        private bool HasSceneWork()
        {
            foreach (var entry in _order)
            {
                if (!entry.IsSettled) return true;
            }
            return false;
        }

        private int CountInFlight(SceneState state)
        {
            var count = 0;
            foreach (var entry in _order)
            {
                if (entry.m_state == state) count++;
            }
            return count;
        }

        private float ComputeProgress()
        {
            if (_operations.Count == 0) return 1f;
            var sum = 0f;
            foreach (var operation in _operations) sum += operation.Progress;
            return sum / _operations.Count;
        }

        #endregion
    }
}
