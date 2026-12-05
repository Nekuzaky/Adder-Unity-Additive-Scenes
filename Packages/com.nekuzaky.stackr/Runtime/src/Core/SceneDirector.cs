using System;
using System.Collections.Generic;
using UnityEngine;

namespace Nekuzaky.Stackr
{
    internal sealed partial class SceneDirector
    {
        #region Public

        public readonly StackrSettings m_settings;
        public readonly StackrStats m_stats = new();

        public ISceneBackend Backend => _backend;

        public bool IsBusy { get; private set; }

        public float Progress => ComputeProgress();

        public int EntryCount => _order.Count;

        public event Action<string> SceneLoaded;
        public event Action<string> SceneUnloading;
        public event Action<string> SceneUnloaded;
        public event Action<SceneSet> SetLoaded;
        public event Action<SceneSet> SetUnloaded;
        public event Action<bool> BusyChanged;
        public event Action<string> SceneFailed;

        #endregion


        #region Private and Protected

        private sealed class Holder
        {
            public int m_count;
            public int m_owned;

            public int UserCount => m_count - m_owned;

            public string[] m_scenes;
            public bool m_preload;
        }

        private sealed class PreloadKey : IEquatable<PreloadKey>
        {
            public readonly SceneSet m_set;

            public PreloadKey(SceneSet set) => m_set = set;

            public bool Equals(PreloadKey other) => other is not null && other.m_set == m_set;

            public override bool Equals(object obj) => obj is PreloadKey other && Equals(other);

            public override int GetHashCode() => m_set.GetHashCode();
        }

        private readonly ISceneBackend _backend;
        private readonly Dictionary<string, SceneEntry> _entries = new(StringComparer.Ordinal);
        private readonly List<SceneEntry> _order = new();
        private readonly List<StackrOperation> _operations = new();
        private readonly List<StackrOperation> _finished = new();
        private readonly Dictionary<object, Holder> _holders = new();
        private readonly List<object> _holderScratch = new();
        private readonly List<string> _sceneScratch = new();
        private ISceneHandle _cleanup;
        private double _cleanupStartedAt;
        private bool _unloadedSinceCleanup;
        private ThreadPriority _idlePriority;

        #endregion


        #region Main API

        public SceneDirector(ISceneBackend backend, StackrSettings settings = null)
        {
            _backend = backend ?? throw new ArgumentNullException(nameof(backend));
            m_settings = settings ?? new StackrSettings();
        }

        public StackrOperation Load(SceneSet set, LoadPriority? priority = null) => Request(load: set, unload: null, priority);

        public StackrOperation Unload(SceneSet set) => Request(load: null, unload: set, null);

        public StackrOperation Switch(SceneSet from, SceneSet to, LoadPriority? priority = null) => Request(load: to, unload: from, priority);

        public StackrOperation LoadOwned(SceneSet set, LoadPriority? priority = null)
        {
            if (set == null || !CheckSet(set)) return StackrOperation.AlreadyDone;

            var goals = new List<(SceneEntry, Goal)>();
            Acquire(set, set, goals, priority ?? set.m_priority);
            _holders[set].m_owned++;
            ConsumePreload(set);
            return Enqueue(goals, set.ActiveScene?.Path, set, null);
        }

        public StackrOperation UnloadOwned(SceneSet set)
        {
            if (set == null || !_holders.TryGetValue(set, out var record) || record.m_owned == 0) return StackrOperation.AlreadyDone;

            record.m_owned--;
            var goals = new List<(SceneEntry, Goal)>();
            Release(set, goals);
            return Enqueue(goals, null, null, set);
        }

        public StackrOperation LoadScene(string path, LoadPriority priority = LoadPriority.Normal) => RequestScene(path, load: true, priority);

        public StackrOperation UnloadScene(string path) => RequestScene(path, load: false, LoadPriority.Normal);

        public StackrOperation Preload(SceneSet set)
        {
            if (set == null || !CheckSet(set)) return StackrOperation.AlreadyDone;
            var key = new PreloadKey(set);
            if (HolderCount(key) > 0) return StackrOperation.AlreadyDone;

            var goals = new List<(SceneEntry, Goal)>();
            Acquire(key, set, goals, set.m_priority);
            var operation = Enqueue(goals, null, set, null);
            operation.m_isPreload = true;
            return operation;
        }

        public StackrOperation Activate(SceneSet set)
        {
            var operation = Load(set);
            CancelPreload(set);
            return operation;
        }

        public StackrOperation CancelPreload(SceneSet set)
        {
            var key = set != null ? new PreloadKey(set) : null;
            if (HolderCount(key) == 0) return StackrOperation.AlreadyDone;

            var goals = new List<(SceneEntry, Goal)>();
            Release(key, goals);
            return Enqueue(goals, null, null, null);
        }

