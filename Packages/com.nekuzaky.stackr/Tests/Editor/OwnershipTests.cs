using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Nekuzaky.Stackr.Tests
{
    public sealed class OwnershipTests : Fixture
    {
        #region Main API

        [Test]
        public void SwitchTo_LeavesWhatAComponentHolds()
        {
            var zone = Set("Zone", "A");
            Director.LoadOwned(zone);
            Settle();

            Director.SwitchTo(Set("Level", "B"));
            Settle();

            CollectionAssert.Contains(Backend.m_loaded, "A");

            Director.UnloadOwned(zone);
            Settle();

            CollectionAssert.DoesNotContain(Backend.m_loaded, "A");
        }

        [Test]
        public void Unload_NeverTakesAComponentsReference()
        {
            var zone = Set("Zone", "A");
            Director.LoadOwned(zone);
            Stackr.Load(zone);
            Settle();

            Stackr.Unload(zone);
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("not loaded through Stackr"));
            Stackr.Unload(zone);
            Settle();

            CollectionAssert.Contains(Backend.m_loaded, "A");
        }

        [Test]
        public void SwitchTo_ALoadedSet_LeavesOneReference()
        {
            var level = Set("Level", "A");
            Stackr.Load(level);
            Stackr.Load(level);

            Stackr.SwitchTo(level);
            Stackr.Unload(level);
            Settle();

            Assert.IsEmpty(Backend.m_loaded);
        }

        [Test]
        public void SaveState_IgnoresWhatOnlyComponentsHold()
        {
            Director.LoadOwned(Set("Zone", "A"));
            var level = Set("Level", "B");
            Stackr.Load(level);
            Settle();

            CollectionAssert.AreEqual(new[] { level.Id }, Stackr.CaptureState().m_sets);
        }

        [Test]
        public void RestoreAndSwitch_RaiseTheEventsOfEverySet()
        {
            var first = Set("First", "A");
            var second = Set("Second", "B");
            var events = new List<string>();
            System.Action<SceneSet> loaded = set => events.Add("+" + set.name);
            System.Action<SceneSet> unloaded = set => events.Add("-" + set.name);
            Stackr.SetLoaded += loaded;
            Stackr.SetUnloaded += unloaded;
            try
            {
                Director.Replace(new[] { first, second }, new string[0]);
                Settle();
                Stackr.UnloadAll();
                Settle();
            }
            finally
            {
                Stackr.SetLoaded -= loaded;
                Stackr.SetUnloaded -= unloaded;
            }

            CollectionAssert.AreEquivalent(new[] { "+First", "+Second", "-First", "-Second" }, events);
        }

        [Test]
        public void SetsMadeByCode_KeepTheirIdAcrossSessions()
        {
            Assert.AreEqual("Level", Set("Level", "A").Id);
        }

        [Test]
        public void AZoneGivenAnotherSet_ReleasesTheOldOne()
        {
            var host = Track(new GameObject("Zone"));
            var zone = host.AddComponent<StreamingZone>();
            zone.m_sceneSet = Set("Old", "A");
            zone.Evaluate(0f);
            Settle();

            zone.m_sceneSet = Set("New", "B");
            zone.Evaluate(0f);
            Settle();

            CollectionAssert.AreEquivalent(new[] { "B" }, Backend.m_loaded);
        }

        #endregion
    }
}
