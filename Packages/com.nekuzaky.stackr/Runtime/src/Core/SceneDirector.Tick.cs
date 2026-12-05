using System;
using Unity.Profiling;
using UnityEngine;

namespace Nekuzaky.Stackr
{
    internal sealed partial class SceneDirector
    {
        #region Private and Protected

        private static readonly ProfilerMarker _tickMarker = new("Stackr.Tick");
        private static readonly LoadPriority[] _priorities = { LoadPriority.High, LoadPriority.Normal, LoadPriority.Low };

        #endregion


        #region Main API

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
                    if (!_backend.IsLoaded(entry.m_path))
                    {
                        entry.m_state = SceneState.Unloaded;
                        Fail(entry);
                        continue;
                    }
                    entry.m_state = SceneState.Loaded;
                    m_stats.RecordLoad(entry.m_path, entry.m_startedAt, CountInFlight(SceneState.Loaded));
                    Raise(SceneLoaded, entry.m_path);
                }
                else if (entry.m_state == SceneState.Unloading)
                {
                    entry.m_state = SceneState.Unloaded;
                    _unloadedSinceCleanup = true;
                    m_stats.RecordUnload(entry.m_path, entry.m_startedAt);
                    Raise(SceneUnloaded, entry.m_path);
                }
            }
        }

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
                entry.m_startedAt = StackrStats.Now;
            }
        }

        private void StartUnloads()
        {
            var unloading = CountInFlight(SceneState.Unloading);
            for (var i = 0; i < _order.Count; i++)
            {
                var entry = _order[i];
                if (entry.m_state != SceneState.Loaded || entry.Target != SceneState.Unloaded || entry.m_detached) continue;

                if (_backend.LoadedSceneCount - unloading <= 1)
                {
                    if (CountInFlight(SceneState.Loading) == 0 && !HasPendingLoads()) Detach(entry);
                    return;
                }

                if (!entry.m_unloadAnnounced)
                {
                    entry.m_unloadAnnounced = true;
                    Raise(SceneUnloading, entry.m_path);
                }
                if (entry.m_unloadGates > 0 || entry.Target != SceneState.Unloaded) continue;
                entry.m_unloadAnnounced = false;
                entry.m_readyGates = 0;
                entry.m_handle = _backend.Unload(entry.m_path);
                if (entry.m_handle == null)
                {
                    entry.m_state = SceneState.Unloaded;
                    continue;
                }
                entry.m_state = SceneState.Unloading;
                entry.m_startedAt = StackrStats.Now;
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
                Fail(entry);
                return false;
            }
            entry.m_preloading = preload;
            entry.m_state = SceneState.Loading;
            entry.m_startedAt = StackrStats.Now;
            return true;
        }

        private void Fail(SceneEntry entry)
        {
            entry.m_failed = true;
            m_stats.RecordFailure(entry.m_path);
            Raise(SceneFailed, entry.m_path);
            Debug.LogError($"[Stackr] Could not load {entry.m_path}. Check that the scene exists and is in the build's scene list (Tools > Stackr > Add Scene Sets To Build).");
        }

        private static void Raise<T>(Action<T> handler, T argument)
        {
            try
            {
                handler?.Invoke(argument);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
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
            if (!_unloadedSinceCleanup || CountInFlight(SceneState.Unloading) > 0 || CountInFlight(SceneState.Loading) > 0) return;

            _unloadedSinceCleanup = false;
            if (!m_settings.m_unloadUnusedAssets) return;
            _cleanupStartedAt = StackrStats.Now;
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

        private void RaiseSetEvents(StackrOperation operation)
        {
            RaiseUnloadedSet(operation.ReleasedSet);
            if (operation.m_alsoReleased != null)
            {
                foreach (var set in operation.m_alsoReleased) RaiseUnloadedSet(set);
            }
            if (operation.m_isPreload || operation.HasFailed) return;

            RaiseLoadedSet(operation.Set);
            if (operation.m_alsoLoaded == null) return;
            foreach (var set in operation.m_alsoLoaded) RaiseLoadedSet(set);
        }

        private void RaiseUnloadedSet(SceneSet set)
        {
            if (set != null && HolderCount(set) == 0) Raise(SetUnloaded, set);
        }

        private void RaiseLoadedSet(SceneSet set)
        {
            if (set != null && HolderCount(set) > 0) Raise(SetLoaded, set);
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
            Raise(BusyChanged, busy);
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
            Debug.LogWarning($"[Stackr] {entry.m_path} is the last loaded scene and nothing replaces it, so it stays loaded. Stackr no longer tracks it.");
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