        public StackrOperation SwitchTo(SceneSet to, bool includePersistent = false, bool includePreloads = false)
        {
            if (to != null && !CheckSet(to)) return StackrOperation.AlreadyDone;
            var goals = new List<(SceneEntry, Goal)>();
            if (to != null)
            {
                Acquire(to, to, goals, to.m_priority);
                ConsumePreload(to);
                KeepOneUserReference(to);
            }

            var released = new List<SceneSet>();
            CollectHolders(skip: to, includePersistent, includePreloads);
            foreach (var holder in _holderScratch)
            {
                for (var count = UserCount(holder); count > 0; count--) Release(holder, goals);
                if (holder is SceneSet set && HolderCount(set) == 0) released.Add(set);
            }

            var operation = Enqueue(goals, to != null ? to.ActiveScene?.Path : null, to, null);
            operation.m_alsoReleased = released;
            return operation;
        }

        public StackrOperation UnloadAll(bool includePersistent = false) => SwitchTo(null, includePersistent, includePreloads: true);

        public StackrOperation Replace(IReadOnlyList<SceneSet> sets, IReadOnlyList<string> scenes, string activeScene = null)
        {
            CollectHolders(skip: null, includePersistent: false, includePreloads: false);
            var previous = new List<(object holder, int count)>();
            foreach (var holder in _holderScratch) previous.Add((holder, UserCount(holder)));

            var goals = new List<(SceneEntry, Goal)>();
            var loaded = new List<SceneSet>();
            foreach (var set in sets)
            {
                if (set == null || loaded.Contains(set) || !CheckSet(set)) continue;
                Acquire(set, set, goals, set.m_priority);
                ConsumePreload(set);
                loaded.Add(set);
            }
            foreach (var path in scenes)
            {
                if (!string.IsNullOrEmpty(path)) AcquirePaths(SceneKey.Get(path), new[] { path }, preload: false, goals, LoadPriority.Normal);
            }

            var released = new List<SceneSet>();
            foreach (var (holder, count) in previous)
            {
                for (var i = 0; i < count; i++) Release(holder, goals);
                if (holder is SceneSet set && HolderCount(set) == 0) released.Add(set);
            }
            foreach (var set in loaded) KeepOneUserReference(set);

            var first = loaded.Count > 0 ? loaded[0] : null;
            var active = !string.IsNullOrEmpty(activeScene) ? activeScene : first != null ? first.ActiveScene?.Path : null;
            var operation = Enqueue(goals, active, first, null);
            operation.m_alsoReleased = released;
            if (loaded.Count > 1) operation.m_alsoLoaded = loaded.GetRange(1, loaded.Count - 1);
            return operation;
        }

        public void GetUserSets(List<SceneSet> result)
        {
            result.Clear();
            foreach (var pair in _holders)
            {
                if (pair.Key is SceneSet set && pair.Value.UserCount > 0) result.Add(set);
            }
        }

        public int HolderCount(object holder) => holder != null && _holders.TryGetValue(holder, out var record) ? record.m_count : 0;

        public bool IsPreloaded(SceneSet set) => set != null && HolderCount(new PreloadKey(set)) > 0;

        public bool IsReady(SceneSet set)
        {
            if (set == null || !_holders.TryGetValue(set, out var record) || record.m_count <= 0) return false;
            foreach (var path in record.m_scenes)
            {
                if (!_entries.TryGetValue(path, out var entry) || entry.m_state != SceneState.Loaded) return false;
            }
            return true;
        }

        public void GetLoadedSets(List<SceneSet> result)
        {
            result.Clear();
            foreach (var pair in _holders)
            {
                if (pair.Key is SceneSet set) result.Add(set);
            }
        }

        public void GetLoadedScenes(List<string> result)
        {
            result.Clear();
            foreach (var pair in _holders)
            {
                if (pair.Key is SceneKey key) result.Add(key.m_path);
            }
        }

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

        public void GetEntries(List<(string path, SceneState state, int references)> result)
        {
            result.Clear();
            foreach (var entry in _order) result.Add((entry.m_path, entry.m_state, entry.m_references + entry.m_preloads));
        }

        public SceneGate Gate(string path, bool unload)
        {
            if (path == null || !_entries.TryGetValue(path, out var entry)) return SceneGate.Open;
            if (unload) entry.m_unloadGates++;
            else entry.m_readyGates++;
            return new SceneGate(entry, unload);
        }

        public void NotifyExternalUnload(string path)
        {
            if (path == null || !_entries.TryGetValue(path, out var entry)) return;
            if (entry.m_state != SceneState.Loaded) return;
            entry.m_state = SceneState.Unloaded;
        }

        #endregion


        #region Tools and Utilities

        private StackrOperation Request(SceneSet load, SceneSet unload, LoadPriority? priority)
        {
            if (load != null && !CheckSet(load)) load = null;
            if (unload != null && UserCount(unload) == 0)
            {
                Debug.LogWarning($"[Stackr] {unload.name} is not loaded through Stackr, nothing to unload.", unload);
                unload = null;
            }
            if (load == null && unload == null) return StackrOperation.AlreadyDone;

            var goals = new List<(SceneEntry, Goal)>();

            if (load != null)
            {
                Acquire(load, load, goals, priority ?? load.m_priority);
                ConsumePreload(load);
            }
            if (unload != null) Release(unload, goals);
            return Enqueue(goals, load != null ? load.ActiveScene?.Path : null, load, unload);
        }

