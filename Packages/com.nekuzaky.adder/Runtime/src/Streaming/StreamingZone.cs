using UnityEngine;
using UnityEngine.Events;

namespace Nekuzaky.Adder
{
    /// <summary>
    /// Loads a Scene Set while a <see cref="StreamingSource"/> is near a box, and unloads it once the source is
    /// far enough. The unload distance is larger than the load distance so walking along the edge never makes
    /// the set load and unload over and over.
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

        [Space(10), Header("Events")]
        public UnityEvent m_onLoaded = new();
        public UnityEvent m_onUnloaded = new();

        /// <summary>Draw every zone's gizmos, not only the selected ones (the Adder overlay of the Scene view).</summary>
        public static bool ShowAllGizmos { get; set; }

        /// <summary>True while the zone holds its set (a source is in range).</summary>
        public bool IsInRange { get; private set; }

        /// <summary>The box in world space, including rotation and scale.</summary>
        public Bounds WorldBounds => ComputeWorldBounds();

        #endregion


        #region Private and Protected

        private double _inRangeSince;
        private LoadPriority _priority = LoadPriority.Normal;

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
            SetInRange(inRange: false);
        }

        private void OnValidate() => m_unloadDistance = Mathf.Max(m_unloadDistance, m_loadDistance);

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
        }

        #endregion


        #region Main API

        /// <summary>Applies the hysteresis rule for the closest source, at a squared distance from the box.</summary>
        internal void Evaluate(float sqrDistance)
        {
            var inRange = StreamingSystem.ShouldBeLoaded(IsInRange, sqrDistance, m_loadDistance, m_unloadDistance);
            if (!inRange && IsInRange && AdderStats.Now - _inRangeSince < m_minimumLoadedTime) return;

            // The zone the player stands in loads before the ones around it.
            _priority = sqrDistance <= 0f ? LoadPriority.High : m_sceneSet != null ? m_sceneSet.m_priority : LoadPriority.Normal;
            SetInRange(inRange);
        }

        #endregion


        #region Tools and Utilities

        private void SetInRange(bool inRange)
        {
            if (inRange == IsInRange || m_sceneSet == null) return;
            IsInRange = inRange;

            if (inRange)
            {
                _inRangeSince = AdderStats.Now;
                Adder.Load(m_sceneSet, _priority).Completed += OnLoadCompleted;
                return;
            }
            // Adder.UnloadAll may already have released it.
            if (Adder.IsLoaded(m_sceneSet)) Adder.Unload(m_sceneSet);
            m_onUnloaded.Invoke();
        }

        private void OnLoadCompleted(AdderOperation operation)
        {
            if (this != null && IsInRange) m_onLoaded.Invoke();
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
