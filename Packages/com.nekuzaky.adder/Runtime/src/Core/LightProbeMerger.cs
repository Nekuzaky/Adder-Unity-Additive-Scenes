using UnityEngine;

namespace Nekuzaky.Adder
{
    /// <summary>
    /// Merges the light probes of additively loaded scenes. Unity only raises
    /// <see cref="LightProbes.needsRetetrahedralization"/> when scenes with probes come or go; the merge waits for
    /// the end of the batch so a level of ten scenes is merged once, not ten times.
    /// </summary>
    internal static class LightProbeMerger
    {
        #region Public

        /// <summary>True when probes came or went and the merge has not run yet.</summary>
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

        /// <summary>Starts the merge once nothing loads or unloads any more. Returns true when it started one.</summary>
        public static bool Tick(bool enabled, bool busy, AdderStats stats)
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
