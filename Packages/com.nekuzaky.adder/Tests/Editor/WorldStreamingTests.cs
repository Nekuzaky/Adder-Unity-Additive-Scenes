using NUnit.Framework;
using UnityEngine;

namespace Nekuzaky.Adder.Tests
{
    /// <summary>Far proxies, the zone budget, Adder.IsReady, light probe merging and the debug overlay.</summary>
    public sealed class WorldStreamingTests : Fixture
    {
        #region Main API

        [Test]
        public void IsReady_IsTrueOnlyOnceEverySceneIsIn()
        {
            var terrain = Set("Terrain", "Terrain");
            var forest = Set("Forest", "Forest");
            forest.m_includes = new[] { terrain };

            Assert.IsFalse(Adder.IsReady(forest));
            Adder.Load(forest);
            Step();
            Assert.IsTrue(Adder.IsLoaded(forest));
            Assert.IsFalse(Adder.IsReady(forest), "Requested is not ready.");

            Settle();
            Assert.IsTrue(Adder.IsReady(forest));

            Adder.Unload(forest);
            Assert.IsFalse(Adder.IsReady(forest));
            Settle();
            Assert.IsFalse(Adder.IsReady(forest));
            Assert.IsFalse(Adder.IsReady(null));
        }

        [Test]
        public void Proxy_ShowsFromAfarAndNeverLeavesAHole()
        {
            var zone = Zone("Chunk", Vector3.zero, proxy: "ChunkFar");
            var player = Source(new Vector3(500f, 0f, 0f));

            Frame();
            Assert.IsFalse(zone.HoldsSet || zone.HoldsProxy);
            CollectionAssert.IsEmpty(Backend.m_loaded);

            // 35 m from the box: inside the proxy distance (50 m), outside the unload distance (15 m).
            player.transform.position = new Vector3(40f, 0f, 0f);
            Frame();
            Assert.IsTrue(zone.HoldsProxy);
            Assert.IsFalse(zone.HoldsSet);
            CollectionAssert.AreEquivalent(new[] { "ChunkFar" }, Backend.m_loaded);

            // Walk in: the proxy stays until the zone is in.
            player.transform.position = new Vector3(9f, 0f, 0f);
            StreamingSystem.Tick(budget: 64);
            Step();
            Assert.IsTrue(zone.HoldsSet && zone.HoldsProxy);
            CollectionAssert.Contains(Backend.m_loaded, "ChunkFar", "The proxy is still shown while the zone loads.");
            Settle();
            AssertCovered();
            Frame();
            CollectionAssert.AreEquivalent(new[] { "Chunk" }, Backend.m_loaded, "Once the zone is in, the proxy goes.");
            Assert.IsFalse(zone.HoldsProxy);

            // Walk out: the zone stays until the proxy is in.
            player.transform.position = new Vector3(40f, 0f, 0f);
            StreamingSystem.Tick(budget: 64);
            Step();
            Assert.IsFalse(zone.IsInRange);
            Assert.IsTrue(zone.HoldsSet, "The zone keeps its set while the proxy loads.");
            Settle();
            AssertCovered();
            Frame();
            CollectionAssert.AreEquivalent(new[] { "ChunkFar" }, Backend.m_loaded);

            // Far away: nothing.
            player.transform.position = new Vector3(500f, 0f, 0f);
            Frame();
            CollectionAssert.IsEmpty(Backend.m_loaded);
            Assert.IsFalse(zone.HoldsSet || zone.HoldsProxy);
        }

        [Test]
        public void Proxy_KeepsTheZonesHysteresisGap()
        {
            var zone = Zone("Chunk", Vector3.zero, proxy: "ChunkFar");
            var player = Source(new Vector3(45f, 0f, 0f)); // 40 m: inside 50.

            Frame();
            Assert.IsTrue(zone.HoldsProxy);

            player.transform.position = new Vector3(63f, 0f, 0f); // 58 m: past 50, inside 50 + (15 - 5).
            Frame();
            Assert.IsTrue(zone.HoldsProxy);

            player.transform.position = new Vector3(67f, 0f, 0f); // 62 m.
            Frame();
            Assert.IsFalse(zone.HoldsProxy);
        }

        [Test]
        public void Proxy_TeleportingInLoadsTheZoneWhileTheProxyIsStillLoading()
        {
            var zone = Zone("Chunk", Vector3.zero, proxy: "ChunkFar");
            var player = Source(new Vector3(40f, 0f, 0f));
            StreamingSystem.Tick(budget: 64);
            Step();

            player.transform.position = Vector3.zero;
            Frame();
            Frame();

            Assert.IsTrue(zone.HoldsSet);
            Assert.IsFalse(zone.HoldsProxy);
            CollectionAssert.AreEquivalent(new[] { "Chunk" }, Backend.m_loaded);
        }

        [Test]
        public void Zone_EventsFollowTheSetItHolds()
        {
            var zone = Zone("Chunk", Vector3.zero, proxy: null);
            var loaded = 0;
            var unloaded = 0;
            zone.m_onLoaded.AddListener(() => loaded++);
            zone.m_onUnloaded.AddListener(() => unloaded++);
            var player = Source(Vector3.zero);

            Frame();
            Assert.AreEqual((1, 0), (loaded, unloaded));

            player.transform.position = new Vector3(500f, 0f, 0f);
            Frame();
            Assert.AreEqual((1, 1), (loaded, unloaded));
        }

