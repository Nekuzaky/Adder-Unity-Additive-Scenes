using UnityEngine;
using UnityEngine.Events;

namespace Nekuzaky.Adder
{
    /// <summary>
    /// Loads a Scene Set while a <see cref="StreamingSource"/> is near a box, and unloads it once the source is
    /// far enough. The unload distance is larger than the load distance so walking along the edge never makes
    /// the set load and unload over and over. An optional proxy set (low detail stand-in) is shown from farther
    /// away; the swap never leaves a hole: each side stays until the other is fully loaded.
    /// </summary>
    [AddComponentMenu("Adder/Streaming Zone")]
    [HelpURL(AdderLinks.Streaming)]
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

        [Space(10), Header("Far Proxy")]
        [Tooltip("Optional light stand-in of the zone (low detail meshes, impostors) shown from afar: loaded while a source is within Proxy Distance and the zone itself is not.")]
        public SceneSet m_proxySet;

        [Tooltip("The proxy loads when a source comes this close to the box, and unloads past it plus the gap between the load and unload distances. At least the unload distance.")]
        [Min(0f)] public float m_proxyDistance = 150f;

        [Space(10), Header("Events")]
        public UnityEvent m_onLoaded = new();
        public UnityEvent m_onUnloaded = new();

        /// <summary>Draw every zone's gizmos, not only the selected ones (the Adder overlay of the Scene view).</summary>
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

        /// <summary>The box in world space, including rotation and scale.</summary>
        public Bounds WorldBounds => ComputeWorldBounds();

        #endregion


        #region Private and Protected

        private double _inRangeSince;
        private LoadPriority _priority = LoadPriority.Normal;
        private bool _proxyNear;
        private bool _inRange;

        /// <summary>Squared distance to the closest source at the last check, for the zone budget.</summary>
        internal float LastSqrDistance { get; private set; } = float.MaxValue;

        #endregion


        #region Unity API

        private void OnEnable()
        {
            StreamingSystem.Register(this);
            Adder.EnsureStarted();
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
            Gizmos.DrawWireCube(bounds.center, bounds.size + Vector3.one * (m_loadDistance * 2f));
            Gizmos.color = new Color(1f, 0.55f, 0.2f, 0.35f);
            Gizmos.DrawWireCube(bounds.center, bounds.size + Vector3.one * (m_unloadDistance * 2f));
            if (m_proxySet == null) return;
            Gizmos.color = new Color(0.7f, 0.5f, 1f, 0.3f);
            Gizmos.DrawWireCube(bounds.center, bounds.size + Vector3.one * (m_proxyDistance * 2f));
        }

        #endregion


        #region Main API

        /// <summary>Applies the hysteresis rule for the closest source, at a squared distance from the box.</summary>
        internal void Evaluate(float sqrDistance, int maxZones = 0)
        {
            LastSqrDistance = sqrDistance;
            if (m_sceneSet == null)
            {
                ReleaseAll();
                return;
            }

            var inRange = StreamingSystem.ShouldBeLoaded(IsInRange, sqrDistance, m_loadDistance, m_unloadDistance);
            if (!inRange && IsInRange && AdderStats.Now - _inRangeSince < m_minimumLoadedTime) inRange = true;
            if (inRange && !IsInRange && !StreamingSystem.Admit(this, sqrDistance, maxZones)) inRange = false;

            // The zone the player stands in loads before the ones around it.
            _priority = sqrDistance <= 0f ? LoadPriority.High : m_sceneSet.m_priority;
            if (inRange && !IsInRange) _inRangeSince = AdderStats.Now;
            IsInRange = inRange;

            var gap = Mathf.Max(0f, m_unloadDistance - m_loadDistance);
            _proxyNear = m_proxySet != null && StreamingSystem.ShouldBeLoaded(_proxyNear, sqrDistance, m_proxyDistance, m_proxyDistance + gap);
            Reconcile();
        }

        /// <summary>Gives the set up at once, for the zone budget: a closer zone needs the room.</summary>
        internal void Evict()
        {
            IsInRange = false;
            Reconcile();
        }

        #endregion


        #region Tools and Utilities

        /// <summary>
        /// Moves the loads the zone holds towards what it wants. The set is released only once the proxy that
        /// replaces it is in, and the proxy only once the set is in: no frame shows neither.
        /// </summary>
        private void Reconcile()
        {
            var wantsProxy = _proxyNear && !IsInRange;
            if (IsInRange && !HoldsSet) HoldSet();
            if (wantsProxy && !HoldsProxy) HoldProxy();
            if (!IsInRange && HoldsSet && (!wantsProxy || Adder.IsReady(m_proxySet))) ReleaseSet();
            if (!wantsProxy && HoldsProxy && (!IsInRange || Adder.IsReady(m_sceneSet))) ReleaseProxy();
        }

        private void ReleaseAll()
        {
            IsInRange = false;
            _proxyNear = false;
            ReleaseSet();
            ReleaseProxy();
        }

        private void HoldSet()
        {
            HoldsSet = true;
            Adder.Load(m_sceneSet, _priority).Completed += OnLoadCompleted;
        }

        private void ReleaseSet()
        {
            if (!HoldsSet) return;
            HoldsSet = false;
            // Adder.UnloadAll may already have released it.
            if (m_sceneSet != null && Adder.IsLoaded(m_sceneSet)) Adder.Unload(m_sceneSet);
            m_onUnloaded.Invoke();
        }

        private void HoldProxy()
        {
            HoldsProxy = true;
            Adder.Load(m_proxySet, m_proxySet.m_priority);
        }

        private void ReleaseProxy()
        {
            if (!HoldsProxy) return;
            HoldsProxy = false;
            if (m_proxySet != null && Adder.IsLoaded(m_proxySet)) Adder.Unload(m_proxySet);
        }

        private void OnLoadCompleted(AdderOperation operation)
        {
            if (this != null && HoldsSet && !operation.HasFailed) m_onLoaded.Invoke();
        }

        private Bounds ComputeWorldBounds()
        {
            var t = transform;
            var matrix = t.localToWorldMatrix;
            var center = matrix.MultiplyPoint3x4(m_center);
            var half = m_size * 0.5f;

            // Extents of a rotated, scaled box: sum of the absolute axis contributions.
            var extents = new Vector3(
                Mathf.Abs(matrix.m00) * half.x + Mathf.Abs(matrix.m01) * half.y + Mathf.Abs(matrix.m02) * half.z,
                Mathf.Abs(matrix.m10) * half.x + Mathf.Abs(matrix.m11) * half.y + Mathf.Abs(matrix.m12) * half.z,
                Mathf.Abs(matrix.m20) * half.x + Mathf.Abs(matrix.m21) * half.y + Mathf.Abs(matrix.m22) * half.z);
            return new Bounds(center, extents * 2f);
        }

        #endregion
    }
}
