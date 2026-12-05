using System.Collections.Generic;
using UnityEngine;

namespace Nekuzaky.Stackr
{
    internal static class StreamingSystem
    {
        #region Public

        public static int ZoneCount => _zones.Count;

        public static int SourceCount => _sources.Count;

        public static IReadOnlyList<StreamingZone> Zones => _zones;

        public static bool IsOverMemoryBudget { get; private set; }

        internal static System.Func<long> MemoryProbe = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong;

        public static IReadOnlyList<StreamingSource> Sources => _sources;

        public static float DistanceToClosestSource(StreamingZone zone)
        {
            if (_sources.Count == 0) return float.PositiveInfinity;
            var bounds = zone.WorldBounds;
            var closest = float.MaxValue;
            for (var i = 0; i < _sources.Count; i++) closest = Mathf.Min(closest, bounds.SqrDistance(_sources[i].Position));
            return Mathf.Sqrt(closest);
        }

        #endregion


        #region Private and Protected

        private static readonly List<StreamingZone> _zones = new();
        private static readonly List<StreamingSource> _sources = new();

        private static readonly List<StreamingZone> _inRange = new();
        private static Vector3[] _positions = new Vector3[4];
        private static Vector3[] _predicted = new Vector3[4];
        private static readonly Unity.Profiling.ProfilerMarker _tickMarker = new("Stackr.Streaming");
        private static int _cursor;
        private static double _nextMemoryCheck;
        private const double MemoryCheckInterval = 0.5;
        private const float MemoryRelease = 0.9f;
        private const int PathSteps = 4;

        #endregion


        #region Unity API

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Clear();

        #endregion


        #region Main API

        public static void Clear()
        {
            _zones.Clear();
            _sources.Clear();
            _inRange.Clear();
            _cursor = 0;
            _nextMemoryCheck = 0;
            IsOverMemoryBudget = false;
        }

        public static void Register(StreamingZone zone)
        {
            if (!_zones.Contains(zone)) _zones.Add(zone);
        }

        public static void Unregister(StreamingZone zone)
        {
            _zones.Remove(zone);
            _inRange.Remove(zone);
        }

        public static void SetInRange(StreamingZone zone, bool inRange)
        {
            if (inRange)
            {
                if (!_inRange.Contains(zone)) _inRange.Add(zone);
            }
            else _inRange.Remove(zone);
        }

        public static void Register(StreamingSource source)
        {
            if (!_sources.Contains(source)) _sources.Add(source);
        }

        public static void Unregister(StreamingSource source) => _sources.Remove(source);

        public static void Tick(int budget, float deltaTime = 0f, int maxZones = 0)
        {
            if (_zones.Count == 0 || _sources.Count == 0) return;

            using (_tickMarker.Auto())
            {
                CacheSourcePositions(deltaTime);
                var count = Mathf.Min(Mathf.Max(1, budget), _zones.Count);
                for (var i = 0; i < count; i++)
                {
                    if (_cursor >= _zones.Count) _cursor = 0;
                    var zone = _zones[_cursor++];
                    zone.Evaluate(ClosestSqrDistance(zone.WorldBounds), maxZones);
                }
            }
        }

        public static void UpdateMemoryBudget(int budgetMB, bool force = false)
        {
            if (budgetMB <= 0)
            {
                IsOverMemoryBudget = false;
                return;
            }
            var now = StackrStats.Now;
            if (!force && now < _nextMemoryCheck) return;
            _nextMemoryCheck = now + MemoryCheckInterval;

            var budget = budgetMB * 1024L * 1024L;
            var used = MemoryProbe();
            if (used > budget) IsOverMemoryBudget = true;
            else if (used < budget * MemoryRelease) IsOverMemoryBudget = false;
            if (!IsOverMemoryBudget) return;

            var farthest = Farthest(null);
            if (farthest != null && farthest.LastSqrDistance > 0f) farthest.Evict();
        }

        public static bool Admit(StreamingZone zone, float sqrDistance, int maxZones)
        {
            if (IsOverMemoryBudget && sqrDistance > 0f)
            {
                var victim = Farthest(zone);
                if (victim == null || victim.LastSqrDistance <= sqrDistance) return false;
                victim.Evict();
                return true;
            }
            if (maxZones <= 0) return true;
            var inRange = 0;
            StreamingZone farthest = null;
            for (var i = 0; i < _inRange.Count; i++)
            {
                var other = _inRange[i];
                if (other == zone) continue;
                inRange++;
                if (farthest == null || other.LastSqrDistance > farthest.LastSqrDistance) farthest = other;
            }
            if (inRange < maxZones) return true;
            if (farthest == null || farthest.LastSqrDistance <= sqrDistance) return false;
            farthest.Evict();
            return true;
        }

        public static bool ShouldBeLoaded(bool loaded, float sqrDistance, float loadDistance, float unloadDistance)
        {
            var limit = loaded ? Mathf.Max(loadDistance, unloadDistance) : loadDistance;
            return sqrDistance <= limit * limit;
        }

        #endregion


        #region Tools and Utilities

        private static StreamingZone Farthest(StreamingZone skip)
        {
            StreamingZone farthest = null;
            for (var i = 0; i < _inRange.Count; i++)
            {
                var other = _inRange[i];
                if (other == skip) continue;
                if (farthest == null || other.LastSqrDistance > farthest.LastSqrDistance) farthest = other;
            }
            return farthest;
        }

        private static void CacheSourcePositions(float deltaTime)
        {
            if (_positions.Length < _sources.Count)
            {
                _positions = new Vector3[Mathf.NextPowerOfTwo(_sources.Count)];
                _predicted = new Vector3[_positions.Length];
            }
            for (var i = 0; i < _sources.Count; i++)
            {
                var source = _sources[i];
                source.Sample(deltaTime);
                _positions[i] = source.Position;
                _predicted[i] = source.PredictedPosition;
            }
        }

        private static float ClosestSqrDistance(Bounds bounds)
        {
            var closest = float.MaxValue;
            for (var i = 0; i < _sources.Count; i++)
            {
                for (var step = 0; step <= PathSteps; step++)
                {
                    var point = Vector3.LerpUnclamped(_positions[i], _predicted[i], step / (float)PathSteps);
                    var distance = bounds.SqrDistance(point);
                    if (distance < closest) closest = distance;
                    if (_positions[i] == _predicted[i]) break;
                }
            }
            return closest;
        }

        #endregion
    }
}