        [Test]
        public void ZoneBudget_KeepsTheClosestZones()
        {
            var zones = new StreamingZone[4];
            for (var i = 0; i < zones.Length; i++) zones[i] = Zone("Chunk" + i, new Vector3(i * 20f, 0f, 0f), proxy: null, load: 60f, unload: 80f);
            var player = Source(Vector3.zero);

            Frame(maxZones: 2);
            Assert.IsTrue(zones[0].IsInRange && zones[1].IsInRange);
            Assert.IsFalse(zones[2].IsInRange || zones[3].IsInRange);
            CollectionAssert.AreEquivalent(new[] { "Chunk0", "Chunk1" }, Backend.m_loaded);

            player.transform.position = new Vector3(60f, 0f, 0f);
            Frame(maxZones: 2);
            Frame(maxZones: 2);
            Assert.IsTrue(zones[2].IsInRange && zones[3].IsInRange);
            Assert.IsFalse(zones[0].IsInRange || zones[1].IsInRange);
            CollectionAssert.AreEquivalent(new[] { "Chunk2", "Chunk3" }, Backend.m_loaded);
        }

        [Test]
        public void ZoneBudget_NeverHoldsMoreThanTheLimit()
        {
            var zones = new StreamingZone[8];
            for (var i = 0; i < zones.Length; i++) zones[i] = Zone("Chunk" + i, new Vector3(i * 12f, 0f, 0f), proxy: null, load: 200f, unload: 220f);
            var player = Source(Vector3.zero);

            for (var step = 0; step < 20; step++)
            {
                player.transform.position = new Vector3(step * 5f, 0f, 0f);
                StreamingSystem.Tick(budget: 3, deltaTime: 0f, maxZones: 3);
                Settle();
                Assert.LessOrEqual(System.Array.FindAll(zones, zone => zone.IsInRange).Length, 3);
                Assert.LessOrEqual(Backend.m_loaded.Count, 3);
            }
        }

        [Test]
        public void LightProbes_MergeOnceTheBatchIsOver()
        {
            var stats = new AdderStats();
            LightProbeMerger.MarkPending();

            Assert.IsFalse(LightProbeMerger.Tick(enabled: true, busy: true, stats), "Not while scenes are moving.");
            Assert.IsTrue(LightProbeMerger.IsPending);
            Assert.IsTrue(LightProbeMerger.Tick(enabled: true, busy: false, stats));
            Assert.IsFalse(LightProbeMerger.IsPending);
            Assert.AreEqual(1, stats.LightProbeMerges);
            Assert.IsFalse(LightProbeMerger.Tick(enabled: true, busy: false, stats), "Once per change.");

            LightProbeMerger.MarkPending();
            Assert.IsFalse(LightProbeMerger.Tick(enabled: false, busy: false, stats), "Off in the settings.");
            Assert.IsFalse(LightProbeMerger.IsPending);
            Assert.AreEqual(1, stats.LightProbeMerges);
        }

        [Test]
        public void DebugOverlay_ListsScenesZonesAndCounters()
        {
            var host = Track(new GameObject("Overlay"));
            var overlay = host.AddComponent<AdderDebugOverlay>();
            Zone("Chunk", Vector3.zero, proxy: "ChunkFar");
            Source(new Vector3(40f, 0f, 0f));
            Frame();

            overlay.Refresh();

            StringAssert.Contains("idle", overlay.Text);
            StringAssert.Contains("ChunkFar", overlay.Text);
            StringAssert.Contains("1 loaded", overlay.Text);
            StringAssert.Contains("0/1 in range, 1 as proxy, 1 source", overlay.Text);
            StringAssert.Contains("Loads 1", overlay.Text);
        }

        #endregion


        #region Tools and Utilities

        private StreamingZone Zone(string scene, Vector3 position, string proxy, float load = 5f, float unload = 15f)
        {
            var host = Track(new GameObject("Zone " + scene));
            host.transform.position = position;
            var zone = host.AddComponent<StreamingZone>();
            zone.m_sceneSet = Set(scene, scene);
            zone.m_proxySet = proxy != null ? Set(proxy, proxy) : null;
            zone.m_proxyDistance = 50f;
            zone.m_size = Vector3.one * 10f;
            zone.m_loadDistance = load;
            zone.m_unloadDistance = unload;
            zone.m_minimumLoadedTime = 0f;
            StreamingSystem.Register(zone);
            return zone;
        }

        private GameObject Source(Vector3 position)
        {
            var host = Track(new GameObject("Source"));
            host.transform.position = position;
            StreamingSystem.Register(host.AddComponent<StreamingSource>());
            return host;
        }

        private void Frame(int maxZones = 0)
        {
            StreamingSystem.Tick(budget: 64, deltaTime: 0f, maxZones: maxZones);
            Settle();
        }

        /// <summary>The zone or its proxy is shown: walking in or out never leaves an empty spot.</summary>
        private void AssertCovered() => Assert.IsTrue(Backend.m_loaded.Contains("Chunk") || Backend.m_loaded.Contains("ChunkFar"));

        #endregion
    }
}
