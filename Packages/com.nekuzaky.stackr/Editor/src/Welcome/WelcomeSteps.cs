using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Stackr.Editor
{
    internal readonly struct WelcomeStatus
    {
        #region Public

        public readonly bool m_settings;
        public readonly bool m_bootSet;
        public readonly int m_sets;
        public readonly int m_zones;
        public readonly string m_demoBoot;

        public bool SetUp => m_settings && m_bootSet;

        #endregion


        #region Main API

        public WelcomeStatus(bool settings, bool bootSet, int sets, int zones, string demoBoot)
        {
            m_settings = settings;
            m_bootSet = bootSet;
            m_sets = sets;
            m_zones = zones;
            m_demoBoot = demoBoot;
        }

        #endregion
    }

    internal static class WelcomeSteps
    {
        #region Public

        public const string DemoScene = "SC_Boot";
        public const string SamplesFolder = "Assets/Samples";

        #endregion


        #region Main API

        public static WelcomeStatus Read()
        {
            var settings = StackrSettingsProvider.Find();
            return Evaluate(settings, SceneSetCache.Sets.Count, CountZones(OpenScenes()), FindDemoBoot(DemoCandidates()));
        }

        public static WelcomeStatus Evaluate(StackrProjectSettings settings, int sets, int zones, string demoBoot) =>
            new(settings != null, settings != null && settings.m_bootSet != null, sets, zones, demoBoot);

        public static int CountZones(IEnumerable<Scene> scenes)
        {
            var count = 0;
            foreach (var scene in scenes)
            {
                if (!scene.IsValid() || !scene.isLoaded) continue;
                count += CountZones(scene.GetRootGameObjects());
            }
            return count;
        }

        public static int CountZones(IEnumerable<GameObject> roots) =>
            roots.Where(root => root != null).Sum(root => root.GetComponentsInChildren<StreamingZone>(includeInactive: true).Length);

        public static string FindDemoBoot(IEnumerable<string> scenePaths) => scenePaths
            .Where(IsDemoBoot)
            .OrderByDescending(path => path, System.StringComparer.Ordinal)
            .FirstOrDefault();

        public static bool IsDemoBoot(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            var normalized = path.Replace('\\', '/');
            return normalized.StartsWith(SamplesFolder + "/Stackr/", System.StringComparison.Ordinal)
                && normalized.EndsWith("/" + DemoScene + ".unity", System.StringComparison.Ordinal);
        }

        #endregion


        #region Tools and Utilities

        private static IEnumerable<Scene> OpenScenes()
        {
            for (var i = 0; i < SceneManager.sceneCount; i++) yield return SceneManager.GetSceneAt(i);
        }

        private static IEnumerable<string> DemoCandidates()
        {
            if (!AssetDatabase.IsValidFolder(SamplesFolder)) return Enumerable.Empty<string>();
            return AssetDatabase.FindAssets($"{DemoScene} t:SceneAsset", new[] { SamplesFolder }).Select(AssetDatabase.GUIDToAssetPath);
        }

        #endregion
    }
}
