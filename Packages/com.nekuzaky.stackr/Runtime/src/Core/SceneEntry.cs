namespace Nekuzaky.Stackr
{
    /// <summary>Where a scene is in its life, as Stackr sees it.</summary>
    public enum SceneState
    {
        /// <summary>Not in memory.</summary>
        Unloaded,

        /// <summary>Being loaded.</summary>
        Loading,

        /// <summary>Preloaded: in memory, its objects not created yet. Activating it is almost instant.</summary>
        Ready,

        /// <summary>In memory, its objects created.</summary>
        Loaded,

        /// <summary>Being unloaded.</summary>
        Unloading,
    }

    /// <summary>Which scenes load first when several wait. Scenes of the same priority load in request order.</summary>
    public enum LoadPriority
    {
        /// <summary>Loads after the others: far proxies, decoration.</summary>
        Low,

        /// <summary>The default.</summary>
        Normal,

        /// <summary>Loads first: the zone the player stands in, the level behind a loading screen.</summary>
        High,
    }

    internal enum Goal
    {
        Load,
        Unload,
        Preload,
    }

    internal sealed class SceneEntry
    {
        #region Public

        public readonly string m_path;
        public int m_references;
        public int m_preloads;
        public LoadPriority m_priority = LoadPriority.Normal;
        public SceneState m_state;
        public ISceneHandle m_handle;
        public bool m_preloading;
        public bool m_failed;
        public int m_readyGates;
        public int m_unloadGates;
        public bool m_unloadAnnounced;
        public bool m_detached;
        public double m_startedAt;

        public bool IsWanted => m_references > 0;

        public SceneState Target => m_references > 0 ? SceneState.Loaded : m_preloads > 0 ? SceneState.Ready : SceneState.Unloaded;

        public bool IsStable => m_state == SceneState.Loaded || m_state == SceneState.Unloaded || m_state == SceneState.Ready;

        public bool IsSettled => m_failed || m_detached || (IsStable && SatisfiedBy(m_state, Target));

        #endregion


        #region Main API

        public SceneEntry(string path, bool alreadyLoaded)
        {
            m_path = path;
            m_state = alreadyLoaded ? SceneState.Loaded : SceneState.Unloaded;
        }

        public static bool SatisfiedBy(SceneState state, SceneState target) =>
            state == target || (target == SceneState.Ready && state == SceneState.Loaded);

        public float ProgressTowards(Goal goal)
        {
            if (m_failed || m_detached) return 1f;
            if (goal == Goal.Unload) return m_state == SceneState.Unloaded ? 1f : m_state == SceneState.Unloading && m_handle != null ? UnityEngine.Mathf.Clamp01(m_handle.Progress) * 0.99f : 0f;
            if (m_state == SceneState.Loaded || (goal == Goal.Preload && m_state == SceneState.Ready)) return 1f;
            if (m_state == SceneState.Ready) return 0.9f;
            if (m_state != SceneState.Loading || m_handle == null) return 0f;

            return UnityEngine.Mathf.Clamp01(m_handle.Progress / 0.9f) * (goal == Goal.Preload ? 0.99f : 0.9f);
        }

        #endregion
    }
}
