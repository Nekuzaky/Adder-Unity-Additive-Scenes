using UnityEngine;

namespace Nekuzaky.Stackr.Examples
{
    public sealed class ZoneFromCode : MonoBehaviour
    {
        #region Public

        [Header("Chunk")]
        [Tooltip("The set streamed around this object.")]
        public SceneSet m_chunk;

        [Tooltip("Its light stand-in, shown from afar. Optional.")]
        public SceneSet m_chunkFar;

        #endregion


        #region Unity API

        private void Awake()
        {
            var zone = gameObject.AddComponent<StreamingZone>();
            zone.m_sceneSet = m_chunk;
            zone.m_proxySet = m_chunkFar;
            zone.m_size = new Vector3(40f, 20f, 40f);
            zone.m_loadDistance = 20f;
            zone.m_unloadDistance = 32f;
            zone.m_proxyDistance = 120f;
        }

        #endregion
    }
}
