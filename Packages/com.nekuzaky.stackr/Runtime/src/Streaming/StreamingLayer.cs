using UnityEngine;

namespace Nekuzaky.Stackr
{
    /// <summary>
    /// Distances shared by many Streaming Zones: terrain loads from far, props from near. A zone with a layer uses the
    /// layer's distances instead of its own, so changing the layer retunes every zone on it.
    /// </summary>
    [CreateAssetMenu(fileName = "SO_StreamingLayer", menuName = "Stackr/Streaming Layer", order = 3)]
    public sealed class StreamingLayer : ScriptableObject
    {
        #region Public

        [Header("Distances")]
        [Tooltip("Zones load when a source comes this close to their box.")]
        [Min(0f)] public float m_loadDistance = 25f;

        [Tooltip("Zones unload when every source is farther than this. Keep it above the load distance.")]
        [Min(0f)] public float m_unloadDistance = 40f;

        [Tooltip("Far proxies load within this distance. At least the unload distance.")]
        [Min(0f)] public float m_proxyDistance = 150f;

        [Tooltip("Zones stay loaded at least this long, in seconds.")]
        [Min(0f)] public float m_minimumLoadedTime = 3f;

        #endregion


        #region Unity API

        private void OnValidate()
        {
            m_unloadDistance = Mathf.Max(m_unloadDistance, m_loadDistance);
            m_proxyDistance = Mathf.Max(m_proxyDistance, m_unloadDistance);
        }

        #endregion
    }
}
