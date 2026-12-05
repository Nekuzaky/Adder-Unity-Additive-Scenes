using UnityEngine;

namespace Nekuzaky.Stackr
{
    /// <summary>
    /// Keeps this object as the player left it when its scene streams out and back in: active or not, where it is,
    /// destroyed or not, and the state of every <see cref="IPersistentState"/> on it. No code needed for opened doors
    /// (moved or hidden), picked-up items (hidden or destroyed) and killed enemies (destroyed).
    /// </summary>
    [AddComponentMenu("Stackr/Persistent Object")]
    [RequireComponent(typeof(SceneObjectId))]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-10000)]
    public sealed class PersistentObject : MonoBehaviour
    {
        #region Public

        /// <summary>Remember whether the object is active (picked-up items, opened gates you hide).</summary>
        [Tooltip("Remember whether the object is active: a picked-up item you hide stays hidden.")]
        public bool m_saveActive = true;

        /// <summary>Remember the local position, rotation and scale (pushed crates, swung doors).</summary>
        [Tooltip("Remember the local position, rotation and scale: a pushed crate stays where it was pushed.")]
        public bool m_saveTransform;

        /// <summary>When the object is destroyed during play, destroy it again each time its scene loads.</summary>
        [Tooltip("When the object is destroyed during play (a killed enemy, a collected coin), it stays destroyed when its scene loads again.")]
        public bool m_rememberDestroyed = true;

        /// <summary>Capture and restore every component on this object that implements <see cref="IPersistentState"/>.</summary>
        [Tooltip("Capture and restore every component on this object that implements IPersistentState.")]
        public bool m_saveComponents = true;

        /// <summary>The Scene Object Id the state is stored under.</summary>
        public string Id => Identity != null ? Identity.Id : null;

        #endregion


        #region Private and Protected

        private SceneObjectId _identity;

        internal SceneObjectId Identity => _identity != null ? _identity : _identity = GetComponent<SceneObjectId>();

        internal bool Restored { get; set; }

        internal bool Started { get; private set; }

        internal bool Discarding { get; set; }

        internal ObjectRecord PendingComponents { get; set; }

        #endregion


        #region Unity API

        private void Awake()
        {
            if (!Restored) WorldPersistence.Restore(this);
        }

        private void Start()
        {
            Started = true;
            WorldPersistence.RestoreComponents(this);
        }

        private void OnDestroy() => WorldPersistence.OnDestroyed(this);

        #endregion


        #region Main API

        /// <summary>Stores the object's state now, without waiting for its scene to unload.</summary>
        public void Capture() => WorldPersistence.Capture(this);

        /// <summary>Forgets what is remembered about this object: it comes back as the scene has it next time.</summary>
        public void Forget() => WorldPersistence.State.Forget(Id);

        #endregion
    }
}
