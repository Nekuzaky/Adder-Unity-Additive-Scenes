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
    internal sealed partial class SceneDirector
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
        public event Action<string> SceneUnloading;
        public event Action<string> SceneUnloaded;
        public event Action<SceneSet> SetLoaded;
        public event Action<SceneSet> SetUnloaded;
        public event Action<bool> BusyChanged;

        #endregion


        #region Private and Protected

        /// <summary>What a holder (a set, a preloaded set, a single scene) took, so releasing gives back exactly that.</summary>
        private sealed class Holder
        {
            public int m_count;
            public string[] m_scenes;
            public bool m_preload;
        }

        /// <summary>Holder key of a preloaded set, distinct from the set loaded for real.</summary>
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
        private readonly List<AdderOperation> _operations = new();
        private readonly List<AdderOperation> _finished = new();
        private readonly Dictionary<object, Holder> _holders = new();
        private readonly List<object> _holderScratch = new();
        private readonly List<string> _sceneScratch = new();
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

        public AdderOperation Load(SceneSet set, LoadPriority? priority = null) => Request(load: set, unload: null, priority);

        public AdderOperation Unload(SceneSet set) => Request(load: null, unload: set, null);

        public AdderOperation Switch(SceneSet from, SceneSet to, LoadPriority? priority = null) => Request(load: to, unload: from, priority);

        public AdderOperation LoadScene(string path, LoadPriority priority = LoadPriority.Normal) => RequestScene(path, load: true, priority);

        public AdderOperation UnloadScene(string path) => RequestScene(path, load: false, LoadPriority.Normal);

        /// <summary>Loads the set's scenes into memory without activating them. <see cref="Activate"/> then makes them appear almost at once.</summary>
        public AdderOperation Preload(SceneSet set)
        {
            if (set == null || !CheckSet(set)) return AdderOperation.AlreadyDone;
            var key = new PreloadKey(set);
            if (HolderCount(key) > 0) return AdderOperation.AlreadyDone;

            var goals = new List<(SceneEntry, Goal)>();
            Acquire(key, set, goals, set.m_priority);
            return Enqueue(goals, null, set, null);
        }

        /// <summary>Loads a preloaded set for real (activates it) and drops the preload.</summary>
        public AdderOperation Activate(SceneSet set)
        {
            var operation = Load(set);
            CancelPreload(set);
            return operation;
        }

        /// <summary>Drops a preload. Scenes nothing else wants are activated, then unloaded (Unity cannot cancel a load).</summary>
        public AdderOperation CancelPreload(SceneSet set)
        {
            var key = set != null ? new PreloadKey(set) : null;
            if (HolderCount(key) == 0) return AdderOperation.AlreadyDone;

            var goals = new List<(SceneEntry, Goal)>();
            Release(key, goals);
            return Enqueue(goals, null, null, null);
        }

        /// <summary>Releases every set and scene held through Adder, persistent sets only if asked, then loads <paramref name="to"/>.</summary>
        public AdderOperation SwitchTo(SceneSet to, bool includePersistent = false, bool includePreloads = false)
        {
            if (to != null && !CheckSet(to)) return AdderOperation.AlreadyDone;
            CollectHolders(skip: to, includePersistent, includePreloads);

            var goals = new List<(SceneEntry, Goal)>();
            if (to != null) Acquire(to, to, goals, to.m_priority);
            foreach (var holder in _holderScratch)
            {
                while (HolderCount(holder) > 0) Release(holder, goals);
            }
            return Enqueue(goals, to != null ? to.ActiveScene?.Path : null, to, null);
        }

        public AdderOperation UnloadAll(bool includePersistent = false) => SwitchTo(null, includePersistent, includePreloads: true);

        /// <summary>Makes the loaded sets and single scenes exactly these (persistent sets and preloads stay). What both share does not move.</summary>
        public AdderOperation Replace(IReadOnlyList<SceneSet> sets, IReadOnlyList<string> scenes)
        {
            CollectHolders(skip: null, includePersistent: false, includePreloads: false);
            var previous = new List<(object holder, int count)>();
            foreach (var holder in _holderScratch) previous.Add((holder, HolderCount(holder)));

            var goals = new List<(SceneEntry, Goal)>();
            foreach (var set in sets)
            {
                if (set != null && CheckSet(set)) Acquire(set, set, goals, set.m_priority);
            }
            foreach (var path in scenes)
            {
                if (!string.IsNullOrEmpty(path)) AcquirePaths(SceneKey.Get(path), new[] { path }, preload: false, goals, LoadPriority.Normal);
            }
            foreach (var (holder, count) in previous)
            {
                for (var i = 0; i < count; i++) Release(holder, goals);
            }
            var first = sets.Count > 0 ? sets[0] : null;
            return Enqueue(goals, first != null ? first.ActiveScene?.Path : null, first, null);
        }

        /// <summary>How many times the set (or a single scene key) is held loaded through Adder.</summary>
        public int HolderCount(object holder) => holder != null && _holders.TryGetValue(holder, out var record) ? record.m_count : 0;

        public bool IsPreloaded(SceneSet set) => set != null && HolderCount(new PreloadKey(set)) > 0;

        /// <summary>True if the set is held and every scene its load took (includes too) is loaded.</summary>
        public bool IsReady(SceneSet set)
        {
            if (set == null || !_holders.TryGetValue(set, out var record) || record.m_count <= 0) return false;
            foreach (var path in record.m_scenes)
            {
                if (!_entries.TryGetValue(path, out var entry) || entry.m_state != SceneState.Loaded) return false;
            }
            return true;
        }

        /// <summary>Every set loaded through Adder (not the preloads), for saves and tools.</summary>
        public void GetLoadedSets(List<SceneSet> result)
        {
            result.Clear();
            foreach (var pair in _holders)
            {
                if (pair.Key is SceneSet set) result.Add(set);
            }
        }

        /// <summary>Every single scene loaded with <see cref="LoadScene"/>, for saves and tools.</summary>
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

        /// <summary>Copies what the director tracks, for tools and debug views.</summary>
        public void GetEntries(List<(string path, SceneState state, int references)> result)
        {
            result.Clear();
            foreach (var entry in _order) result.Add((entry.m_path, entry.m_state, entry.m_references + entry.m_preloads));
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

        private AdderOperation Request(SceneSet load, SceneSet unload, LoadPriority? priority)
        {
            if (load != null && !CheckSet(load)) load = null;
            if (unload != null && HolderCount(unload) == 0)
            {
                Debug.LogWarning($"[Adder] {unload.name} is not loaded through Adder, nothing to unload.", unload);
                unload = null;
            }
            if (load == null && unload == null) return AdderOperation.AlreadyDone;

            var goals = new List<(SceneEntry, Goal)>();

            // Take the new scenes before releasing the old ones: a scene in both sets never moves.
            if (load != null) Acquire(load, load, goals, priority ?? load.m_priority);
            if (unload != null) Release(unload, goals);
            return Enqueue(goals, load != null ? load.ActiveScene?.Path : null, load, unload);
        }

        private AdderOperation RequestScene(string path, bool load, LoadPriority priority)
        {
            if (string.IsNullOrEmpty(path)) return AdderOperation.AlreadyDone;
            var key = SceneKey.Get(path);
            if (!load && HolderCount(key) == 0)
            {
                Debug.LogWarning($"[Adder] {path} is not loaded through Adder, nothing to unload.");
                return AdderOperation.AlreadyDone;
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
                entry.m_failed = entry.m_detached = false;
                entry.m_priority = wasHeld && entry.m_priority > priority ? entry.m_priority : priority;
            }
            return entry;
        }

        private void CollectHolders(SceneSet skip, bool includePersistent, bool includePreloads)
        {
            _holderScratch.Clear();
            foreach (var pair in _holders)
            {
                if (ReferenceEquals(pair.Key, skip)) continue;
                if (!includePersistent && pair.Key is SceneSet { m_persistent: true }) continue;
                if (!includePreloads && pair.Key is PreloadKey) continue;
                _holderScratch.Add(pair.Key);
            }
        }

        private AdderOperation Enqueue(List<(SceneEntry entry, Goal goal)> goals, string activeScene, SceneSet set, SceneSet released)
        {
            var entries = new SceneEntry[goals.Count];
            var kinds = new Goal[goals.Count];
            for (var i = 0; i < goals.Count; i++)
            {
                entries[i] = goals[i].entry;
                kinds[i] = goals[i].goal;
            }

            var operation = new AdderOperation(entries, kinds, activeScene, set, released);
            _operations.Add(operation);
            UpdateBusy();
            return operation;
        }

        private bool CheckSet(SceneSet set)
        {
            set.CollectScenes(_sceneScratch);
            if (_sceneScratch.Count > 0) return true;
            Debug.LogWarning($"[Adder] {set.name} has no scenes.", set);
            return false;
        }

        #endregion
    }
}
