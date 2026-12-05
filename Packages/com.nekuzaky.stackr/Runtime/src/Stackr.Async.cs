using System;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Stackr
{
    public static partial class Stackr
    {
        #region Public

        /// <summary>True while streaming holds zones back because memory is over the budget of the settings.</summary>
        public static bool IsOverMemoryBudget => StreamingSystem.IsOverMemoryBudget;

        #endregion


        #region Main API

        /// <summary>
        /// Keeps the requests that load <paramref name="scene"/> from finishing, and transitions covered, until the
        /// gate is released: call it in <c>Awake</c> to finish a procedural build, a warm-up or a download first.
        /// </summary>
        public static SceneGate DelayReady(Scene scene) => _director != null ? _director.Gate(scene.path, unload: false) : SceneGate.Open;

        /// <summary>
        /// Keeps <paramref name="scene"/> loaded once Stackr wants it gone, until the gate is released: call it from
        /// <see cref="SceneUnloading"/> to save, fade the music out or send a last message first.
        /// </summary>
        public static SceneGate DelayUnload(Scene scene) => _director != null ? _director.Gate(scene.path, unload: true) : SceneGate.Open;

        /// <summary>
        /// The operation as a Unity <see cref="Awaitable{T}"/>. Cancelling <paramref name="token"/> stops the wait
        /// (with an <see cref="OperationCanceledException"/>), not the load: unload the set to undo it.
        /// </summary>
        public static Awaitable<StackrOperation> AsAwaitable(this StackrOperation operation, CancellationToken token = default)
        {
            var source = new AwaitableCompletionSource<StackrOperation>();
            if (operation == null || operation.IsDone)
            {
                source.SetResult(operation);
                return source.Awaitable;
            }

            var registration = default(CancellationTokenRegistration);
            Action<StackrOperation> done = null;
            done = finished =>
            {
                registration.Dispose();
                source.TrySetResult(finished);
            };
            operation.Completed += done;
            if (token.CanBeCanceled)
            {
                registration = token.Register(() =>
                {
                    operation.Completed -= done;
                    source.TrySetCanceled();
                });
            }
            return source.Awaitable;
        }

        /// <summary>Waits for the operation, giving up after <paramref name="seconds"/> of real time with a <see cref="TimeoutException"/>. The load goes on.</summary>
        public static async Awaitable<StackrOperation> WithTimeout(this StackrOperation operation, float seconds, CancellationToken token = default)
        {
            var end = Time.realtimeSinceStartupAsDouble + seconds;
            while (operation != null && !operation.IsDone)
            {
                token.ThrowIfCancellationRequested();
                if (Time.realtimeSinceStartupAsDouble >= end) throw new TimeoutException($"[Stackr] The request was not done after {seconds} s.");
                await Awaitable.NextFrameAsync(token);
            }
            return operation;
        }

        #endregion
    }
}
