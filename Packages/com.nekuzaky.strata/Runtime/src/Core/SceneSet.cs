using System;
using UnityEngine;

namespace Nekuzaky.Strata
{
    /// <summary>
    /// A group of scenes loaded and unloaded together, additively: a level split into geometry, lighting,
    /// gameplay and audio, a menu and its background, a streamed chunk of the world.
    /// </summary>
    [CreateAssetMenu(fileName = "SO_SceneSet", menuName = "Strata/Scene Set", order = 200)]
    [HelpURL(StrataLinks.SceneSets)]
    public sealed class SceneSet : ScriptableObject
    {
        #region Public

        [Header("Scenes")]
        [Tooltip("The scenes of the set. They load in this order, and scenes shared with another loaded set are never loaded twice.")]
        public SceneReference[] m_scenes = Array.Empty<SceneReference>();

        [Tooltip("Index of the scene made active once the set is loaded (lighting, new objects). -1 keeps the current active scene.")]
        public int m_activeScene = 0;

        [Space(10), Header("Behaviour")]
        [Tooltip("Persistent sets (a core scene with the player, managers and UI) are kept loaded by Strata.SwitchTo and Strata.UnloadAll.")]
        public bool m_persistent;

        /// <summary>Number of scene slots in the set.</summary>
        public int Count => m_scenes?.Length ?? 0;

        /// <summary>The scene made active after loading, or null.</summary>
        public SceneReference ActiveScene => m_activeScene >= 0 && m_activeScene < Count ? m_scenes[m_activeScene] : null;

        #endregion


        #region Unity API

        private void OnValidate() => m_activeScene = Mathf.Clamp(m_activeScene, -1, Mathf.Max(0, Count - 1));

        #endregion


        #region Main API

        /// <summary>True if the set contains the scene at <paramref name="path"/>.</summary>
        public bool Contains(string path)
        {
            for (var i = 0; i < Count; i++)
            {
                if (m_scenes[i] != null && m_scenes[i].Path == path) return true;
            }
            return false;
        }

        /// <summary>Builds a set at runtime, for scenes chosen by code.</summary>
        public static SceneSet Create(string name, params string[] scenePaths)
        {
            var set = CreateInstance<SceneSet>();
            set.name = name;
            set.m_scenes = new SceneReference[scenePaths.Length];
            for (var i = 0; i < scenePaths.Length; i++) set.m_scenes[i] = new SceneReference(scenePaths[i]);
            return set;
        }

        #endregion
    }
}
