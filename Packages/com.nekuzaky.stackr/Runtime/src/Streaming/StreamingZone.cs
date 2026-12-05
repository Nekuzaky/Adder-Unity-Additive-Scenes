using UnityEngine;
using UnityEngine.Events;

namespace Nekuzaky.Stackr
{
    /// <summary>
    /// Loads a Scene Set while a <see cref="StreamingSource"/> is near a box, and unloads it once the source is
    /// far enough. The unload distance is larger than the load distance so walking along the edge never makes
    /// the set load and unload over and over. An optional proxy set (low detail stand-in) is shown from farther
    /// away; the swap never leaves a hole: each side stays until the other is fully loaded.
    /// </summary>
    [AddComponentMenu("Stackr/Streaming Zone")]
    public sealed class StreamingZone : MonoBehaviour
    {
        #region Public

        [Header("Scenes")]
        [Tooltip("The set loaded while a Streaming Source is in range.")]
        public SceneSet m_sceneSet;

        [Space(10), Header("Area")]
        [Tooltip("Centre of the box, in local space.")]
        public Vector3 m_center;

        [Tooltip("Size of the box, in local space. Usually the bounds of the scenes it loads.")]
        public Vector3 m_size = new(50f, 20f, 50f);

        [Space(10), Header("Distances")]
        [Tooltip("The set loads when a source comes this close to the box (0: only inside it).")]
        [Min(0f)] public float m_loadDistance = 25f;

        [Tooltip("The set unloads when every source is farther than this from the box. Keep it above the load distance.")]
        [Min(0f)] public float m_unloadDistance = 40f;

        [Tooltip("Keep the set loaded at least this long, in seconds, even if the source leaves at once: no load and unload over and over.")]
        [Min(0f)] public float m_minimumLoadedTime = 3f;

        [Tooltip("Optional shared distances. When set, the layer's distances replace the four above.")]
        public StreamingLayer m_layer;

        [Tooltip("After a load fails, try again this many seconds later while a source is in range. 0: never again.")]
        [Min(0f)] public float m_retryDelay = 5f;

        [Space(10), Header("Far Proxy")]
        [Tooltip("Optional light stand-in of the zone (low detail meshes, impostors) shown from afar: loaded while a source is within Proxy Distance and the zone itself is not.")]
        public SceneSet m_proxySet;

        [Tooltip("The proxy loads when a source comes this close to the box, and unloads past it plus the gap between the load and unload distances. At least the unload distance.")]
        [Min(0f)] public float m_proxyDistance = 150f;

        [Space(10), Header("Events")]
        [Tooltip("Raised once the zone's set is loaded.")]
        public UnityEvent m_onLoaded = new();
        [Tooltip("Raised when the zone gives its set back.")]
        public UnityEvent m_onUnloaded = new();

        /// <summary>Draw every zone's gizmos, not only the selected ones (the Stackr overlay of the Scene view).</summary>
        public static bool ShowAllGizmos { get; set; }

        /// <summary>True while a source is in range: the zone wants its set (see <see cref="HoldsSet"/>).</summary>
        public bool IsInRange
        {
            get => _inRange;
            private set
            {
                if (_inRange == value) return;
                _inRange = value;
                StreamingSystem.SetInRange(this, value);
            }
        }

        /// <summary>True while the zone holds a load of its set (it may wait for its proxy to come in before releasing it).</summary>
        public bool HoldsSet { get; private set; }

        /// <summary>True while the zone holds a load of its proxy set.</summary>
        public bool HoldsProxy { get; private set; }

        /// <summary>The load distance in use: the layer's if the zone has one, its own otherwise.</summary>
        public float LoadDistance => m_layer != null ? m_layer.m_loadDistance : m_loadDistance;

        /// <summary>The unload distance in use.</summary>
        public float UnloadDistance => Mathf.Max(LoadDistance, m_layer != null ? m_layer.m_unloadDistance : m_unloadDistance);

        /// <summary>The proxy distance in use.</summary>
        public float ProxyDistance => Mathf.Max(UnloadDistance, m_layer != null ? m_layer.m_proxyDistance : m_proxyDistance);

        /// <summary>The minimum loaded time in use, in seconds.</summary>
        public float MinimumLoadedTime => m_layer != null ? m_layer.m_minimumLoadedTime : m_minimumLoadedTime;

        /// <summary>The box in world space, including rotation and scale.</summary>
        public Bounds WorldBounds => ComputeWorldBounds();

        #endregion


        #region Private and Protected

        private SceneSet _heldSet;
        private SceneSet _heldProxy;
        private double _inRangeSince;
        private double _retryAt;
        private LoadPriority _priority = LoadPriority.Normal;
        private bool _proxyNear;
        private bool _inRange;

        internal float LastSqrDistance { get; private set; } = float.MaxValue;

        #endregion


        #region Unity API

        private void OnEnable()
        {
            StreamingSystem.Register(this);
            Stackr.EnsureStarted();
        }

        private void OnDisable()
        {
            StreamingSystem.Unregister(this);
            LastSqrDistance = float.MaxValue;
            ReleaseAll();
        }

        private void OnValidate()
        {
            m_unloadDistance = Mathf.Max(m_unloadDistance, m_loadDistance);
            m_proxyDistance = Mathf.Max(m_proxyDistance, m_unloadDistance);
        }

