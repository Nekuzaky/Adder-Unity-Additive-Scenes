using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Nekuzaky.Adder.Tests
{
    /// <summary>
    /// The cost of streaming a large world: 1000 zones, half with proxies, four players, with and without a zone
    /// budget, and the worst case of the budget (every zone wants in at once). Numbers are written to the test
    /// output and the log ("[Bench]"); the limits fail the test if a change makes Adder several times slower.
    /// Measured in the editor, where code runs slower than in a player.
    /// </summary>
    public sealed class BenchmarkTests : Fixture
    {
        #region Private and Protected

        private const int Columns = 40;
        private const int Rows = 25;
        private const float Spacing = 30f;

        #endregion


        #region Main API

        [TestCase(0)]
        [TestCase(32)]
        public void LargeWorld_FrameCost(int maxZones)
        {
            var random = new System.Random(11);
            var zones = BuildWorld(random, load: 20f, unload: 30f, proxyDistance: 90f);
            var sources = new List<Transform>();
            for (var i = 0; i < 4; i++) sources.Add(Source(RandomPoint(random)));
            var headings = new Vector3[sources.Count];
            for (var i = 0; i < headings.Length; i++) headings[i] = RandomHeading(random);

            // Warm up: the first frames load the neighbourhood of every player.
            for (var frame = 0; frame < 200; frame++) Frame(maxZones, random);

            var streaming = new List<double>();
            var director = new List<double>();
            for (var frame = 0; frame < 3000; frame++)
            {
                for (var i = 0; i < sources.Count; i++)
                {
                    if (random.NextDouble() < 0.01) headings[i] = RandomHeading(random);
                    sources[i].position = Clamp(sources[i].position + headings[i]);
                }
                var watch = Stopwatch.StartNew();
                StreamingSystem.Tick(budget: 16, deltaTime: 1f / 60f, maxZones: maxZones);
                streaming.Add(watch.Elapsed.TotalMilliseconds);
                watch.Restart();
                Director.Tick();
                director.Add(watch.Elapsed.TotalMilliseconds);
                Backend.CompleteSome(random, 0.3);
            }

            Report($"1000 zones, 4 players, budget {maxZones}: streaming", streaming);
            Report($"1000 zones, 4 players, budget {maxZones}: director", director);
            Assert.Less(Mean(streaming), 0.25, "Streaming 1000 zones costs less than 0.25 ms per frame on average.");
            Assert.Less(Mean(director), 0.25, "The director costs less than 0.25 ms per frame on average while streaming.");
        }

        [Test]
        public void ZoneBudget_WorstCase_FrameCost()
        {
            // Every zone is in range of the player and wants its set; only 32 may hold one.
            var random = new System.Random(5);
            BuildWorld(random, load: 2000f, unload: 2100f, proxyDistance: 2200f);
            Source(new Vector3(Columns * Spacing * 0.5f, 0f, Rows * Spacing * 0.5f));
            for (var frame = 0; frame < 100; frame++) Frame(maxZones: 32, random);

            var costs = new List<double>();
            for (var frame = 0; frame < 1000; frame++)
            {
                var watch = Stopwatch.StartNew();
                StreamingSystem.Tick(budget: 64, deltaTime: 0f, maxZones: 32);
                costs.Add(watch.Elapsed.TotalMilliseconds);
            }

            Report("1000 zones all wanting in, budget 32, 64 checks per frame: streaming", costs);
            // 0.32 ms when an admission looked at every zone; about 0.04 ms since it looks at the zones in range only.
            Assert.Less(Mean(costs), 0.15, "The budget stays cheap when every zone wants in.");
        }

        [Test]
        public void StreamingWithProxiesAndBudget_AllocatesNothingOnceStable()
        {
            var random = new System.Random(3);
            BuildWorld(random, load: 20f, unload: 30f, proxyDistance: 90f);
            Source(new Vector3(300f, 0f, 300f));
            Source(new Vector3(900f, 0f, 400f));
            for (var frame = 0; frame < 300; frame++) Frame(maxZones: 16, random);
            Settle();

            Assert.That(() =>
            {
                for (var i = 0; i < 200; i++)
                {
                    StreamingSystem.Tick(budget: 16, deltaTime: 1f / 60f, maxZones: 16);
                    Director.Tick();
                }
            }, Is.Not.AllocatingGCMemory());
        }

        #endregion


        #region Tools and Utilities

        private List<StreamingZone> BuildWorld(System.Random random, float load, float unload, float proxyDistance)
        {
            var zones = new List<StreamingZone>();
            for (var x = 0; x < Columns; x++)
            {
                for (var z = 0; z < Rows; z++)
                {
                    var name = $"C{x}_{z}";
                    var host = Track(new GameObject(name));
                    host.transform.position = new Vector3(x * Spacing, 0f, z * Spacing);
                    var zone = host.AddComponent<StreamingZone>();
                    zone.m_sceneSet = Set(name, name);
                    if (random.NextDouble() < 0.5) zone.m_proxySet = Set(name + "Far", name + "Far");
                    zone.m_size = new Vector3(20f, 10f, 20f);
                    zone.m_loadDistance = load;
                    zone.m_unloadDistance = unload;
                    zone.m_proxyDistance = proxyDistance;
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

        private void Frame(int maxZones, System.Random random)
        {
            StreamingSystem.Tick(budget: 16, deltaTime: 1f / 60f, maxZones: maxZones);
            Director.Tick();
            Backend.CompleteSome(random, 0.5);
        }

        private static Vector3 RandomPoint(System.Random random) =>
            new((float)random.NextDouble() * Columns * Spacing, 0f, (float)random.NextDouble() * Rows * Spacing);

        /// <summary>About 10 m/s at 60 frames per second.</summary>
        private static Vector3 RandomHeading(System.Random random)
        {
            var angle = (float)(random.NextDouble() * Mathf.PI * 2.0);
            return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (10f / 60f);
        }

        private static Vector3 Clamp(Vector3 position) =>
            new(Mathf.Clamp(position.x, 0f, Columns * Spacing), 0f, Mathf.Clamp(position.z, 0f, Rows * Spacing));

        private static double Mean(List<double> values)
        {
            var sum = 0.0;
            foreach (var value in values) sum += value;
            return sum / values.Count;
        }

        private static List<int> SlowFrames(List<double> values)
        {
            var frames = new List<int>();
            for (var i = 0; i < values.Count; i++)
            {
                if (values[i] > 0.2) frames.Add(i);
            }
            return frames;
        }

        private static void Report(string label, List<double> values)
        {
            var sorted = new List<double>(values);
            sorted.Sort();
            var line = $"[Bench] {label}: mean {Mean(values) * 1000.0:0.0} µs, p99 {sorted[(int)(sorted.Count * 0.99)] * 1000.0:0.0} µs, max {sorted[sorted.Count - 1] * 1000.0:0.0} µs, {values.FindAll(value => value > 0.2).Count} frames over 200 µs (frames {string.Join(", ", SlowFrames(values))})";
            TestContext.WriteLine(line);
            UnityEngine.Debug.Log(line);
        }

        #endregion
    }
}
