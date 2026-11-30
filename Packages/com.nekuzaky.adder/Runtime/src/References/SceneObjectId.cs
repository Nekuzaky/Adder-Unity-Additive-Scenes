using System;
using UnityEngine;

namespace Nekuzaky.Adder
{
    /// <summary>
    /// A stable identifier on a GameObject, so objects in other scenes can reference it through a
    /// <see cref="CrossSceneReference{T}"/>. Added automatically when you drag an object from another scene into a
    /// cross-scene reference field.
    /// </summary>
    [AddComponentMenu("Adder/Scene Object Id")]
    [HelpURL(AdderLinks.References)]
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
            if (SceneObjects.Register(this)) return;

            // Same id as an object already registered: a copy (duplicated in the editor). Give the copy its own id.
            if (!Application.isPlaying)
            {
                _id = NewId();
                SceneObjects.Register(this);
                MarkDirty();
            }
            else Debug.LogWarning($"[Adder] {name} has the same Scene Object Id as another object: references to it may resolve to the other one.", this);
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

        /// <summary>Set by the editor assembly to mark a scene dirty when an id changes.</summary>
        internal static Action<SceneObjectId> DirtyMarker;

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
