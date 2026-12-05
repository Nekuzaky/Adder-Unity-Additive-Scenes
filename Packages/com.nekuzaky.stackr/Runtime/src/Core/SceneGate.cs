using System;

namespace Nekuzaky.Stackr
{
    /// <summary>
    /// Holds a scene back: its load does not count as done (and transitions stay covered) until every ready gate is
    /// released, and it does not unload until every unload gate is released. Get one from
    /// <see cref="Stackr.DelayReady"/> or <see cref="Stackr.DelayUnload"/>; release it once, with <see cref="Release"/>
    /// or <c>using</c>.
    /// </summary>
    public sealed class SceneGate : IDisposable
    {
        #region Public

        /// <summary>True once released (or if the scene was not tracked by Stackr).</summary>
        public bool IsReleased { get; private set; }

        #endregion


        #region Private and Protected

        private readonly SceneEntry _entry;
        private readonly bool _unload;

        internal static readonly SceneGate Open = new(null, false) { IsReleased = true };

        #endregion


        #region Main API

        internal SceneGate(SceneEntry entry, bool unload)
        {
            _entry = entry;
            _unload = unload;
        }

        /// <summary>Lets the scene go on. Calling it again does nothing.</summary>
        public void Release()
        {
            if (IsReleased) return;
            IsReleased = true;
            if (_unload) _entry.m_unloadGates = Math.Max(0, _entry.m_unloadGates - 1);
            else _entry.m_readyGates = Math.Max(0, _entry.m_readyGates - 1);
        }

        /// <summary>Same as <see cref="Release"/>.</summary>
        public void Dispose() => Release();

        #endregion
    }
}
