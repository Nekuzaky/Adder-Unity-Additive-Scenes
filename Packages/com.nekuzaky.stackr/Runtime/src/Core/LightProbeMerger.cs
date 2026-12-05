using UnityEngine;

namespace Nekuzaky.Stackr
{
    internal static class LightProbeMerger
    {
        #region Public

        public static bool IsPending { get; private set; }

        #endregion


        #region Unity API

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsPending = false;
            LightProbes.needsRetetrahedralization -= MarkPending;
            LightProbes.needsRetetrahedralization += MarkPending;
        }

        #endregion


        #region Main API

        public static void MarkPending() => IsPending = true;

        public static bool Tick(bool enabled, bool busy, StackrStats stats)
        {
            if (!IsPending || busy) return false;
            IsPending = false;
            if (!enabled) return false;
            LightProbes.TetrahedralizeAsync();
            stats?.RecordLightProbes();
            return true;
        }

        #endregion
    }
}
