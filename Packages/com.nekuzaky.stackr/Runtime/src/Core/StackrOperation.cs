using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Nekuzaky.Stackr
{
    /// <summary>
    /// A request made to Stackr: load, unload, preload or switch scene sets. Yield it in a coroutine, <c>await</c> it,
    /// subscribe to <see cref="Completed"/>, or poll <see cref="Progress"/> for a loading bar.
    /// </summary>
    public sealed class StackrOperation : CustomYieldInstruction
    {
        #region Public

        /// <summary>True once every scene of the request reached its goal, or a later request changed that goal.</summary>
        public bool IsDone { get; private set; }

        /// <summary>Seconds from the request to its completion (or until now while it runs).</summary>
        public float Duration => (float)((IsDone ? _completedAt : StackrStats.Now) - StartedAt);

        /// <summary>True if a scene could not be loaded (missing, or not in the build).</summary>
        public bool HasFailed { get; private set; }

        /// <summary>The scenes that could not be loaded, once the operation is done.</summary>
        public IReadOnlyList<string> FailedScenes => _failedScenes ?? (IReadOnlyList<string>)Array.Empty<string>();

        /// <summary>From 0 to 1.</summary>
        public float Progress => IsDone ? 1f : ComputeProgress();

        /// <summary>The set this request loads (or preloads), if any.</summary>
        public SceneSet Set { get; }

        /// <summary>The set this request unloads, if any.</summary>
        public SceneSet ReleasedSet { get; }

        /// <summary>Raised once, when the operation is done. Subscribing to a done operation calls the handler right away.</summary>
        public event Action<StackrOperation> Completed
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

        internal bool m_isPreload;
        internal List<SceneSet> m_alsoLoaded;
        internal List<SceneSet> m_alsoReleased;

        private readonly SceneEntry[] _entries;
        private readonly Goal[] _goals;
        private readonly string _activeScene;
        private Action<StackrOperation> _completed;
        private double _completedAt;
        private List<string> _failedScenes;

        internal static readonly StackrOperation AlreadyDone = Done();

        #endregion


        #region Main API

        internal StackrOperation(SceneEntry[] entries, Goal[] goals, string activeScene, SceneSet set = null, SceneSet releasedSet = null)
        {
            _entries = entries;
            _goals = goals;
            _activeScene = activeScene;
            Set = set;
            ReleasedSet = releasedSet;
            StartedAt = StackrStats.Now;
        }

        internal string ActiveScene => _activeScene;

        internal double StartedAt { get; }

        /// <summary>Lets you write <c>await Stackr.Load(set);</c>. Continues on the main thread, in Stackr's update.</summary>
        public Awaiter GetAwaiter() => new(this);

        internal bool IsSatisfied()
        {
            for (var i = 0; i < _entries.Length; i++)
            {
                if (!IsGoalReached(_entries[i], _goals[i])) return false;
            }
            return true;
        }

        internal void Complete()
        {
            if (IsDone) return;
            for (var i = 0; i < _entries.Length; i++)
            {
                if (!_entries[i].m_failed || _goals[i] == Goal.Unload) continue;
                HasFailed = true;
                _failedScenes ??= new List<string>();
                if (!_failedScenes.Contains(_entries[i].m_path)) _failedScenes.Add(_entries[i].m_path);
            }
            IsDone = true;
            _completedAt = StackrStats.Now;
            var handler = _completed;
            _completed = null;
            if (handler == null) return;

            foreach (Action<StackrOperation> subscriber in handler.GetInvocationList())
            {
                try
                {
                    subscriber(this);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        public readonly struct Awaiter : INotifyCompletion
        {
            private readonly StackrOperation _operation;

            public Awaiter(StackrOperation operation) => _operation = operation;

            public bool IsCompleted => _operation.IsDone;

            public void OnCompleted(Action continuation) => _operation.Completed += _ => continuation();

            public StackrOperation GetResult() => _operation;
        }

        #endregion


        #region Tools and Utilities

        private static bool IsGoalReached(SceneEntry entry, Goal goal)
        {
            if (entry.m_failed || entry.m_detached) return true;
            if (!entry.IsStable) return false;

            var target = entry.Target;
            switch (goal)
            {
                case Goal.Load: return (entry.m_state == SceneState.Loaded && entry.m_readyGates == 0) || target != SceneState.Loaded;
                case Goal.Preload: return entry.m_state != SceneState.Unloaded || target == SceneState.Unloaded;
                default: return entry.m_state == SceneState.Unloaded || target != SceneState.Unloaded;
            }
        }

        private float ComputeProgress()
        {
            if (_entries.Length == 0) return 0f;
            var sum = 0f;
            for (var i = 0; i < _entries.Length; i++) sum += _entries[i].ProgressTowards(_goals[i]);
            return sum / _entries.Length;
        }

        private static StackrOperation Done()
        {
            var operation = new StackrOperation(Array.Empty<SceneEntry>(), Array.Empty<Goal>(), null);
            operation.IsDone = true;
            operation._completedAt = operation.StartedAt;
            return operation;
        }

        #endregion
    }
}
