using UnityEngine;

namespace Nekuzaky.Strata
{
    /// <summary>
    /// Marks what the world streams around: the player, the camera, every player in split screen.
    /// </summary>
    [AddComponentMenu("Strata/Streaming Source")]
    [HelpURL(StrataLinks.Streaming)]
    [DisallowMultipleComponent]
    public sealed class StreamingSource : MonoBehaviour
    {
        #region Public

        /// <summary>Where the source is, in world space.</summary>
        public Vector3 Position => CachedTransform.position;

        #endregion


        #region Private and Protected

        private Transform _transform;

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
            StreamingSystem.Register(this);
            Strata.EnsureStarted();
        }

        private void OnDisable() => StreamingSystem.Unregister(this);

        #endregion
    }
}
