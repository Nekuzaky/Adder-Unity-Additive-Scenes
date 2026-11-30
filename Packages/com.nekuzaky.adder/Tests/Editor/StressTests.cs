using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Nekuzaky.Adder.Tests
{
    /// <summary>
    /// A random world: 200 zones sharing terrain scenes, half with far proxies, several players walking and
    /// teleporting, loads finishing out of order, with and without a zone budget. Every frame checks that Adder
    /// holds exactly what the zones hold, never loads a scene twice, keeps the budget and never leaves a hole.
    /// </summary>
    public sealed class StressTests : Fixture
    {
        #region Private and Protected

        private const int Columns = 20;
        private const int Rows = 10;
        private const float Spacing = 30f;
        private const int Frames = 1500;

        #endregion


        #region Main API

        [TestCase(1, 0)]
        [TestCase(2, 0)]
        [TestCase(3, 12)]
        [TestCase(4, 6)]
        [TestCase(5, 0)]
        public void RandomWorld_KeepsEveryInvariant(int seed, int maxZones)
        {
            var random = new System.Random(seed);
            var zones = BuildWorld(random);
            var sources = new List<Transform>();
            for (var i = 0; i < 3; i++) sources.Add(Source(RandomPoint(random)));
            var sets = new HashSet<SceneSet>();
            foreach (var zone in zones)
            {
                sets.Add(zone.m_sceneSet);
                if (zone.m_proxySet != null) sets.Add(zone.m_proxySet);
            }
            var covered = new bool[zones.Count];

            for (var frame = 0; frame < Frames; frame++)
            {
                foreach (var source in sources) Move(source, random);
                StreamingSystem.Tick(budget: 16, deltaTime: 0f, maxZones: maxZones);
                Director.Tick();
                Backend.CompleteSome(random, 0.5);

                AssertHolds(zones, sets, frame);
                if (maxZones > 0) Assert.LessOrEqual(InRange(zones), maxZones, $"Frame {frame}: zone budget exceeded.");
                for (var i = 0; i < zones.Count; i++)
                {
                    var zone = zones[i];
                    var now = IsCovered(zone);
                    if (covered[i] && zone.m_proxySet != null && (zone.IsInRange || zone.HoldsProxy))
                        Assert.IsTrue(now, $"Frame {frame}: {zone.name} was shown and is still wanted, but neither its set nor its proxy is in.");
                    covered[i] = now;
                }
            }
            Assert.AreEqual(0, Backend.m_doubleLoads, "A scene was loaded while already loaded.");

            // Players stop: once everything settles, exactly the held sets are in memory.
            for (var i = 0; i < 40; i++)
            {
                StreamingSystem.Tick(budget: 16, deltaTime: 0f, maxZones: maxZones);
                Settle();
            }
            AssertHolds(zones, sets, Frames);
            var expected = new HashSet<string>();
            foreach (var set in sets)
            {
                if (Director.HolderCount(set) == 0) continue;
                foreach (var held in set.CollectSets())
                {
                    foreach (var reference in held.m_scenes) expected.Add(reference.Path);
                }
            }
            CollectionAssert.AreEquivalent(expected, Backend.m_loaded, "Memory holds exactly the scenes of the held sets.");
            foreach (var zone in zones)
            {
                if (zone.IsInRange) Assert.IsTrue(Adder.IsReady(zone.m_sceneSet), $"{zone.name} is in range but not loaded.");
                else if (zone.HoldsProxy) Assert.IsTrue(Adder.IsReady(zone.m_proxySet), $"{zone.name} shows its proxy but it is not loaded.");
                Assert.IsFalse(!zone.IsInRange && zone.HoldsSet && zone.HoldsProxy, $"{zone.name} still holds both once settled.");
            }

            // Everything goes: nothing stays in memory.
            StreamingSystem.Clear();
            Adder.UnloadAll(includePersistent: true);
            Settle();
            CollectionAssert.IsEmpty(Backend.m_loaded);
        }

        #endregion


        #region Tools and Utilities

        private List<StreamingZone> BuildWorld(System.Random random)
        {
            var zones = new List<StreamingZone>();
            var terrains = new Dictionary<int, SceneSet>();
            for (var x = 0; x < Columns; x++)
            {
                for (var z = 0; z < Rows; z++)
                {
                    var name = $"C{x}_{z}";
                    var region = x / 4 * 100 + z / 4;
                    if (!terrains.TryGetValue(region, out var terrain)) terrains[region] = terrain = Set("Terrain" + region, "Terrain" + region);

                    var host = Track(new GameObject(name));
                    host.transform.position = new Vector3(x * Spacing, 0f, z * Spacing);
                    var zone = host.AddComponent<StreamingZone>();
                    zone.m_sceneSet = Set(name, name);
                    zone.m_sceneSet.m_includes = new[] { terrain };
                    if (random.NextDouble() < 0.5) zone.m_proxySet = Set(name + "Far", name + "Far");
                    zone.m_size = new Vector3(20f, 10f, 20f);
                    zone.m_loadDistance = 5f + (float)random.NextDouble() * 20f;
                    zone.m_unloadDistance = zone.m_loadDistance + 5f + (float)random.NextDouble() * 10f;
                    zone.m_proxyDistance = zone.m_unloadDistance + 20f + (float)random.NextDouble() * 60f;
                    zone.m_minimumLoadedTime = 0f;
                    StreamingSystem.Register(zone);
                    zones.Add(zone);
                }
            }
            return zones;
        }

        private Transform Source(Vector3 position)
        {
            var host = Track(new GameObject("Source"));
            host.transform.position = position;
            StreamingSystem.Register(host.AddComponent<StreamingSource>());
            return host.transform;
        }

        private static void Move(Transform source, System.Random random)
        {
            if (random.NextDouble() < 0.02)
            {
                source.position = RandomPoint(random);
                return;
            }
            var step = new Vector3((float)random.NextDouble() - 0.5f, 0f, (float)random.NextDouble() - 0.5f) * 16f;
            source.position += step;
        }

        private static Vector3 RandomPoint(System.Random random) =>
            new((float)random.NextDouble() * Columns * Spacing, 0f, (float)random.NextDouble() * Rows * Spacing);

        /// <summary>Adder holds each set exactly as many times as the zones hold it.</summary>
        private void AssertHolds(List<StreamingZone> zones, HashSet<SceneSet> sets, int frame)
        {
            var holds = new Dictionary<SceneSet, int>();
            foreach (var set in sets) holds[set] = 0;
            foreach (var zone in zones)
            {
                if (zone.IsInRange) Assert.IsTrue(zone.HoldsSet, $"Frame {frame}: {zone.name} is in range without holding its set.");
                if (zone.HoldsSet) holds[zone.m_sceneSet]++;
                if (zone.HoldsProxy) holds[zone.m_proxySet]++;
            }
            foreach (var pair in holds) Assert.AreEqual(pair.Value, Director.HolderCount(pair.Key), $"Frame {frame}: {pair.Key.name} held {Director.HolderCount(pair.Key)} times, the zones hold it {pair.Value} times.");
        }

        private static int InRange(List<StreamingZone> zones)
        {
            var count = 0;
            foreach (var zone in zones) count += zone.IsInRange ? 1 : 0;
            return count;
        }

        private static bool IsCovered(StreamingZone zone) => Adder.IsReady(zone.m_sceneSet) || (zone.m_proxySet != null && Adder.IsReady(zone.m_proxySet));

        #endregion
    }
}
