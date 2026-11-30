using System;
using System.Collections.Generic;
using UnityEngine;

namespace Nekuzaky.Adder
{
    /// <summary>
    /// The scheduler behind <see cref="Adder"/>. Requests only change how many holders each scene has;
    /// <see cref="Tick"/> then moves every scene towards what its holders want. A scene held by two sets is
    /// loaded once, a scene released and taken back in the same frame never moves, and unloads are batched
    /// before loads so two levels are never in memory together.
    /// </summary>
    internal sealed class SceneDirector
    {
        #region Public

        public readonly AdderSettings m_settings;
        public readonly AdderStats m_stats = new();

        public ISceneBackend Backend => _backend;

        /// <summary>True while a scene moves, a request waits, or unused assets are being released.</summary>
        public bool IsBusy { get; private set; }

        /// <summary>Average progress of the requests in flight, 1 when idle.</summary>
        public float Progress => ComputeProgress();

        public int EntryCount => _order.Count;

        public event Action<string> SceneLoaded;
        public event Action<string> SceneUnloaded;
        public event Action<bool> BusyChanged;

        #endregion


        #region Private and Protected

        private readonly ISceneBackend _backend;
        private readonly Dictionary<string, SceneEntry> _entries = new(StringComparer.Ordinal);
        private readonly List<SceneEntry> _order = new();
        private readonly List<AdderOperation> _operations = new();
        private readonly List<AdderOperation> _finished = new();
        private readonly Dictionary<object, int> _holders = new();
        private readonly List<object> _holderScratch = new();
        private ISceneHandle _cleanup;
        private double _cleanupStartedAt;
        private bool _unloadedSinceCleanup;
        private ThreadPriority _idlePriority;

        #endregion


        #region Main API

        public SceneDirector(ISceneBackend backend, AdderSettings settings = null)
        {
            _backend = backend ?? throw new ArgumentNullException(nameof(backend));
            m_settings = settings ?? new AdderSettings();
        }

        public AdderOperation Load(SceneSet set) => Request(load: set, unload: null);

        public AdderOperation Unload(SceneSet set) => Request(load: null, unload: set);

        public AdderOperation Switch(SceneSet from, SceneSet to) => Request(load: to, unload: from);

        public AdderOperation LoadScene(string path) => RequestScene(path, load: true);

        public AdderOperation UnloadScene(string path) => RequestScene(path, load: false);

        /// <summary>Releases every set and scene held through Adder, persistent sets only if asked, then loads <paramref name="to"/>.</summary>
        public AdderOperation SwitchTo(SceneSet to, bool includePersistent = false)
        {
            if (to != null && !CheckSet(to)) return AdderOperation.AlreadyDone;
            CollectHolders(skip: to, includePersistent);

            var goals = new List<(SceneEntry entry, bool load)>();
            if (to != null) Acquire(to, goals);
            foreach (var holder in _holderScratch)
            {
                while (HolderCount(holder) > 0) Release(holder, goals);
            }
            return Enqueue(goals, to != null ? to.ActiveScene?.Path : null);
        }

        public AdderOperation UnloadAll(bool includePersistent = false) => SwitchTo(null, includePersistent);

        /// <summary>How many times the set is held (loaded) through Adder.</summary>
        public int HolderCount(object holder) => holder != null && _holders.TryGetValue(holder, out var count) ? count : 0;

        public bool TryGetState(string path, out SceneState state, out int references)
        {
            if (path != null && _entries.TryGetValue(path, out var entry))
            {
                state = entry.m_state;
                references = entry.m_references;
                return true;
            }
            state = SceneState.Unloaded;
            references = 0;
            return false;
        }

        /// <summary>Copies what the director tracks, for tools and debug views.</summary>
        public void GetEntries(List<(string path, SceneState state, int references)> result)
        {
            result.Clear();
            foreach (var entry in _order) result.Add((entry.m_path, entry.m_state, entry.m_references));
        }

        /// <summary>Advances every scene one step. Allocation free when nothing changes.</summary>
        public void Tick()
        {
            PollHandles();
            StartUnloads();
            UpdateCleanup();
            StartLoads();
            RemoveReleasedEntries();
            CompleteOperations();
            UpdateBusy();
        }

        /// <summary>Marks a scene unloaded by someone else (a direct SceneManager call) so it is loaded again if still wanted.</summary>
        public void NotifyExternalUnload(string path)
        {
            if (path == null || !_entries.TryGetValue(path, out var entry)) return;
            if (entry.m_state != SceneState.Loaded) return;
            entry.m_state = SceneState.Unloaded;
        }

        #endregion


        #region Tools and Utilities

        private AdderOperation Request(SceneSet load, SceneSet unload)
        {
            if (load != null && !CheckSet(load)) load = null;
            if (unload != null && HolderCount(unload) == 0)
            {
                Debug.LogWarning($"[Adder] {unload.name} is not loaded through Adder, nothing to unload.", unload);
                unload = null;
            }
            if (load == null && unload == null) return AdderOperation.AlreadyDone;

            var goals = new List<(SceneEntry entry, bool load)>();

            // Take the new scenes before releasing the old ones: a scene in both sets never moves.
            if (load != null) Acquire(load, goals);
            if (unload != null) Release(unload, goals);
            return Enqueue(goals, load != null ? load.ActiveScene?.Path : null);
        }

