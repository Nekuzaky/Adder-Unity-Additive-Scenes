using UnityEngine;

namespace Nekuzaky.Adder
{
    /// <summary>
    /// Marks what the world streams around: the player, the camera, every player in split screen. Zones also load
    /// ahead of where the source is going, <see cref="m_lookahead"/> seconds ahead at its current speed.
    /// </summary>
    [AddComponentMenu("Adder/Streaming Source")]
    [HelpURL(AdderLinks.Streaming)]
    [DisallowMultipleComponent]
    public sealed class StreamingSource : MonoBehaviour
    {
        #region Public

        [Header("Prediction")]
        [Tooltip("Load zones where the source will be in this many seconds at its current speed, so a fast vehicle never outruns the streaming. 0: only where it is.")]
        [Min(0f)] public float m_lookahead = 1f;

        [Tooltip("Ignore speeds above this (teleports, respawns), in metres per second.")]
        [Min(0f)] public float m_maximumSpeed = 200f;

        /// <summary>Where the source is, in world space.</summary>
        public Vector3 Position => CachedTransform.position;

        /// <summary>Smoothed velocity, in metres per second.</summary>
        public Vector3 Velocity { get; private set; }

        /// <summary>Where the source will be after <see cref="m_lookahead"/> seconds.</summary>
        public Vector3 PredictedPosition => Position + Velocity * m_lookahead;

        #endregion


        #region Private and Protected

        private Transform _transform;
        private Vector3 _lastPosition;
        private bool _sampled;

        private Transform CachedTransform
        {
            get
            {
                if (ReferenceEquals(_transform, null)) _transform = transform;
                return _transform;
            }
        }

        #endregion


        #region Unity API

        private void OnEnable()
        {
            _sampled = false;
            Velocity = Vector3.zero;
            StreamingSystem.Register(this);
            Adder.EnsureStarted();
        }

        private void OnDisable() => StreamingSystem.Unregister(this);

        #endregion


        #region Main API

        /// <summary>Updates the velocity from the movement since the last sample.</summary>
        internal void Sample(float deltaTime)
        {
            var position = Position;
            if (_sampled && deltaTime > 0f)
            {
                var velocity = (position - _lastPosition) / deltaTime;
                Velocity = velocity.sqrMagnitude > m_maximumSpeed * m_maximumSpeed ? Vector3.zero : Vector3.Lerp(Velocity, velocity, 0.25f);
            }
            _lastPosition = position;
            _sampled = true;
        }

        #endregion
    }
}
