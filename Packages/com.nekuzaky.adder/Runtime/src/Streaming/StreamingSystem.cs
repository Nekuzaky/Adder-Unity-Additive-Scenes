using System.Collections.Generic;
using UnityEngine;

namespace Nekuzaky.Adder
{
    /// <summary>
    /// Decides which <see cref="StreamingZone"/>s are in range of a <see cref="StreamingSource"/>. Zones are
    /// checked in turn, a fixed number per frame, with plain box distances: no physics, no allocation.
    /// </summary>
    internal static class StreamingSystem
    {
        #region Public

        public static int ZoneCount => _zones.Count;

        public static int SourceCount => _sources.Count;

        public static IReadOnlyList<StreamingZone> Zones => _zones;

        public static IReadOnlyList<StreamingSource> Sources => _sources;

        /// <summary>Distance from the box to the closest source, infinity without sources.</summary>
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

        // Zones in range, for the budget: an admission looks at these, not at the whole world.
        private static readonly List<StreamingZone> _inRange = new();
        private static Vector3[] _positions = new Vector3[4];
        private static Vector3[] _predicted = new Vector3[4];
        private static readonly Unity.Profiling.ProfilerMarker _tickMarker = new("Adder.Streaming");
        private static int _cursor;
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

        /// <summary>Keeps the list of zones in range in step with <see cref="StreamingZone.IsInRange"/>.</summary>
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

        /// <summary>
        /// Checks up to <paramref name="budget"/> zones against every source. <paramref name="deltaTime"/> updates
        /// the sources' velocities, used to load ahead of fast sources (0 leaves them as they are).
        /// <paramref name="maxZones"/> bounds the zones holding their set at once (0: no limit).
        /// </summary>
        public static void Tick(int budget, float deltaTime = 0f, int maxZones = 0)
        {
            // Without a source nothing is known about the player: keep every zone as it is.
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

        /// <summary>
        /// The zone budget: true if <paramref name="zone"/> may take its set. Past <paramref name="maxZones"/>
        /// zones in range, the farthest one gives its set up if it is farther than the newcomer, else the newcomer waits.
        /// </summary>
        public static bool Admit(StreamingZone zone, float sqrDistance, int maxZones)
        {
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

        /// <summary>The hysteresis rule: load inside the load distance, unload beyond the unload distance.</summary>
        public static bool ShouldBeLoaded(bool loaded, float sqrDistance, float loadDistance, float unloadDistance)
        {
            var limit = loaded ? Mathf.Max(loadDistance, unloadDistance) : loadDistance;
            return sqrDistance <= limit * limit;
        }

        #endregion


        #region Tools and Utilities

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

        /// <summary>Closest distance from the box to the path of a source, from where it is to where it will be after its lookahead.</summary>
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
