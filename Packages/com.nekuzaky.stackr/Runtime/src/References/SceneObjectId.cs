using System;
using UnityEngine;

namespace Nekuzaky.Stackr
{
    /// <summary>
    /// A stable identifier on a GameObject, so objects in other scenes can reference it through a
    /// <see cref="CrossSceneReference{T}"/>. Added automatically when you drag an object from another scene into a
    /// cross-scene reference field.
    /// </summary>
    [AddComponentMenu("Stackr/Scene Object Id")]
    [DisallowMultipleComponent]
    [ExecuteAlways]
    public sealed class SceneObjectId : MonoBehaviour
    {
        #region Public

        /// <summary>The identifier, unique in the project.</summary>
        public string Id => _id;

        #endregion


        #region Private and Protected

        [SerializeField] private string _id;

        #endregion


        #region Unity API

        private void Awake() => EnsureId();

        private void OnEnable()
        {
            EnsureId();
            if (!Application.isPlaying && IsStaged?.Invoke(this) == true) return;
            if (SceneObjects.Register(this)) return;

            if (!Application.isPlaying)
            {
                _id = NewId();
                SceneObjects.Register(this);
                MarkDirty();
            }
            else Debug.LogWarning($"[Stackr] {name} has the same Scene Object Id as another object: references to it may resolve to the other one.", this);
        }

        private void OnDisable() => SceneObjects.Unregister(this);

        private void Reset() => EnsureId();

        #endregion


        #region Main API

        /// <summary>Gives the object a new identifier (tools; references to the old one stop resolving).</summary>
        public void Regenerate()
        {
            SceneObjects.Unregister(this);
            _id = NewId();
            if (isActiveAndEnabled) SceneObjects.Register(this);
            MarkDirty();
        }

        internal static string NewId() => Guid.NewGuid().ToString("N");

        internal static Action<SceneObjectId> DirtyMarker;

        internal static Func<SceneObjectId, bool> IsStaged;

        #endregion


        #region Tools and Utilities

        private void EnsureId()
        {
            if (!string.IsNullOrEmpty(_id)) return;
            _id = NewId();
            MarkDirty();
        }

        private void MarkDirty() => DirtyMarker?.Invoke(this);

        #endregion
    }
}
