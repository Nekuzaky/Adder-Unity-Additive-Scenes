using UnityEngine;

namespace Nekuzaky.Adder
{
    /// <summary>
    /// Ticks Adder once per frame. Created on the first request and kept across scene loads.
    /// </summary>
    [AddComponentMenu("")]
    [DefaultExecutionOrder(-1000)]
    internal sealed class AdderRunner : MonoBehaviour
    {
        #region Unity API

        private void Update()
        {
            TransitionPlayer.Tick(Time.unscaledDeltaTime, gameObject);
            StreamingSystem.Tick(Adder.Settings.m_zonesPerFrame, Time.deltaTime);
            Adder.Tick();
        }

        #endregion


        #region Main API

        public static AdderRunner Create()
        {
            var host = new GameObject("[Adder]") { hideFlags = HideFlags.NotEditable };
            DontDestroyOnLoad(host);
            return host.AddComponent<AdderRunner>();
        }

        #endregion
    }
}
