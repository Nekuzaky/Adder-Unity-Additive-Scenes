using System.Collections.Generic;
using UnityEngine;

namespace Nekuzaky.Stackr
{
    /// <summary>What happened to a scene, for the event log.</summary>
    public enum StackrEventKind
    {
        /// <summary>A scene finished loading.</summary>
        Loaded,

        /// <summary>A scene finished unloading.</summary>
        Unloaded,

        /// <summary>A scene could not be loaded.</summary>
        Failed,

        /// <summary>Unused assets were released.</summary>
        Cleanup,

        /// <summary>The light probes of the loaded scenes were merged.</summary>
        LightProbes,
    }

    /// <summary>One entry of the event log: a scene loaded or unloaded, a failure, an asset cleanup.</summary>
    public readonly struct StackrEvent
    {
        #region Public

        /// <summary>When it finished, in <c>Time.realtimeSinceStartupAsDouble</c> seconds.</summary>
        public readonly double m_time;
        /// <summary>What happened.</summary>
        public readonly StackrEventKind m_kind;

        /// <summary>The scene's path, null for a cleanup or a light probe merge.</summary>
        public readonly string m_path;

        /// <summary>How long it took, in milliseconds.</summary>
        public readonly float m_milliseconds;

        #endregion


        #region Main API

        /// <summary>An entry of the log.</summary>
        public StackrEvent(double time, StackrEventKind kind, string path, float milliseconds)
        {
            m_time = time;
            m_kind = kind;
            m_path = path;
            m_milliseconds = milliseconds;
        }

        #endregion
    }

    /// <summary>
    /// Counters and the recent event log of the scheduler, shown in the Live tab of Stackr Studio. Recording
    /// allocates nothing: the log is a fixed ring of <see cref="LogCapacity"/> entries.
    /// </summary>
    public sealed class StackrStats
    {
        #region Public

        /// <summary>The number of events the log keeps.</summary>
        public const int LogCapacity = 64;

        /// <summary>Scenes loaded since the start.</summary>
        public int Loads { get; private set; }
        /// <summary>Scenes unloaded since the start.</summary>
        public int Unloads { get; private set; }
        /// <summary>Scenes that could not be loaded.</summary>
        public int Failures { get; private set; }
        /// <summary>Times unused assets were released.</summary>
        public int Cleanups { get; private set; }

        /// <summary>Light probe merges started (<see cref="StackrSettings.m_mergeLightProbes"/>).</summary>
        public int LightProbeMerges { get; private set; }

        /// <summary>Most scenes held loaded through Stackr at the same time.</summary>
        public int PeakLoaded { get; private set; }

        /// <summary>Duration of the last scene load, in milliseconds.</summary>
        public float LastLoadMilliseconds { get; private set; }

        /// <summary>Average duration of a scene load, in milliseconds.</summary>
        public float AverageLoadMilliseconds => Loads == 0 ? 0f : (float)(_totalLoadMilliseconds / Loads);

        /// <summary>Duration of the last completed request (load, unload or switch), in milliseconds.</summary>
        public float LastRequestMilliseconds { get; private set; }

        /// <summary>Duration of the last <c>Resources.UnloadUnusedAssets</c>, in milliseconds.</summary>
        public float LastCleanupMilliseconds { get; private set; }

        #endregion


        #region Private and Protected

        private readonly StackrEvent[] _log = new StackrEvent[LogCapacity];
        private int _logStart;
        private int _logCount;
        private double _totalLoadMilliseconds;

        #endregion


        #region Main API

        /// <summary>Copies the log, newest first.</summary>
        public void CopyLog(List<StackrEvent> result)
        {
            result.Clear();
            for (var i = _logCount - 1; i >= 0; i--) result.Add(_log[(_logStart + i) % LogCapacity]);
        }

        internal static double Now => Time.realtimeSinceStartupAsDouble;

        internal void RecordLoad(string path, double startedAt, int loadedCount)
        {
            var milliseconds = Milliseconds(startedAt);
            Loads++;
            _totalLoadMilliseconds += milliseconds;
            LastLoadMilliseconds = milliseconds;
            PeakLoaded = Mathf.Max(PeakLoaded, loadedCount);
            Log(StackrEventKind.Loaded, path, milliseconds);
        }

        internal void RecordUnload(string path, double startedAt)
        {
            Unloads++;
            Log(StackrEventKind.Unloaded, path, Milliseconds(startedAt));
        }

        internal void RecordFailure(string path)
        {
            Failures++;
            Log(StackrEventKind.Failed, path, 0f);
        }

        internal void RecordCleanup(double startedAt)
        {
            Cleanups++;
            LastCleanupMilliseconds = Milliseconds(startedAt);
            Log(StackrEventKind.Cleanup, null, LastCleanupMilliseconds);
        }

        internal void RecordLightProbes()
        {
            LightProbeMerges++;
            Log(StackrEventKind.LightProbes, null, 0f);
        }

        internal void RecordRequest(double startedAt) => LastRequestMilliseconds = Milliseconds(startedAt);

        #endregion


        #region Tools and Utilities

        private void Log(StackrEventKind kind, string path, float milliseconds)
        {
            var index = (_logStart + _logCount) % LogCapacity;
            _log[index] = new StackrEvent(Now, kind, path, milliseconds);
            if (_logCount < LogCapacity) _logCount++;
            else _logStart = (_logStart + 1) % LogCapacity;
        }

        private static float Milliseconds(double startedAt) => (float)((Now - startedAt) * 1000.0);

        #endregion
    }
}
