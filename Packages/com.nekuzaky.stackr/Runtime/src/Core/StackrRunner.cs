using UnityEngine;

namespace Nekuzaky.Stackr
{
    [AddComponentMenu("")]
    [DefaultExecutionOrder(-1000)]
    internal sealed class StackrRunner : MonoBehaviour
    {
        #region Unity API

        private void Update()
        {
            TransitionPlayer.Tick(Time.unscaledDeltaTime, gameObject);
            var settings = Stackr.Settings;
            StreamingSystem.UpdateMemoryBudget(settings.m_memoryBudgetMB);
            StreamingSystem.Tick(settings.m_zonesPerFrame, Time.deltaTime, settings.m_maxStreamedZones);
            Stackr.Tick();
            LightProbeMerger.Tick(settings.m_mergeLightProbes, Stackr.IsBusy, Stackr.Stats);
        }

        #endregion


        #region Main API

        public static StackrRunner Create()
        {
            var host = new GameObject("[Stackr]") { hideFlags = HideFlags.NotEditable };
            DontDestroyOnLoad(host);
            return host.AddComponent<StackrRunner>();
        }

        #endregion
    }
}
