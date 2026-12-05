using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Nekuzaky.Stackr.Tests
{
    public sealed class PerformanceTests : Fixture
    {
        #region Main API

        [Test]
        public void IdleTick_WithManyScenes_AllocatesNothing()
        {
            for (var i = 0; i < 100; i++) Stackr.Load(Set("Set" + i, "Scene" + i, "Shared"));
            Settle();

            Assert.That(() =>
            {
                for (var i = 0; i < 100; i++) Director.Tick();
            }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void TickWhileLoading_AllocatesNothing()
        {
            Director.m_settings.m_maxConcurrentLoads = 4;
            Stackr.Load(Set("Level", "A", "B", "C", "D", "E", "F"));
            Step();

            Assert.That(() =>
            {
                for (var i = 0; i < 100; i++) Director.Tick();
            }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void StreamingTick_WithStableZones_AllocatesNothing()
        {
            for (var i = 0; i < 200; i++)
            {
                var host = Track(new GameObject("Zone"));
                host.transform.position = new Vector3(i * 100f, 0f, 0f);
                var zone = host.AddComponent<StreamingZone>();
                zone.m_sceneSet = Set("Chunk" + i, "Chunk" + i);
                StreamingSystem.Register(zone);
            }
            var player = Track(new GameObject("Player"));
            StreamingSystem.Register(player.AddComponent<StreamingSource>());
            for (var i = 0; i < 20; i++) StreamingSystem.Tick(budget: 16);
            Settle();

            Assert.That(() =>
            {
                for (var i = 0; i < 100; i++) StreamingSystem.Tick(budget: 16);
            }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void IdleTick_WithManyScenes_StaysCheap()
        {
            for (var i = 0; i < 100; i++) Stackr.Load(Set("Set" + i, "Scene" + i));
            Settle();
            for (var i = 0; i < 100; i++) Director.Tick();

            var watch = Stopwatch.StartNew();
            for (var i = 0; i < 1000; i++) Director.Tick();
            watch.Stop();

            var perTick = watch.Elapsed.TotalMilliseconds / 1000.0;
            TestContext.WriteLine($"Idle tick with 100 scenes: {perTick * 1000.0:F2} µs");
            Assert.Less(perTick, 0.1, "An idle tick with 100 tracked scenes takes less than 0.1 ms.");
        }

        #endregion
    }
}
