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
            var settings = Adder.Settings;
            StreamingSystem.Tick(settings.m_zonesPerFrame, Time.deltaTime, settings.m_maxStreamedZones);
            Adder.Tick();
            LightProbeMerger.Tick(settings.m_mergeLightProbes, Adder.IsBusy, Adder.Stats);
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