        private AdderOperation RequestScene(string path, bool load)
        {
            if (string.IsNullOrEmpty(path)) return AdderOperation.AlreadyDone;
            var key = SceneKey.Get(path);
            if (!load && HolderCount(key) == 0)
            {
                Debug.LogWarning($"[Adder] {path} is not loaded through Adder, nothing to unload.");
                return AdderOperation.AlreadyDone;
            }

            var goals = new List<(SceneEntry entry, bool load)>(1);
            if (load) AddHolder(key, 1);
            else AddHolder(key, -1);
            goals.Add((Hold(path, load ? 1 : -1), load));
            return Enqueue(goals, load ? path : null);
        }

        private void Acquire(SceneSet set, List<(SceneEntry, bool)> goals)
        {
            AddHolder(set, 1);
            for (var i = 0; i < set.Count; i++)
            {
                var path = set.m_scenes[i]?.Path;
                if (!string.IsNullOrEmpty(path)) goals.Add((Hold(path, 1), true));
            }
        }

        private void Release(object holder, List<(SceneEntry, bool)> goals)
        {
            AddHolder(holder, -1);
            if (holder is SceneKey key)
            {
                goals.Add((Hold(key.m_path, -1), false));
                return;
            }

            var set = (SceneSet)holder;
            for (var i = 0; i < set.Count; i++)
            {
                var path = set.m_scenes[i]?.Path;
                if (!string.IsNullOrEmpty(path)) goals.Add((Hold(path, -1), false));
            }
        }

        private SceneEntry Hold(string path, int delta)
        {
            if (!_entries.TryGetValue(path, out var entry))
            {
                entry = new SceneEntry(path, _backend.IsLoaded(path));
                _entries.Add(path, entry);
                _order.Add(entry);
            }
            entry.m_references = Mathf.Max(0, entry.m_references + delta);
            if (delta > 0) entry.m_failed = entry.m_detached = false;
            return entry;
        }

        private void AddHolder(object holder, int delta)
        {
            var count = HolderCount(holder) + delta;
            if (count > 0) _holders[holder] = count;
            else _holders.Remove(holder);
        }

        private void CollectHolders(SceneSet skip, bool includePersistent)
        {
            _holderScratch.Clear();
            foreach (var pair in _holders)
            {
                if (ReferenceEquals(pair.Key, skip)) continue;
                if (!includePersistent && pair.Key is SceneSet { m_persistent: true }) continue;
                _holderScratch.Add(pair.Key);
            }
        }

        private AdderOperation Enqueue(List<(SceneEntry entry, bool load)> goals, string activeScene)
        {
            var entries = new SceneEntry[goals.Count];
            var loads = new bool[goals.Count];
            for (var i = 0; i < goals.Count; i++)
            {
                entries[i] = goals[i].entry;
                loads[i] = goals[i].load;
            }

            var operation = new AdderOperation(entries, loads, activeScene);
            _operations.Add(operation);
            UpdateBusy();
            return operation;
        }

        private bool CheckSet(SceneSet set)
        {
            if (set.Count > 0) return true;
            Debug.LogWarning($"[Adder] {set.name} has no scenes.", set);
            return false;
        }

        private void PollHandles()
        {
            // Index loops: event handlers may request scenes, which adds entries.
            for (var i = 0; i < _order.Count; i++)
            {
                var entry = _order[i];
                if (entry.m_handle == null || !entry.m_handle.IsDone) continue;
                entry.m_handle = null;

                if (entry.m_state == SceneState.Loading)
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

        private void StartUnloads()
        {
            var unloading = CountInFlight(SceneState.Unloading);
            for (var i = 0; i < _order.Count; i++)
            {
                var entry = _order[i];
                if (entry.m_state != SceneState.Loaded || entry.IsWanted || entry.m_detached) continue;

                // Unity cannot unload its last scene: wait until something replaces it.
                if (_backend.LoadedSceneCount - unloading <= 1)
                {
                    if (CountInFlight(SceneState.Loading) == 0 && !HasPendingLoads()) Detach(entry);
                    return;
                }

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
            for (var i = 0; i < _order.Count; i++)
            {
                var entry = _order[i];
                if (loading >= limit) return;
                if (entry.m_state != SceneState.Unloaded || !entry.IsWanted || entry.m_failed) continue;

                entry.m_handle = _backend.Load(entry.m_path);
                if (entry.m_handle == null)
                {
                    entry.m_failed = true;
                    m_stats.RecordFailure(entry.m_path);
                    Debug.LogError($"[Adder] Could not load {entry.m_path}. Check that the scene exists and is in the build's scene list (Tools > Adder > Add Scene Sets To Build).");
                    continue;
                }
                entry.m_state = SceneState.Loading;
                entry.m_startedAt = AdderStats.Now;
                loading++;
            }
        }

        private void RemoveReleasedEntries()
        {
            for (var i = _order.Count - 1; i >= 0; i--)
            {
                var entry = _order[i];
                var released = entry.m_references == 0 && entry.m_handle == null && (entry.m_state == SceneState.Unloaded || entry.m_detached);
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
            }
            _finished.Clear();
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
                if (entry.m_state == SceneState.Unloaded && entry.IsWanted && !entry.m_failed) return true;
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
