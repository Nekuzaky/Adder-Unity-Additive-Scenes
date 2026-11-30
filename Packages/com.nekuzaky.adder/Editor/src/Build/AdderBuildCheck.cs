using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Nekuzaky.Adder.Editor
{
    /// <summary>
    /// Before every player build: refreshes the scene paths stored in Scene Sets (scenes may have been moved)
    /// and warns about scenes a set uses that the build does not include. The scenes of the build are the ones it
    /// was given (a build script, a Build Profile), not only the Build Settings list.
    /// </summary>
    internal sealed class AdderBuildCheck : IPreprocessBuildWithReport
    {
        #region Public

        public int callbackOrder => 0;

        /// <summary>The scenes of the build being made, captured by <see cref="AdderBuildScenes"/>; null if unknown.</summary>
        internal static string[] CapturedScenes { get; set; }

        #endregion


        #region Main API

        public void OnPreprocessBuild(BuildReport report)
        {
            if (AdderSettingsProvider.RefreshCatalog()) Debug.Log("[Adder] Updated the Scene Set catalog of Project Settings > Adder before the build.");
            var refreshed = SceneSetTools.RefreshPaths();
            if (refreshed > 0) Debug.Log($"[Adder] Updated the scene paths of {Ui.Count(refreshed, "Scene Set")} before the build.");

            var inBuild = BuildScenes();
            CapturedScenes = null;
            foreach (var set in SceneSetTools.FindAll())
            {
                var missing = SceneSetTools.MissingFrom(set, inBuild);
                if (missing.Count == 0) continue;
                Debug.LogWarning($"[Adder] Scene Set {set.name} uses scenes that are not in the build, they will not load in the player: {string.Join(", ", missing.Select(System.IO.Path.GetFileNameWithoutExtension))}. Use Tools > Adder > Add Scene Sets To Build.", set);
            }
        }

        /// <summary>The scenes the build includes: those it was given, or the enabled scenes of the Build Settings.</summary>
        internal static HashSet<string> BuildScenes()
        {
            var scenes = CapturedScenes ?? EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            return new HashSet<string>(scenes.Select(path => path.Replace('\\', '/')));
        }

        #endregion
    }

    /// <summary>Captures the scene list of the build about to start, for <see cref="AdderBuildCheck"/>.</summary>
    internal sealed class AdderBuildScenes : BuildPlayerProcessor
    {
        #region Public

        public override int callbackOrder => 0;

        #endregion


        #region Main API

        public override void PrepareForBuild(BuildPlayerContext buildPlayerContext) => AdderBuildCheck.CapturedScenes = buildPlayerContext.BuildPlayerOptions.scenes;

        #endregion
    }
}
