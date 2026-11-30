using System;
using System.Collections.Generic;

namespace Nekuzaky.Adder.Tests
{
    /// <summary>
    /// A scene backend that only records what it is asked. Loads and unloads finish when the test says so,
    /// so every test controls time exactly.
    /// </summary>
    internal sealed class FakeBackend : IPreloadSceneBackend
    {
        #region Public

        public readonly HashSet<string> m_loaded = new();
        public readonly List<string> m_log = new();
        public readonly List<FakeHandle> m_pending = new();
        public readonly HashSet<string> m_missing = new();
        public string m_active;
        public int m_cleanups;
        public int m_peakLoaded;

        /// <summary>Loads asked for a scene already loaded: Adder should never do it.</summary>
        public int m_doubleLoads;

        /// <summary>Scenes loaded by something other than Adder (the boot scene).</summary>
        public int m_external = 1;

        public int LoadedSceneCount => m_loaded.Count + m_external;

        #endregion


        #region Main API

        public bool IsLoaded(string path) => m_loaded.Contains(path);

        public ISceneHandle Load(string path)
        {
            if (m_missing.Contains(path)) return null;
            if (m_loaded.Contains(path)) m_doubleLoads++;
            m_log.Add("load " + path);
            return Start(() =>
            {
                m_loaded.Add(path);
                m_peakLoaded = Math.Max(m_peakLoaded, m_loaded.Count);
            });
        }

        public IPreloadHandle Preload(string path)
        {
            if (m_missing.Contains(path)) return null;
            m_log.Add("preload " + path);
            var handle = new FakeHandle(() =>
            {
                m_loaded.Add(path);
                m_peakLoaded = Math.Max(m_peakLoaded, m_loaded.Count);
            }, preload: true);
            m_pending.Add(handle);
            return handle;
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

        /// <summary>Finishes every load and unload in flight. Preloads stop when ready, until activated.</summary>
        public void CompleteAll()
        {
            var pending = m_pending.ToArray();
            m_pending.Clear();
            foreach (var handle in pending)
            {
                handle.Complete();
                if (!handle.IsDone) m_pending.Add(handle);
            }
        }

        /// <summary>Finishes each handle in flight with the given chance, in a random order: async loads finish out of order.</summary>
        public void CompleteSome(Random random, double chance)
        {
            var pending = m_pending.ToArray();
            m_pending.Clear();
            foreach (var handle in pending)
            {
                if (random.NextDouble() < chance) handle.Complete();
                if (!handle.IsDone) m_pending.Add(handle);
            }
        }

        /// <summary>Handles still running: preloads waiting for activation are not counted.</summary>
        public int Running => m_pending.FindAll(handle => !handle.IsReady || handle.Activated).Count;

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

    internal sealed class FakeHandle : IPreloadHandle
    {
        #region Public

        public bool IsDone { get; private set; }

        public float Progress { get; set; }

        public bool IsReady { get; private set; }

        public bool Activated { get; private set; }

        #endregion


        #region Private and Protected

        private readonly Action _onComplete;
        private readonly bool _preload;

        #endregion


        #region Main API

        public FakeHandle(Action onComplete, bool preload = false)
        {
            _onComplete = onComplete;
            _preload = preload;
        }

        public void Activate() => Activated = true;

        /// <summary>Finishes the operation, or for a preload not activated yet, brings it to ready.</summary>
        public void Complete()
        {
            if (IsDone) return;
            if (_preload && !Activated)
            {
                IsReady = true;
                Progress = 0.9f;
                return;
            }
            IsDone = true;
            Progress = 1f;
            _onComplete();
        }

        #endregion
    }
}
