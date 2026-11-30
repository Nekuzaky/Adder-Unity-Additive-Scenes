using NUnit.Framework;
using UnityEngine;

namespace Nekuzaky.Adder.Tests
{
    public sealed class StreamingTests : Fixture
    {
        #region Main API

        [Test]
        public void Hysteresis_LoadsInsideTheLoadDistanceAndUnloadsBeyondTheUnloadDistance()
        {
            Assert.IsTrue(StreamingSystem.ShouldBeLoaded(loaded: false, sqrDistance: 10f * 10f, loadDistance: 20f, unloadDistance: 30f));
            Assert.IsFalse(StreamingSystem.ShouldBeLoaded(loaded: false, sqrDistance: 25f * 25f, loadDistance: 20f, unloadDistance: 30f));
            Assert.IsTrue(StreamingSystem.ShouldBeLoaded(loaded: true, sqrDistance: 25f * 25f, loadDistance: 20f, unloadDistance: 30f));
            Assert.IsFalse(StreamingSystem.ShouldBeLoaded(loaded: true, sqrDistance: 31f * 31f, loadDistance: 20f, unloadDistance: 30f));
        }

        [Test]
        public void Zone_LoadsWhenASourceComesCloseAndUnloadsWhenItLeaves()
        {
            var zone = Zone(Set("Chunk", "Chunk"), Vector3.zero, size: 10f, load: 5f, unload: 15f);
            var player = Source(new Vector3(100f, 0f, 0f));

            Frame();
            Assert.IsFalse(zone.IsInRange);

            player.transform.position = new Vector3(9f, 0f, 0f); // 4 m from the box.
            Frame();
            Assert.IsTrue(zone.IsInRange);
            CollectionAssert.Contains(Backend.m_loaded, "Chunk");

            player.transform.position = new Vector3(15f, 0f, 0f); // 10 m: between the two distances.
            Frame();
            Assert.IsTrue(zone.IsInRange, "The zone keeps its set between the load and the unload distance.");

            player.transform.position = new Vector3(25f, 0f, 0f); // 20 m.
            Frame();
            Assert.IsFalse(zone.IsInRange);
            CollectionAssert.DoesNotContain(Backend.m_loaded, "Chunk");
        }

        [Test]
        public void Zone_FollowsTheClosestOfSeveralSources()
        {
            var zone = Zone(Set("Chunk", "Chunk"), Vector3.zero, size: 10f, load: 5f, unload: 15f);
            Source(new Vector3(500f, 0f, 0f));
            Source(new Vector3(0f, 0f, 7f));

            Frame();

            Assert.IsTrue(zone.IsInRange);
        }

        [Test]
        public void Zone_UsesItsRotatedAndScaledBox()
        {
            var zone = Zone(Set("Chunk", "Chunk"), Vector3.zero, size: 10f, load: 0f, unload: 0f);
            zone.m_size = new Vector3(40f, 2f, 2f);
            zone.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            zone.transform.localScale = new Vector3(1f, 1f, 1f);
            var player = Source(new Vector3(0f, 0f, 15f));

            Frame();
            Assert.IsTrue(zone.IsInRange, "A box 40 m long turned 90 degrees reaches z = 15.");

            player.transform.position = new Vector3(15f, 0f, 0f);
            Frame();
            Assert.IsFalse(zone.IsInRange);
        }

        [Test]
        public void ZonesSharingAScene_LoadItOnce()
        {
            var west = Zone(Set("West", "Terrain", "West"), new Vector3(-10f, 0f, 0f), size: 10f, load: 5f, unload: 10f);
            var east = Zone(Set("East", "Terrain", "East"), new Vector3(10f, 0f, 0f), size: 10f, load: 5f, unload: 10f);
            Source(Vector3.zero);

            Frame();

            Assert.IsTrue(west.IsInRange && east.IsInRange);
            Assert.AreEqual(1, Backend.m_log.FindAll(line => line == "load Terrain").Count);
        }

        [Test]
        public void Budget_ChecksAFixedNumberOfZonesPerFrame()
        {
            var zones = new StreamingZone[10];
            for (var i = 0; i < zones.Length; i++) zones[i] = Zone(Set("Chunk" + i, "Chunk" + i), Vector3.zero, size: 10f, load: 5f, unload: 10f);
            Source(Vector3.zero);

            StreamingSystem.Tick(budget: 4);
            Assert.AreEqual(4, System.Array.FindAll(zones, zone => zone.IsInRange).Length);
            StreamingSystem.Tick(budget: 4);
            StreamingSystem.Tick(budget: 4);
            Assert.AreEqual(10, System.Array.FindAll(zones, zone => zone.IsInRange).Length);
        }

        [Test]
        public void NoSource_KeepsZonesAsTheyAre()
        {
            var zone = Zone(Set("Chunk", "Chunk"), Vector3.zero, size: 10f, load: 5f, unload: 10f);
            var player = Source(Vector3.zero);
            Frame();
            Assert.IsTrue(zone.IsInRange);

            StreamingSystem.Unregister(player.GetComponent<StreamingSource>());
            Frame();

            Assert.IsTrue(zone.IsInRange);
        }

        #endregion


        #region Tools and Utilities

        private StreamingZone Zone(SceneSet set, Vector3 position, float size, float load, float unload)
        {
            var host = Track(new GameObject("Zone " + set.name));
            host.transform.position = position;
            var zone = host.AddComponent<StreamingZone>();
            zone.m_sceneSet = set;
            zone.m_size = Vector3.one * size;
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

        private void Frame()
        {
            StreamingSystem.Tick(budget: 64);
            Settle();
        }

        #endregion
    }
}
