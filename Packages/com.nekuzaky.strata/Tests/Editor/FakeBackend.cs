using System;
using System.Collections.Generic;

namespace Nekuzaky.Strata.Tests
{
    /// <summary>
    /// A scene backend that only records what it is asked. Loads and unloads finish when the test says so,
    /// so every test controls time exactly.
    /// </summary>
    internal sealed class FakeBackend : ISceneBackend
    {
        #region Public

        public readonly HashSet<string> m_loaded = new();
        public readonly List<string> m_log = new();
        public readonly List<FakeHandle> m_pending = new();
        public readonly HashSet<string> m_missing = new();
        public string m_active;
        public int m_cleanups;
        public int m_peakLoaded;

        /// <summary>Scenes loaded by something other than Strata (the boot scene).</summary>
        public int m_external = 1;

        public int LoadedSceneCount => m_loaded.Count + m_external;

        #endregion


        #region Main API

        public bool IsLoaded(string path) => m_loaded.Contains(path);

        public ISceneHandle Load(string path)
        {
            if (m_missing.Contains(path)) return null;
            m_log.Add("load " + path);
            return Start(() =>
            {
                m_loaded.Add(path);
                m_peakLoaded = Math.Max(m_peakLoaded, m_loaded.Count);
            });
        }

        public ISceneHandle Unload(string path)
        {
            if (!m_loaded.Contains(path)) return null;
            m_log.Add("unload " + path);
            return Start(() => m_loaded.Remove(path));
        }

        public bool SetActive(string path)
        {
            m_active = path;
            return true;
        }

        public ISceneHandle UnloadUnusedAssets()
        {
            m_cleanups++;
            m_log.Add("cleanup");
            return Start(() => { });
        }

        /// <summary>Finishes every load and unload in flight.</summary>
        public void CompleteAll()
        {
            var pending = m_pending.ToArray();
            m_pending.Clear();
            foreach (var handle in pending) handle.Complete();
        }

        #endregion


        #region Tools and Utilities

        private FakeHandle Start(Action onComplete)
        {
            var handle = new FakeHandle(onComplete);
            m_pending.Add(handle);
            return handle;
        }

        #endregion
    }

    internal sealed class FakeHandle : ISceneHandle
    {
        #region Public

        public bool IsDone { get; private set; }

        public float Progress { get; set; }

        #endregion


        #region Private and Protected

        private readonly Action _onComplete;

        #endregion


        #region Main API

        public FakeHandle(Action onComplete) => _onComplete = onComplete;

        public void Complete()
        {
            if (IsDone) return;
            IsDone = true;
            Progress = 1f;
            _onComplete();
        }

        #endregion
    }
}
