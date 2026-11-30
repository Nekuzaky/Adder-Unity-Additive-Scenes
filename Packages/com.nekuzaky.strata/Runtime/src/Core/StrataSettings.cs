using System;
using UnityEngine;

namespace Nekuzaky.Strata
{
    /// <summary>
    /// How Strata schedules loads and unloads. Change them through <see cref="Strata.Settings"/>.
    /// </summary>
    [Serializable]
    public sealed class StrataSettings
    {
        #region Public

        [Header("Scheduling")]
        [Tooltip("Scene loads in flight at the same time. Unity integrates scenes one by one on the main thread, so more than 2 rarely helps.")]
        [Min(1)] public int m_maxConcurrentLoads = 2;

        [Tooltip("Wait for unloads to finish before loading new scenes, so the old and the new level are never in memory together.")]
        public bool m_unloadBeforeLoad = true;

        [Tooltip("Release textures, meshes and clips nothing uses any more once a batch of unloads is over (one pass, not one per scene).")]
        public bool m_unloadUnusedAssets = true;

        [Space(10), Header("Loading")]
        [Tooltip("Application.backgroundLoadingPriority while Strata is busy. High loads faster but costs more frame time: use it behind a loading screen.")]
        public ThreadPriority m_loadingPriority = ThreadPriority.Normal;

        [Space(10), Header("Streaming")]
        [Tooltip("Streaming Zones checked per frame. Zones are checked in turn, so the cost stays flat however many there are.")]
        [Min(1)] public int m_zonesPerFrame = 16;

        #endregion
    }
}
