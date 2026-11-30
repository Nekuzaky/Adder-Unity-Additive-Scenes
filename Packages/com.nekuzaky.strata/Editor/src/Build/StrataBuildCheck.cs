using System.Linq;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Nekuzaky.Strata.Editor
{
    /// <summary>
    /// Before every player build: refreshes the scene paths stored in Scene Sets (scenes may have been moved)
    /// and warns about scenes a set uses that the build does not include.
    /// </summary>
    internal sealed class StrataBuildCheck : IPreprocessBuildWithReport
    {
        #region Public

        public int callbackOrder => 0;

        #endregion


        #region Main API

        public void OnPreprocessBuild(BuildReport report)
        {
            var refreshed = SceneSetTools.RefreshPaths();
            if (refreshed > 0) Debug.Log($"[Strata] Updated the scene paths of {refreshed} Scene Set(s) before the build.");

            foreach (var set in SceneSetTools.FindAll())
            {
                var missing = SceneSetTools.MissingFromBuild(set);
                if (missing.Count == 0) continue;
                Debug.LogWarning($"[Strata] Scene Set {set.name} uses scenes that are not in the build, they will not load in the player: {string.Join(", ", missing.Select(System.IO.Path.GetFileNameWithoutExtension))}. Use Tools > Strata > Add Scene Sets To Build.", set);
            }
        }

        #endregion
    }
}
