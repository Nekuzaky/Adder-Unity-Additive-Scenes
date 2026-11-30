namespace Nekuzaky.Adder
{
    /// <summary>Where a scene is in its life, as Adder sees it.</summary>
    public enum SceneState
    {
        Unloaded,
        Loading,
        Loaded,
        Unloading,
    }

    /// <summary>
    /// One scene tracked by the <see cref="SceneDirector"/>: how many requests hold it and what it is doing.
    /// </summary>
    internal sealed class SceneEntry
    {
        #region Public

        public readonly string m_path;
        public int m_references;
        public SceneState m_state;
        public ISceneHandle m_handle;
        public bool m_failed;
        public bool m_detached;
        public double m_startedAt;

        public bool IsWanted => m_references > 0;

        public bool IsStable => m_state == SceneState.Loaded || m_state == SceneState.Unloaded;

        public bool IsSettled => m_failed || m_detached || (IsStable && (m_state == SceneState.Loaded) == IsWanted);

        #endregion


        #region Main API

        public SceneEntry(string path, bool alreadyLoaded)
        {
            m_path = path;
            m_state = alreadyLoaded ? SceneState.Loaded : SceneState.Unloaded;
        }

        /// <summary>Progress of this scene towards being loaded (<paramref name="load"/>) or unloaded.</summary>
        public float ProgressTowards(bool load)
        {
            if (m_failed || m_detached) return 1f;
            var target = load ? SceneState.Loaded : SceneState.Unloaded;
            if (m_state == target) return 1f;

            var moving = load ? SceneState.Loading : SceneState.Unloading;
            if (m_state != moving || m_handle == null) return 0f;

            // Unity reports 0.9 when a load is ready to activate: stretch it to the full range.
            var progress = m_handle.Progress;
            return load ? UnityEngine.Mathf.Clamp01(progress / 0.9f) * 0.99f : UnityEngine.Mathf.Clamp01(progress) * 0.99f;
        }

        #endregion
    }
}
