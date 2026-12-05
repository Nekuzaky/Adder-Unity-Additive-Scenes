using System;
using UnityEngine;

namespace Nekuzaky.Stackr
{
    /// <summary>
    /// A reference to an object that may live in another scene. Unity cannot serialize those, so the reference
    /// stores the target's <see cref="SceneObjectId"/> and resolves it while the target's scene is loaded. In the
    /// inspector it is an object field: drag any object from any open scene.
    /// <code>
    /// public CrossSceneReference&lt;Door&gt; m_exitDoor;
    /// if (m_exitDoor.TryGet(out var door)) door.Open();
    /// m_exitDoor.WhenAvailable(door => door.Open());
    /// </code>
    /// </summary>
    [Serializable]
    public class CrossSceneReference : ISerializationCallbackReceiver
    {
        #region Public

        /// <summary>The target's <see cref="SceneObjectId"/>, empty when nothing is assigned.</summary>
        public string Id => _id ?? string.Empty;

        /// <summary>Path of the scene the target was in when it was assigned, to tell what to load.</summary>
        public string ScenePath => _scenePath ?? string.Empty;

        /// <summary>True when a target is assigned (its scene may not be loaded).</summary>
        public bool IsAssigned => !string.IsNullOrEmpty(_id);

        /// <summary>True when the target's scene is loaded and the target is enabled.</summary>
        public bool IsAvailable => SceneObjects.TryGet(_id, out _);

        /// <summary>The target GameObject, or null while its scene is not loaded.</summary>
        public GameObject GameObject => SceneObjects.Find(_id);

        #endregion


        #region Private and Protected

        [SerializeField] private string _id;
        [SerializeField] private string _scenePath;
        [SerializeField] private string _sceneGuid;

        #endregion


        #region Main API

        /// <summary>An empty reference, for serialization.</summary>
        public CrossSceneReference() { }

        /// <summary>A reference to the object with the Scene Object Id <paramref name="id"/>, in the scene at <paramref name="scenePath"/>.</summary>
        public CrossSceneReference(string id, string scenePath = null)
        {
            _id = id;
            _scenePath = scenePath;
        }

        void ISerializationCallbackReceiver.OnBeforeSerialize()
        {
#if UNITY_EDITOR
            if (SceneReference.GuidResolver == null || SceneReference.PathToGuidResolver == null || string.IsNullOrEmpty(_scenePath)) return;
            try
            {
                var current = SceneReference.PathToGuidResolver(_scenePath);
                if (!string.IsNullOrEmpty(current)) _sceneGuid = current;
                else if (!string.IsNullOrEmpty(_sceneGuid))
                {
                    var moved = SceneReference.GuidResolver(_sceneGuid);
                    if (!string.IsNullOrEmpty(moved)) _scenePath = moved;
                }
            }
            catch (UnityException)
            {
            }
#endif
        }

        void ISerializationCallbackReceiver.OnAfterDeserialize() { }

        /// <summary>The target's component of type <typeparamref name="T"/> (or the GameObject itself), if available.</summary>
        public bool TryGet<T>(out T value) where T : UnityEngine.Object
        {
            value = Resolve<T>(GameObject);
            return value != null;
        }

        /// <summary>Calls <paramref name="callback"/> now if the target is available, or as soon as its scene loads.</summary>
        public void WhenAvailable<T>(Action<T> callback) where T : UnityEngine.Object
        {
            if (callback == null) return;
            SceneObjects.WhenAvailable(_id, target =>
            {
                var value = Resolve<T>(target);
                if (value != null) callback(value);
            });
        }

        internal static T Resolve<T>(GameObject target) where T : UnityEngine.Object
        {
            if (target == null) return null;
            if (typeof(T) == typeof(GameObject)) return target as T;
            return typeof(Component).IsAssignableFrom(typeof(T)) ? target.GetComponent(typeof(T)) as T : null;
        }

        public override string ToString() => IsAssigned ? $"{Id} ({System.IO.Path.GetFileNameWithoutExtension(ScenePath)})" : "(none)";

        #endregion
    }

    /// <summary>A cross-scene reference typed to a component (or GameObject) type.</summary>
    [Serializable]
    public class CrossSceneReference<T> : CrossSceneReference where T : UnityEngine.Object
    {
        #region Public

        /// <summary>The target, or null while its scene is not loaded.</summary>
        public T Value => Resolve<T>(GameObject);

        #endregion


        #region Main API

        /// <summary>An empty reference, for serialization.</summary>
        public CrossSceneReference() { }

        /// <summary>A reference to the object with the Scene Object Id <paramref name="id"/>, in the scene at <paramref name="scenePath"/>.</summary>
        public CrossSceneReference(string id, string scenePath = null) : base(id, scenePath) { }

        /// <summary>Gets the object if its scene is loaded. Returns false otherwise.</summary>
        public bool TryGet(out T value) => TryGet<T>(out value);

        /// <summary>Calls <paramref name="callback"/> with the object now if it is there, or as soon as its scene loads.</summary>
        public void WhenAvailable(Action<T> callback) => WhenAvailable<T>(callback);

        #endregion
    }
}
