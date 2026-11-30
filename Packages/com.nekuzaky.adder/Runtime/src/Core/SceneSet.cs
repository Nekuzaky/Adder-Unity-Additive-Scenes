using System;
using System.Collections.Generic;
using UnityEngine;

namespace Nekuzaky.Adder
{
    /// <summary>
    /// A group of scenes loaded and unloaded together, additively: a level split into geometry, lighting,
    /// gameplay and audio, a menu and its background, a streamed chunk of the world. A set can include other
    /// sets (a shared terrain, the level's audio), loaded with it and reference counted like its own scenes.
    /// </summary>
    [CreateAssetMenu(fileName = "SO_SceneSet", menuName = "Adder/Scene Set", order = 200)]
    [HelpURL(AdderLinks.SceneSets)]
    public sealed class SceneSet : ScriptableObject
    {
        #region Public

        /// <summary>Most sets a set and its includes may reach, a guard against include cycles.</summary>
        public const int MaxIncludes = 64;

        [Header("Scenes")]
        [Tooltip("The scenes of the set. They load in this order, and scenes shared with another loaded set are never loaded twice.")]
        public SceneReference[] m_scenes = Array.Empty<SceneReference>();

        [Tooltip("Index of the scene made active once the set is loaded (lighting, new objects). -1 keeps the current active scene.")]
        public int m_activeScene = 0;

        [Space(10), Header("Includes")]
        [Tooltip("Other sets loaded with this one, before its own scenes: a shared terrain, the level's audio, a lighting set. Shared includes load once.")]
        public SceneSet[] m_includes = Array.Empty<SceneSet>();

        [Space(10), Header("Behaviour")]
        [Tooltip("Persistent sets (a core scene with the player, managers and UI) are kept loaded by Adder.SwitchTo and Adder.UnloadAll.")]
        public bool m_persistent;

        [Tooltip("Scenes of high priority sets load before the others when several wait.")]
        public LoadPriority m_priority = LoadPriority.Normal;

        /// <summary>Number of scene slots in the set.</summary>
        public int Count => m_scenes?.Length ?? 0;

        /// <summary>A stable identifier, used to save which sets are loaded. Survives renames.</summary>
        public string Id => string.IsNullOrEmpty(_id) ? name : _id;

        /// <summary>Every Scene Set in memory (loaded assets and sets made by code), for <see cref="Adder.Find"/>.</summary>
        public static IReadOnlyCollection<SceneSet> Loaded => _loaded;

        /// <summary>The scene made active after loading, or null.</summary>
        public SceneReference ActiveScene => m_activeScene >= 0 && m_activeScene < Count ? m_scenes[m_activeScene] : null;

        #endregion


        #region Private and Protected

        [SerializeField, HideInInspector] private string _id;

        private static readonly HashSet<SceneSet> _loaded = new();

        #endregion


        #region Unity API

        private void OnEnable() => _loaded.Add(this);

        private void OnDisable() => _loaded.Remove(this);

        private void OnValidate()
        {
            m_activeScene = Mathf.Clamp(m_activeScene, -1, Mathf.Max(0, Count - 1));
            if (string.IsNullOrEmpty(_id)) _id = Guid.NewGuid().ToString("N");
        }

        #endregion


        #region Main API

        /// <summary>True if the set lists the scene at <paramref name="path"/> (its includes not counted).</summary>
        public bool Contains(string path)
        {
            for (var i = 0; i < Count; i++)
            {
                if (m_scenes[i] != null && m_scenes[i].Path == path) return true;
            }
            return false;
        }

        /// <summary>
        /// Every scene path the set loads, includes first (deepest first), without duplicates. Include cycles are
        /// ignored and at most <see cref="MaxIncludes"/> sets are visited.
        /// </summary>
        public void CollectScenes(List<string> result)
        {
            result.Clear();
            var sets = CollectSets();
            for (var i = sets.Count - 1; i >= 0; i--)
            {
                var set = sets[i];
                for (var j = 0; j < set.Count; j++)
                {
                    var path = set.m_scenes[j]?.Path;
                    if (!string.IsNullOrEmpty(path) && !result.Contains(path)) result.Add(path);
                }
            }
        }

        /// <summary>This set and every set it includes, directly or not, in discovery order.</summary>
        public List<SceneSet> CollectSets()
        {
            var sets = new List<SceneSet> { this };
            for (var index = 0; index < sets.Count && sets.Count < MaxIncludes; index++)
            {
                var includes = sets[index].m_includes;
                if (includes == null) continue;
                foreach (var include in includes)
                {
                    if (include != null && !sets.Contains(include) && sets.Count < MaxIncludes) sets.Add(include);
                }
            }
            return sets;
        }

        /// <summary>Builds a set at runtime, for scenes chosen by code.</summary>
        public static SceneSet Create(string name, params string[] scenePaths)
        {
            var set = CreateInstance<SceneSet>();
            set.name = name;
            set._id = Guid.NewGuid().ToString("N");
            set.m_scenes = new SceneReference[scenePaths.Length];
            for (var i = 0; i < scenePaths.Length; i++) set.m_scenes[i] = new SceneReference(scenePaths[i]);
            return set;
        }

        #endregion
    }
}
