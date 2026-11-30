using UnityEngine;

namespace Nekuzaky.Strata
{
    /// <summary>
    /// Ticks Strata once per frame. Created on the first request and kept across scene loads.
    /// </summary>
    [AddComponentMenu("")]
    [DefaultExecutionOrder(-1000)]
    internal sealed class StrataRunner : MonoBehaviour
    {
        #region Unity API

        private void Update()
        {
            StreamingSystem.Tick(Strata.Settings.m_zonesPerFrame);
            Strata.Tick();
        }

        #endregion


        #region Main API

        public static StrataRunner Create()
        {
            var host = new GameObject("[Strata]") { hideFlags = HideFlags.NotEditable };
            DontDestroyOnLoad(host);
            return host.AddComponent<StrataRunner>();
        }

        #endregion
    }
}
