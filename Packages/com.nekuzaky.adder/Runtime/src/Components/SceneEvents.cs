using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Nekuzaky.Adder
{
    /// <summary>
    /// Unity Events for the scene this object is in: when Adder finished loading a set that contains it (every
    /// scene of the set is there, cross-scene references resolve), and right before Adder unloads it (its
    /// objects still exist: save their state, stop sounds).
    /// </summary>
    [AddComponentMenu("Adder/Scene Events")]
    [HelpURL(AdderLinks.Components)]
    public sealed class SceneEvents : MonoBehaviour
    {
        #region Public

        [Header("Events")]
        [Tooltip("Adder finished loading a set that contains this scene: every scene of the set is loaded.")]
        public UnityEvent m_onSetLoaded = new();

        [Tooltip("Adder is about to unload this scene. Its objects still exist.")]
        public UnityEvent m_onSceneUnloading = new();

        #endregion


        #region Private and Protected

        private readonly List<string> _scenes = new();

        #endregion


        #region Unity API

        private void OnEnable()
        {
            Adder.SetLoaded += OnSetLoaded;
            Adder.SceneUnloading += OnSceneUnloading;
        }

        private void OnDisable()
        {
            Adder.SetLoaded -= OnSetLoaded;
            Adder.SceneUnloading -= OnSceneUnloading;
        }

        #endregion


        #region Tools and Utilities

        private void OnSetLoaded(SceneSet set)
        {
            set.CollectScenes(_scenes);
            if (_scenes.Contains(gameObject.scene.path)) m_onSetLoaded.Invoke();
        }

        private void OnSceneUnloading(string path)
        {
            if (path == gameObject.scene.path) m_onSceneUnloading.Invoke();
        }

        #endregion
    }
}
