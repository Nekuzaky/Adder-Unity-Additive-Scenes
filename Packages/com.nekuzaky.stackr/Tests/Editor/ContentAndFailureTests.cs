using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Nekuzaky.Stackr.Tests
{
    public sealed class ContentAndFailureTests : Fixture
    {
        #region Main API

        [Test]
        public void AFailedLoad_ListsTheSceneAndRaisesSceneFailed()
        {
            Backend.m_missing.Add("B");
            string failed = null;
            System.Action<string> handler = path => failed = path;
            Stackr.SceneFailed += handler;
            LogAssert.Expect(LogType.Error, new Regex("Could not load B"));
            try
            {
                var operation = Stackr.Load(Set("Level", "A", "B"));
                Settle();

                CollectionAssert.AreEqual(new[] { "B" }, operation.FailedScenes);
            }
            finally
            {
                Stackr.SceneFailed -= handler;
            }
            Assert.AreEqual("B", failed);
        }

        [Test]
        public void AZone_RetriesAFailedLoadAfterItsDelay()
        {
            Backend.m_missing.Add("A");
            var zone = Track(new GameObject("Zone")).AddComponent<StreamingZone>();
            zone.m_sceneSet = Set("Zone", "A");
            zone.m_retryDelay = 0.05f;
            LogAssert.Expect(LogType.Error, new Regex("Could not load A"));

            zone.Evaluate(0f);
            Settle();
            Assert.IsFalse(zone.HoldsSet, "It lets the failed set go.");

            Backend.m_missing.Clear();
            zone.Evaluate(0f);
            Assert.IsFalse(zone.HoldsSet, "Not before the delay.");
            System.Threading.Thread.Sleep(80);
            zone.Evaluate(0f);
            Settle();

            Assert.IsTrue(zone.HoldsSet);
            CollectionAssert.Contains(Backend.m_loaded, "A");
        }

        [Test]
        public void AZoneOnALayer_UsesTheLayersDistances()
        {
            var layer = Keep(ScriptableObject.CreateInstance<StreamingLayer>());
            layer.m_loadDistance = 100f;
            layer.m_unloadDistance = 120f;
            var zone = Track(new GameObject("Zone")).AddComponent<StreamingZone>();
            zone.m_sceneSet = Set("Zone", "A");
            zone.m_loadDistance = 5f;
            zone.m_layer = layer;

            zone.Evaluate(90f * 90f);

            Assert.IsTrue(zone.IsInRange);
            Assert.AreEqual(120f, zone.UnloadDistance);
        }

        #endregion
    }
}
