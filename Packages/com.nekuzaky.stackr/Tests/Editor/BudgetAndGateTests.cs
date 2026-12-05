using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Stackr.Tests
{
    public sealed class BudgetAndGateTests : Fixture
    {
        #region Private and Protected

        private System.Func<long> _probe;

        #endregion


        #region Unity API

        [SetUp]
        public void KeepProbe() => _probe = StreamingSystem.MemoryProbe;

        [TearDown]
        public void RestoreProbe() => StreamingSystem.MemoryProbe = _probe;

        #endregion


        #region Main API

        [Test]
        public void OverTheMemoryBudget_TheFarthestZoneGoesAndFarOnesStayOut()
        {
            var near = Zone("Near", "A");
            var far = Zone("Far", "B");
            near.Evaluate(0f);
            far.Evaluate(10f * 10f);
            Settle();

            var used = 900L * 1024 * 1024;
            StreamingSystem.MemoryProbe = () => used;
            StreamingSystem.UpdateMemoryBudget(800, force: true);
            Settle();

            Assert.IsTrue(StreamingSystem.IsOverMemoryBudget);
            Assert.IsTrue(near.HoldsSet, "A zone a source stands in stays.");
            Assert.IsFalse(far.HoldsSet);
            far.Evaluate(10f * 10f);
            Assert.IsFalse(far.IsInRange, "No far zone comes back while over budget.");

            used = 500L * 1024 * 1024;
            StreamingSystem.UpdateMemoryBudget(800, force: true);
            far.Evaluate(10f * 10f);
            Assert.IsTrue(far.IsInRange);
        }

        [Test]
        public void AReadyGate_HoldsTheRequestUntilReleased()
        {
            var operation = Stackr.Load(Set("Level", "A"));
            Settle();
            Assert.IsTrue(operation.IsDone);

            var second = Stackr.LoadScene("C");
            Step();
            var gate = Director.Gate("C", unload: false);
            for (var i = 0; i < 5; i++)
            {
                Step();
                Backend.CompleteAll();
            }
            CollectionAssert.Contains(Backend.m_loaded, "C");
            Assert.IsFalse(second.IsDone, "The scene is in, but its gate is closed.");

            gate.Release();
            gate.Release();
            Settle();
            Assert.IsTrue(second.IsDone);
        }

        [Test]
        public void AnUnloadGate_KeepsTheSceneUntilReleased()
        {
            var level = Set("Level", "A");
            Stackr.Load(level);
            Settle();
            var announced = 0;
            SceneGate gate = null;
            System.Action<string> unloading = path =>
            {
                announced++;
                gate = Director.Gate(path, unload: true);
            };
            Stackr.SceneUnloading += unloading;
            try
            {
                var operation = Stackr.Unload(level);
                for (var i = 0; i < 5; i++)
                {
                    Step();
                    Backend.CompleteAll();
                }
                CollectionAssert.Contains(Backend.m_loaded, "A");
                Assert.IsFalse(operation.IsDone);

                gate.Release();
                Settle();
                Assert.IsTrue(operation.IsDone);
                CollectionAssert.DoesNotContain(Backend.m_loaded, "A");
                Assert.AreEqual(1, announced, "SceneUnloading is raised once.");
            }
            finally
            {
                Stackr.SceneUnloading -= unloading;
            }
        }

        [Test]
        public void GatesOnScenesStackrDoesNotTrack_AreOpen()
        {
            Assert.IsTrue(Stackr.DelayReady(default(Scene)).IsReleased);
        }

        #endregion


        #region Tools and Utilities

        private StreamingZone Zone(string name, string scene)
        {
            var zone = Track(new GameObject(name)).AddComponent<StreamingZone>();
            zone.m_sceneSet = Set(name, scene);
            zone.m_loadDistance = 20f;
            zone.m_unloadDistance = 30f;
            StreamingSystem.Register(zone);
            return zone;
        }

        #endregion
    }
}