        private StackrOperation RequestScene(string path, bool load, LoadPriority priority)
        {
            if (string.IsNullOrEmpty(path)) return StackrOperation.AlreadyDone;
            var key = SceneKey.Get(path);
            if (!load && HolderCount(key) == 0)
            {
                Debug.LogWarning($"[Stackr] {path} is not loaded through Stackr, nothing to unload.");
                return StackrOperation.AlreadyDone;
            }

            var goals = new List<(SceneEntry, Goal)>(1);
            if (load) AcquirePaths(key, new[] { path }, preload: false, goals, priority);
            else Release(key, goals);
            return Enqueue(goals, load ? path : null, null, null);
        }

        private void Acquire(object key, SceneSet set, List<(SceneEntry, Goal)> goals, LoadPriority priority)
        {
            if (_holders.TryGetValue(key, out var record))
            {
                AcquirePaths(key, record.m_scenes, record.m_preload, goals, priority);
                return;
            }
            set.CollectScenes(_sceneScratch);
            AcquirePaths(key, _sceneScratch.ToArray(), key is PreloadKey, goals, priority);
        }

        private void AcquirePaths(object key, string[] scenes, bool preload, List<(SceneEntry, Goal)> goals, LoadPriority priority)
        {
            if (!_holders.TryGetValue(key, out var record)) _holders[key] = record = new Holder { m_scenes = scenes, m_preload = preload };
            record.m_count++;
            foreach (var path in record.m_scenes) goals.Add((Hold(path, preload ? 0 : 1, preload ? 1 : 0, priority), preload ? Goal.Preload : Goal.Load));
        }

        private void Release(object key, List<(SceneEntry, Goal)> goals)
        {
            if (!_holders.TryGetValue(key, out var record)) return;
            record.m_count--;
            if (record.m_count <= 0) _holders.Remove(key);
            foreach (var path in record.m_scenes) goals.Add((Hold(path, record.m_preload ? 0 : -1, record.m_preload ? -1 : 0, LoadPriority.Low), Goal.Unload));
        }

        private void ConsumePreload(SceneSet set)
        {
            if (set == null) return;
            var key = new PreloadKey(set);
            if (HolderCount(key) == 0) return;

            var ignored = new List<(SceneEntry, Goal)>();
            while (HolderCount(key) > 0) Release(key, ignored);
        }

        private SceneEntry Hold(string path, int references, int preloads, LoadPriority priority)
        {
            if (!_entries.TryGetValue(path, out var entry))
            {
                entry = new SceneEntry(path, _backend.IsLoaded(path));
                _entries.Add(path, entry);
                _order.Add(entry);
            }

            var wasHeld = entry.m_references + entry.m_preloads > 0;
            entry.m_references = Mathf.Max(0, entry.m_references + references);
            entry.m_preloads = Mathf.Max(0, entry.m_preloads + preloads);
            if (references > 0 || preloads > 0)
            {
                entry.m_unloadAnnounced = false;
                entry.m_failed = entry.m_detached = false;
                entry.m_priority = wasHeld && entry.m_priority > priority ? entry.m_priority : priority;
            }
            return entry;
        }

        private int UserCount(object holder) => holder != null && _holders.TryGetValue(holder, out var record) ? record.UserCount : 0;

        private void KeepOneUserReference(SceneSet set)
        {
            var ignored = new List<(SceneEntry, Goal)>();
            for (var count = UserCount(set); count > 1; count--) Release(set, ignored);
        }

        private void CollectHolders(SceneSet skip, bool includePersistent, bool includePreloads)
        {
            _holderScratch.Clear();
            foreach (var pair in _holders)
            {
                if (ReferenceEquals(pair.Key, skip) || pair.Value.UserCount == 0) continue;
                if (!includePersistent && pair.Key is SceneSet { m_persistent: true }) continue;
                if (!includePreloads && pair.Key is PreloadKey) continue;
                _holderScratch.Add(pair.Key);
            }
        }

        private StackrOperation Enqueue(List<(SceneEntry entry, Goal goal)> goals, string activeScene, SceneSet set, SceneSet released)
        {
            var entries = new SceneEntry[goals.Count];
            var kinds = new Goal[goals.Count];
            for (var i = 0; i < goals.Count; i++)
            {
                entries[i] = goals[i].entry;
                kinds[i] = goals[i].goal;
            }

            var operation = new StackrOperation(entries, kinds, activeScene, set, released);
            _operations.Add(operation);
            UpdateBusy();
            return operation;
        }

        private bool CheckSet(SceneSet set)
        {
            set.CollectScenes(_sceneScratch);
            if (_sceneScratch.Count > 0) return true;
            Debug.LogWarning($"[Stackr] {set.name} has no scenes.", set);
            return false;
        }

        #endregion
    }
}
