using System;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Nekuzaky.Adder
{
    /// <summary>
    /// A request made to Adder: load, unload, preload or switch scene sets. Yield it in a coroutine, <c>await</c> it,
    /// subscribe to <see cref="Completed"/>, or poll <see cref="Progress"/> for a loading bar.
    /// </summary>
    public sealed class AdderOperation : CustomYieldInstruction
    {
        #region Public

        /// <summary>True once every scene of the request reached its goal, or a later request changed that goal.</summary>
        public bool IsDone { get; private set; }

        /// <summary>Seconds from the request to its completion (or until now while it runs).</summary>
        public float Duration => (float)((IsDone ? _completedAt : AdderStats.Now) - StartedAt);

        /// <summary>True if a scene could not be loaded (missing, or not in the build).</summary>
        public bool HasFailed { get; private set; }

        /// <summary>From 0 to 1.</summary>
        public float Progress => IsDone ? 1f : ComputeProgress();

        /// <summary>The set this request loads (or preloads), if any.</summary>
        public SceneSet Set { get; }

        /// <summary>The set this request unloads, if any.</summary>
        public SceneSet ReleasedSet { get; }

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
        private readonly Goal[] _goals;
        private readonly string _activeScene;
        private Action<AdderOperation> _completed;
        private double _completedAt;

        internal static readonly AdderOperation AlreadyDone = Done();

        #endregion


        #region Main API

        internal AdderOperation(SceneEntry[] entries, Goal[] goals, string activeScene, SceneSet set = null, SceneSet releasedSet = null)
        {
            _entries = entries;
            _goals = goals;
            _activeScene = activeScene;
            Set = set;
            ReleasedSet = releasedSet;
            StartedAt = AdderStats.Now;
        }

        internal string ActiveScene => _activeScene;

        internal double StartedAt { get; }

        /// <summary>Lets you write <c>await Adder.Load(set);</c>. Continues on the main thread, in Adder's update.</summary>
        public Awaiter GetAwaiter() => new(this);

        /// <summary>True when every scene reached its goal, or no longer wants it because a later request changed it.</summary>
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
            for (var i = 0; i < _entries.Length; i++) HasFailed |= _entries[i].m_failed && _goals[i] != Goal.Unload;
            IsDone = true;
            _completedAt = AdderStats.Now;
            var handler = _completed;
            _completed = null;
            handler?.Invoke(this);
        }

        public readonly struct Awaiter : INotifyCompletion
        {
            private readonly AdderOperation _operation;

            public Awaiter(AdderOperation operation) => _operation = operation;

            public bool IsCompleted => _operation.IsDone;

            public void OnCompleted(Action continuation) => _operation.Completed += _ => continuation();

            public AdderOperation GetResult() => _operation;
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
                case Goal.Load: return entry.m_state == SceneState.Loaded || target != SceneState.Loaded;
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

        private static AdderOperation Done()
        {
            var operation = new AdderOperation(Array.Empty<SceneEntry>(), Array.Empty<Goal>(), null);
            operation.IsDone = true;
            operation._completedAt = operation.StartedAt;
            return operation;
        }

        #endregion
    }
}
