using System;
using UnityEngine;

namespace Nekuzaky.Adder
{
    /// <summary>
    /// A request made to Adder: load, unload or switch scene sets. Yield it in a coroutine, await
    /// <see cref="Completed"/>, or poll <see cref="Progress"/> for a loading bar.
    /// </summary>
    public sealed class AdderOperation : CustomYieldInstruction
    {
        #region Public

        /// <summary>True once every scene of the request is loaded or unloaded, or the request was overridden by a later one.</summary>
        public bool IsDone { get; private set; }

        /// <summary>Seconds from the request to its completion (or until now while it runs).</summary>
        public float Duration => (float)((IsDone ? _completedAt : AdderStats.Now) - StartedAt);

        /// <summary>True if a scene could not be loaded (missing, or not in the build).</summary>
        public bool HasFailed { get; private set; }

        /// <summary>From 0 to 1.</summary>
        public float Progress => IsDone ? 1f : ComputeProgress();

        /// <summary>Raised once, when the operation is done. Subscribing to a done operation calls the handler right away.</summary>
        public event Action<AdderOperation> Completed
        {
            add
            {
                if (IsDone) value?.Invoke(this);
                else _completed += value;
            }
            remove => _completed -= value;
        }

        public override bool keepWaiting => !IsDone;

        #endregion


        #region Private and Protected

        private readonly SceneEntry[] _entries;
        private readonly bool[] _loads;
        private readonly string _activeScene;
        private Action<AdderOperation> _completed;
        private double _completedAt;

        internal static readonly AdderOperation AlreadyDone = Done();

        #endregion


        #region Main API

        internal AdderOperation(SceneEntry[] entries, bool[] loads, string activeScene)
        {
            _entries = entries;
            _loads = loads;
            _activeScene = activeScene;
            StartedAt = AdderStats.Now;
        }

        internal string ActiveScene => _activeScene;

        internal double StartedAt { get; }

        /// <summary>True when every scene reached its goal, or no longer wants it because a later request changed it.</summary>
        internal bool IsSatisfied()
        {
            for (var i = 0; i < _entries.Length; i++)
            {
                if (!IsGoalReached(_entries[i], _loads[i])) return false;
            }
            return true;
        }

        internal void Complete()
        {
            if (IsDone) return;
            for (var i = 0; i < _entries.Length; i++) HasFailed |= _entries[i].m_failed && _loads[i];
            IsDone = true;
            _completedAt = AdderStats.Now;
            var handler = _completed;
            _completed = null;
            handler?.Invoke(this);
        }

        #endregion


        #region Tools and Utilities

        private static bool IsGoalReached(SceneEntry entry, bool load)
        {
            if (entry.m_failed || entry.m_detached) return true;
            if (!entry.IsStable) return false;
            if ((entry.m_state == SceneState.Loaded) == load) return true;

            // A later request changed what this scene should be: this one is over.
            return entry.IsWanted != load;
        }

        private float ComputeProgress()
        {
            if (_entries.Length == 0) return 0f;
            var sum = 0f;
            for (var i = 0; i < _entries.Length; i++) sum += _entries[i].ProgressTowards(_loads[i]);
            return sum / _entries.Length;
        }

        private static AdderOperation Done()
        {
            var operation = new AdderOperation(Array.Empty<SceneEntry>(), Array.Empty<bool>(), null);
            operation.IsDone = true;
            operation._completedAt = operation.StartedAt;
            return operation;
        }

        #endregion
    }
}
