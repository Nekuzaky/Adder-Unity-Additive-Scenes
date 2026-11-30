namespace Nekuzaky.Adder
{
    /// <summary>Where a scene is in its life, as Adder sees it.</summary>
    public enum SceneState
    {
        Unloaded,
        Loading,

        /// <summary>Preloaded: in memory, its objects not created yet. Activating it is almost instant.</summary>
        Ready,
        Loaded,
        Unloading,
    }

    /// <summary>Which scenes load first when several wait. Scenes of the same priority load in request order.</summary>
    public enum LoadPriority
    {
        Low,
        Normal,
        High,
    }

    /// <summary>What a request wants from one of its scenes.</summary>
    internal enum Goal
    {
        Load,
        Unload,
        Preload,
    }

    /// <summary>
    /// One scene tracked by the <see cref="SceneDirector"/>: how many requests hold it loaded or preloaded,
    /// and what it is doing.
    /// </summary>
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
        public bool m_detached;
        public double m_startedAt;

        public bool IsWanted => m_references > 0;

        /// <summary>The state the holders want: Loaded if anything loads it, Ready if only preloads hold it.</summary>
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

        /// <summary>True when <paramref name="state"/> gives what <paramref name="target"/> asks (a loaded scene is also preloaded).</summary>
        public static bool SatisfiedBy(SceneState state, SceneState target) =>
            state == target || (target == SceneState.Ready && state == SceneState.Loaded);

        /// <summary>Progress of this scene towards <paramref name="goal"/>, from 0 to 1.</summary>
        public float ProgressTowards(Goal goal)
        {
            if (m_failed || m_detached) return 1f;
            if (goal == Goal.Unload) return m_state == SceneState.Unloaded ? 1f : m_state == SceneState.Unloading && m_handle != null ? UnityEngine.Mathf.Clamp01(m_handle.Progress) * 0.99f : 0f;
            if (m_state == SceneState.Loaded || (goal == Goal.Preload && m_state == SceneState.Ready)) return 1f;
            if (m_state == SceneState.Ready) return 0.9f;
            if (m_state != SceneState.Loading || m_handle == null) return 0f;

            // Unity reports 0.9 when a load is ready to activate: stretch it to the full range.
            return UnityEngine.Mathf.Clamp01(m_handle.Progress / 0.9f) * (goal == Goal.Preload ? 0.99f : 0.9f);
        }

        #endregion
    }
}
