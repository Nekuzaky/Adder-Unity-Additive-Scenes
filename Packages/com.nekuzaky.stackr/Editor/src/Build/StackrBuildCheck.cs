using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Nekuzaky.Stackr.Editor
{
    internal sealed class StackrBuildCheck : IPreprocessBuildWithReport
    {
        #region Public

        public int callbackOrder => 0;

        internal static string[] CapturedScenes { get; set; }

        #endregion


        #region Main API

        public void OnPreprocessBuild(BuildReport report)
        {
            if (StackrSettingsProvider.RefreshCatalog()) Debug.Log("[Stackr] Updated the Scene Set catalog of Project Settings > Stackr before the build.");
            var refreshed = SceneSetTools.RefreshPaths();
            if (refreshed > 0) Debug.Log($"[Stackr] Updated the scene paths of {Ui.Count(refreshed, "Scene Set")} before the build.");

            var inBuild = BuildScenes();
            CapturedScenes = null;
            foreach (var set in SceneSetTools.FindAll())
            {
                var missing = SceneSetTools.MissingFrom(set, inBuild);
                if (missing.Count == 0) continue;
                Debug.LogWarning($"[Stackr] Scene Set {set.name} uses scenes that are not in the build, they will not load in the player: {string.Join(", ", missing.Select(System.IO.Path.GetFileNameWithoutExtension))}. Use Tools > Stackr > Add Scene Sets To Build.", set);
            }
        }

        internal static HashSet<string> BuildScenes()
        {
            var scenes = CapturedScenes ?? EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            return new HashSet<string>(scenes.Select(path => path.Replace('\\', '/')));
        }

        #endregion
    }

    internal sealed class StackrBuildScenes : BuildPlayerProcessor
    {
        #region Public

        public override int callbackOrder => 0;

        #endregion


        #region Main API

        public override void PrepareForBuild(BuildPlayerContext buildPlayerContext) => StackrBuildCheck.CapturedScenes = buildPlayerContext.BuildPlayerOptions.scenes;

        #endregion
    }
}
