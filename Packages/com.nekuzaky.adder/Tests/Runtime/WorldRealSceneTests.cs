using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder.PlayTests
{
    /// <summary>Far proxies and the debug overlay in Play Mode, with real scenes loaded by SceneManager.</summary>
    [PrebuildSetup(typeof(RealSceneSetup))]
    [PostBuildCleanup(typeof(RealSceneSetup))]
    public sealed class WorldRealSceneTests
    {
        #region Private and Protected

        private readonly System.Collections.Generic.List<Object> _created = new();

        #endregion


        #region Unity API

        [UnityTearDown]
        public IEnumerator Clean()
        {
            foreach (var created in _created)
            {
                if (created != null) Object.Destroy(created);
            }
            _created.Clear();
            yield return null;
            yield return Adder.UnloadAll(includePersistent: true);
            AdderProjectSettings.SetInstance(null);
        }

        #endregion


        #region Main API

        [UnityTest]
        public IEnumerator Proxy_SwapsWithTheZoneWithoutAnEmptyFrame()
        {
            var zone = Zone();
            var source = Source(new Vector3(40f, 0f, 0f));

            yield return WaitFor(() => IsLoaded(RealSceneSetup.Lighting));
            Assert.IsFalse(IsLoaded(RealSceneSetup.Geometry));

            source.position = Vector3.zero;
            yield return WatchCovered(() => IsLoaded(RealSceneSetup.Geometry) && !IsLoaded(RealSceneSetup.Lighting));
            Assert.IsTrue(zone.HoldsSet);
            Assert.IsFalse(zone.HoldsProxy);

            source.position = new Vector3(40f, 0f, 0f);
            yield return WatchCovered(() => IsLoaded(RealSceneSetup.Lighting) && !IsLoaded(RealSceneSetup.Geometry));
            Assert.IsFalse(zone.HoldsSet);
            Assert.IsTrue(zone.HoldsProxy);

            zone.enabled = false;
            yield return WaitFor(() => !Adder.IsBusy && !IsLoaded(RealSceneSetup.Lighting));
            Assert.IsFalse(IsLoaded(RealSceneSetup.Geometry));
        }

        [UnityTest]
        public IEnumerator DebugOverlay_DrawsAndToggles()
        {
            var host = Keep(new GameObject("Overlay"));
            host.SetActive(false);
            var overlay = host.AddComponent<AdderDebugOverlay>();
            overlay.m_dontDestroyOnLoad = false;
#if UNITY_EDITOR
            overlay.m_panelSettings = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>("Packages/com.nekuzaky.adder/Runtime/UI/AdderPanelSettings.asset");
#endif
            host.SetActive(true);
            var level = Keep(SceneSet.Create("Level", RealSceneSetup.Geometry));
            yield return Adder.Load(level);
            overlay.Refresh();
            yield return null;

            var panel = host.GetComponent<UIDocument>().rootVisualElement.Q("adder-debug-overlay");
            Assert.IsNotNull(panel);
            Assert.AreEqual(DisplayStyle.Flex, panel.resolvedStyle.display);
            StringAssert.Contains("Geometry", panel.Q<Label>().text);

            overlay.Visible = false;
            yield return null;
            Assert.AreEqual(DisplayStyle.None, panel.resolvedStyle.display);
        }

        #endregion


        #region Tools and Utilities

        private StreamingZone Zone()
        {
            var host = Keep(new GameObject("Zone"));
            host.SetActive(false);
            var zone = host.AddComponent<StreamingZone>();
            zone.m_sceneSet = Keep(SceneSet.Create("Near", RealSceneSetup.Geometry));
            zone.m_proxySet = Keep(SceneSet.Create("Far", RealSceneSetup.Lighting));
            zone.m_size = Vector3.one * 10f;
            zone.m_loadDistance = 5f;
            zone.m_unloadDistance = 15f;
            zone.m_proxyDistance = 50f;
            zone.m_minimumLoadedTime = 0f;
            host.SetActive(true);
            return zone;
        }

        private Transform Source(Vector3 position)
        {
            var host = Keep(new GameObject("Source"));
            host.transform.position = position;
            host.AddComponent<StreamingSource>().m_lookahead = 0f;
            return host.transform;
        }

        private T Keep<T>(T created) where T : Object
        {
            _created.Add(created);
            return created;
        }

        private static bool IsLoaded(string path) => SceneManager.GetSceneByPath(path).isLoaded;

        /// <summary>Waits for <paramref name="done"/>, checking every frame that the zone or its proxy is shown.</summary>
        private static IEnumerator WatchCovered(System.Func<bool> done)
        {
            for (var frame = 0; frame < 600 && !done(); frame++)
            {
                Assert.IsTrue(IsLoaded(RealSceneSetup.Geometry) || IsLoaded(RealSceneSetup.Lighting), $"Frame {frame}: neither the zone nor its proxy is loaded.");
                yield return null;
            }
            Assert.IsTrue(done(), "Timed out after 600 frames.");
        }

        private static IEnumerator WaitFor(System.Func<bool> condition)
        {
            for (var frame = 0; frame < 600 && !condition(); frame++) yield return null;
            Assert.IsTrue(condition(), "Timed out after 600 frames.");
        }

        #endregion
    }
}
