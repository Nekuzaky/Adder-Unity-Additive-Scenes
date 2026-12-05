using System;
using System.Collections.Generic;
using UnityEngine;

namespace Nekuzaky.Stackr
{
    /// <summary>
    /// Every <see cref="SceneObjectId"/> of the loaded scenes, by id: what cross-scene references resolve against.
    /// </summary>
    public static class SceneObjects
    {
        #region Public

        /// <summary>Raised when an object with an id becomes available (its scene loaded, or it was enabled).</summary>
        public static event Action<SceneObjectId> Registered;

        /// <summary>Raised when an object with an id goes away (its scene unloaded, or it was disabled).</summary>
        public static event Action<SceneObjectId> Unregistered;

        /// <summary>The number of objects with a Scene Object Id in the loaded scenes.</summary>
        public static int Count => _objects.Count;

        #endregion


        #region Private and Protected

        private static readonly Dictionary<string, SceneObjectId> _objects = new(StringComparer.Ordinal);

        #endregion


        #region Unity API

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Registered = null;
            Unregistered = null;
        }

        #endregion


        #region Main API

        /// <summary>The GameObject with this id, if its scene is loaded.</summary>
        public static GameObject Find(string id) => TryGet(id, out var found) ? found.gameObject : null;

        /// <summary>Finds the object with the id <paramref name="id"/> in the loaded scenes. Returns false if none has it.</summary>
        public static bool TryGet(string id, out SceneObjectId found)
        {
            found = null;
            return !string.IsNullOrEmpty(id) && _objects.TryGetValue(id, out found) && found != null;
        }

        /// <summary>Calls <paramref name="callback"/> with the object now if it is available, or as soon as it is.</summary>
        public static void WhenAvailable(string id, Action<GameObject> callback)
        {
            if (callback == null || string.IsNullOrEmpty(id)) return;
            if (TryGet(id, out var found))
            {
                callback(found.gameObject);
                return;
            }

            void Handler(SceneObjectId registered)
            {
                if (registered.Id != id) return;
                Registered -= Handler;
                if (callback.Target is UnityEngine.Object owner && owner == null) return;
                try
                {
                    callback(registered.gameObject);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }

            Registered += Handler;
        }

        internal static bool Register(SceneObjectId sceneObject)
        {
            var id = sceneObject.Id;
            if (string.IsNullOrEmpty(id)) return false;
            if (_objects.TryGetValue(id, out var existing) && existing != null && existing != sceneObject) return false;
            _objects[id] = sceneObject;
            Registered?.Invoke(sceneObject);
            return true;
        }

        internal static void Unregister(SceneObjectId sceneObject)
        {
            var id = sceneObject.Id;
            if (string.IsNullOrEmpty(id) || !_objects.TryGetValue(id, out var existing) || existing != sceneObject) return;
            _objects.Remove(id);
            Unregistered?.Invoke(sceneObject);
        }

        #endregion
    }
}