        private void OnDrawGizmos()
        {
            if (ShowAllGizmos) DrawGizmos();
        }

        private void OnDrawGizmosSelected()
        {
            if (!ShowAllGizmos) DrawGizmos();
        }

        private void DrawGizmos()
        {
            var bounds = WorldBounds;
            Gizmos.color = new Color(0.25f, 0.8f, 1f, 0.9f);
            Gizmos.DrawWireCube(bounds.center, bounds.size);
            Gizmos.color = new Color(0.25f, 1f, 0.5f, 0.35f);
            Gizmos.DrawWireCube(bounds.center, bounds.size + Vector3.one * (LoadDistance * 2f));
            Gizmos.color = new Color(1f, 0.55f, 0.2f, 0.35f);
            Gizmos.DrawWireCube(bounds.center, bounds.size + Vector3.one * (UnloadDistance * 2f));
            if (m_proxySet == null) return;
            Gizmos.color = new Color(0.7f, 0.5f, 1f, 0.3f);
            Gizmos.DrawWireCube(bounds.center, bounds.size + Vector3.one * (ProxyDistance * 2f));
        }

        #endregion


        #region Main API

        internal void Evaluate(float sqrDistance, int maxZones = 0)
        {
            LastSqrDistance = sqrDistance;
            if (m_sceneSet == null)
            {
                ReleaseAll();
                return;
            }

            var inRange = StreamingSystem.ShouldBeLoaded(IsInRange, sqrDistance, LoadDistance, UnloadDistance);
            if (!inRange && IsInRange && StackrStats.Now - _inRangeSince < MinimumLoadedTime) inRange = true;
            if (inRange && !IsInRange && !StreamingSystem.Admit(this, sqrDistance, maxZones)) inRange = false;

            _priority = sqrDistance <= 0f ? LoadPriority.High : m_sceneSet.m_priority;
            if (inRange && !IsInRange) _inRangeSince = StackrStats.Now;
            IsInRange = inRange;

            var gap = Mathf.Max(0f, UnloadDistance - LoadDistance);
            _proxyNear = m_proxySet != null && StreamingSystem.ShouldBeLoaded(_proxyNear, sqrDistance, ProxyDistance, ProxyDistance + gap);
            Reconcile();
        }

        internal void ReleaseAll()
        {
            IsInRange = false;
            _proxyNear = false;
            ReleaseSet();
            ReleaseProxy();
        }

        internal void Evict()
        {
            IsInRange = false;
            Reconcile();
        }

        #endregion


        #region Tools and Utilities

        private void Reconcile()
        {
            var wantsProxy = _proxyNear && !IsInRange;
            if (HoldsSet && _heldSet != m_sceneSet) ReleaseSet();
            if (HoldsProxy && _heldProxy != m_proxySet) ReleaseProxy();
            if (IsInRange && !HoldsSet && StackrStats.Now >= _retryAt) HoldSet();
            if (wantsProxy && !HoldsProxy) HoldProxy();
            if (!IsInRange && HoldsSet && (!wantsProxy || Stackr.IsReady(m_proxySet))) ReleaseSet();
            if (!wantsProxy && HoldsProxy && (!IsInRange || Stackr.IsReady(m_sceneSet))) ReleaseProxy();
        }

        private void HoldSet()
        {
            HoldsSet = true;
            _heldSet = m_sceneSet;
            Stackr.LoadOwned(_heldSet, _priority).Completed += OnLoadCompleted;
        }

        private void ReleaseSet()
        {
            if (!HoldsSet) return;
            HoldsSet = false;
            Stackr.UnloadOwned(_heldSet);
            _heldSet = null;
            m_onUnloaded.Invoke();
        }

        private void HoldProxy()
        {
            HoldsProxy = true;
            _heldProxy = m_proxySet;
            Stackr.LoadOwned(_heldProxy);
        }

        private void ReleaseProxy()
        {
            if (!HoldsProxy) return;
            HoldsProxy = false;
            Stackr.UnloadOwned(_heldProxy);
            _heldProxy = null;
        }

        private void OnLoadCompleted(StackrOperation operation)
        {
            if (this == null || !HoldsSet || operation.Set != _heldSet) return;
            if (!operation.HasFailed)
            {
                m_onLoaded.Invoke();
                return;
            }
            _retryAt = m_retryDelay > 0f ? StackrStats.Now + m_retryDelay : double.MaxValue;
            HoldsSet = false;
            Stackr.UnloadOwned(_heldSet);
            _heldSet = null;
        }

        private Bounds ComputeWorldBounds()
        {
            var t = transform;
            var matrix = t.localToWorldMatrix;
            var center = matrix.MultiplyPoint3x4(m_center);
            var half = m_size * 0.5f;

            var extents = new Vector3(
                Mathf.Abs(matrix.m00) * half.x + Mathf.Abs(matrix.m01) * half.y + Mathf.Abs(matrix.m02) * half.z,
                Mathf.Abs(matrix.m10) * half.x + Mathf.Abs(matrix.m11) * half.y + Mathf.Abs(matrix.m12) * half.z,
                Mathf.Abs(matrix.m20) * half.x + Mathf.Abs(matrix.m21) * half.y + Mathf.Abs(matrix.m22) * half.z);
            return new Bounds(center, extents * 2f);
        }

        #endregion
    }
}
