using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Nekuzaky.Stackr.Tests
{
    public sealed class DirectorTests : Fixture
    {
        #region Main API

        [Test]
        public void Load_LoadsEverySceneAndMakesTheActiveSceneActive()
        {
            var level = Set("Level", "Geometry", "Lighting", "Gameplay");
            level.m_activeScene = 1;

            var operation = Stackr.Load(level);
            Settle();

            Assert.IsTrue(operation.IsDone);
            Assert.IsFalse(operation.HasFailed);
            CollectionAssert.AreEquivalent(new[] { "Geometry", "Lighting", "Gameplay" }, Backend.m_loaded);
            Assert.AreEqual("Lighting", Backend.m_active);
            Assert.IsTrue(Stackr.IsLoaded(level));
        }

        [Test]
        public void Load_TwiceLoadsOnce()
        {
            var level = Set("Level", "A");

            Stackr.Load(level);
            Stackr.Load(level);
            Settle();

            Assert.AreEqual(1, Backend.m_log.Count(line => line == "load A"));
        }

        [Test]
        public void Unload_KeepsScenesAnotherSetStillUses()
        {
            var forest = Set("Forest", "Shared", "Forest");
            var cave = Set("Cave", "Shared", "Cave");
            Stackr.Load(forest);
            Stackr.Load(cave);
            Settle();

            Stackr.Unload(forest);
            Settle();

            CollectionAssert.AreEquivalent(new[] { "Shared", "Cave" }, Backend.m_loaded);
            Assert.AreEqual(1, Backend.m_log.Count(line => line == "load Shared"));
        }

        [Test]
        public void Switch_OnlyTouchesTheScenesThatDiffer()
        {
            var forest = Set("Forest", "Core Audio", "Sky", "Forest");
            var cave = Set("Cave", "Core Audio", "Sky", "Cave");
            Stackr.Load(forest);
            Settle();
            Backend.m_log.Clear();

            Stackr.Switch(forest, cave);
            Settle();

            CollectionAssert.AreEqual(new[] { "unload Forest", "cleanup", "load Cave" }, Backend.m_log, "Unused assets are released between the unloads and the loads.");
            CollectionAssert.AreEquivalent(new[] { "Core Audio", "Sky", "Cave" }, Backend.m_loaded);
        }

        [Test]
        public void Switch_UnloadsBeforeLoadingSoTwoLevelsAreNeverInMemoryTogether()
        {
            var first = Set("First", "A1", "A2", "A3");
            var second = Set("Second", "B1", "B2", "B3");
            Stackr.Load(first);
            Settle();
            Backend.m_peakLoaded = 0;

            Stackr.Switch(first, second);
            Step();
            Assert.IsTrue(Backend.m_log.Skip(3).All(line => line.StartsWith("unload")), "No load starts before the unloads finish.");
            Settle();

            Assert.AreEqual(3, Backend.m_peakLoaded);
        }

        [Test]
        public void Switch_CanOverlapLoadsAndUnloadsWhenAsked()
        {
            Director.m_settings.m_unloadBeforeLoad = false;
            var first = Set("First", "A");
            var second = Set("Second", "B");
            Stackr.Load(first);
            Settle();
            Backend.m_log.Clear();

            Stackr.Switch(first, second);
            Step();

            CollectionAssert.AreEquivalent(new[] { "unload A", "load B" }, Backend.m_log);
        }

        [Test]
        public void LoadThenUnloadInTheSameFrame_DoesNothing()
        {
            var level = Set("Level", "A", "B");

            var load = Stackr.Load(level);
            var unload = Stackr.Unload(level);
            Settle();

            Assert.IsTrue(load.IsDone);
            Assert.IsTrue(unload.IsDone);
            Assert.IsEmpty(Backend.m_log);
        }

        [Test]
        public void UnloadDuringLoad_UnloadsOnceTheLoadIsOver()
        {
            var level = Set("Level", "A");
            var load = Stackr.Load(level);
            Step();

            var unload = Stackr.Unload(level);
            Settle();

            Assert.IsTrue(load.IsDone && unload.IsDone);
            CollectionAssert.AreEqual(new[] { "load A", "unload A", "cleanup" }, Backend.m_log);
            Assert.IsEmpty(Backend.m_loaded);
        }

        [Test]
        public void LoadDuringUnload_LoadsAgainOnceTheUnloadIsOver()
        {
            var level = Set("Level", "A");
            Stackr.Load(level);
            Settle();
            Stackr.Unload(level);
            Step();

            var load = Stackr.Load(level);
            Settle();

            Assert.IsTrue(load.IsDone);
            CollectionAssert.Contains(Backend.m_loaded, "A");
            Assert.AreEqual(SceneState.Loaded, Stackr.GetState("A"));
        }

        [Test]
        public void MaxConcurrentLoads_LimitsLoadsInFlight()
        {
            Director.m_settings.m_maxConcurrentLoads = 2;
            Stackr.Load(Set("Level", "A", "B", "C", "D", "E"));

            Step();
            Assert.AreEqual(2, Backend.m_pending.Count);
            Backend.CompleteAll();
            Step();
            Step();
            Assert.AreEqual(2, Backend.m_pending.Count);
            Settle();

            Assert.AreEqual(5, Backend.m_loaded.Count);
            CollectionAssert.AreEqual(new[] { "load A", "load B", "load C", "load D", "load E" }, Backend.m_log, "Scenes load in the order of the set.");
        }

        [Test]
        public void UnusedAssets_AreReleasedOnceForABatchOfUnloads()
        {
            var level = Set("Level", "A", "B", "C", "D");
            Stackr.Load(level);
            Settle();

            Stackr.Unload(level);
            Settle();

            Assert.AreEqual(1, Backend.m_cleanups);
        }

        [Test]
        public void UnusedAssets_CanBeLeftAlone()
        {
            Director.m_settings.m_unloadUnusedAssets = false;
            var level = Set("Level", "A");
            Stackr.Load(level);
            Settle();

            Stackr.Unload(level);
            Settle();

            Assert.AreEqual(0, Backend.m_cleanups);
        }

        [Test]
        public void LastScene_IsUnloadedOnlyOnceItsReplacementIsLoaded()
        {
            Backend.m_external = 0;
            var menu = Set("Menu", "Menu");
            var level = Set("Level", "Level");
            Stackr.Load(menu);
            Settle();
            Backend.m_log.Clear();

            Stackr.Switch(menu, level);
            Settle();

            CollectionAssert.AreEqual(new[] { "load Level", "unload Menu", "cleanup" }, Backend.m_log);
        }

        [Test]
        public void LastScene_WithNothingToReplaceIt_StaysAndTheRequestStillCompletes()
        {
            Backend.m_external = 0;
            var menu = Set("Menu", "Menu");
            Stackr.Load(menu);
            Settle();

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("last loaded scene"));
            var unload = Stackr.Unload(menu);
            Settle();

            Assert.IsTrue(unload.IsDone);
            CollectionAssert.Contains(Backend.m_loaded, "Menu");
            Assert.AreEqual(0, Director.EntryCount);
        }

        [Test]
        public void AlreadyLoadedScene_IsAdoptedNotLoadedAgain()
        {
            Backend.m_loaded.Add("Boot");
            var core = Set("Core", "Boot", "UI");

            Stackr.Load(core);
            Settle();

            CollectionAssert.AreEqual(new[] { "load UI" }, Backend.m_log);
        }

        [Test]
        public void MissingScene_FailsTheRequestWithoutBlockingTheOthers()
        {
            Backend.m_missing.Add("Ghost");
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Could not load Ghost"));

            var operation = Stackr.Load(Set("Level", "Ghost", "Real"));
            Settle();

            Assert.IsTrue(operation.IsDone);
            Assert.IsTrue(operation.HasFailed);
            CollectionAssert.AreEquivalent(new[] { "Real" }, Backend.m_loaded);
        }

        [Test]
        public void SwitchTo_KeepsPersistentSetsAndReplacesTheRest()
        {
            var core = Set("Core", "Player", "UI");
            core.m_persistent = true;
            var forest = Set("Forest", "Forest");
            var village = Set("Village", "Village");
            var cave = Set("Cave", "Cave");
            Stackr.Load(core);
            Stackr.Load(forest);
            Stackr.Load(village);
            Stackr.LoadScene("Weather");
            Settle();

            Stackr.SwitchTo(cave);
            Settle();

            CollectionAssert.AreEquivalent(new[] { "Player", "UI", "Cave" }, Backend.m_loaded);
            Assert.IsTrue(Stackr.IsLoaded(core));
            Assert.IsFalse(Stackr.IsLoaded(forest));
        }

        [Test]
        public void UnloadAll_CanIncludePersistentSets()
        {
            var core = Set("Core", "Player");
            core.m_persistent = true;
            Stackr.Load(core);
            Stackr.Load(Set("Level", "Level"));
            Settle();

            Stackr.UnloadAll(includePersistent: true);
            Settle();

            Assert.IsEmpty(Backend.m_loaded);
        }

        [Test]
        public void UnloadOfASetNeverLoaded_WarnsAndChangesNothing()
        {
            var forest = Set("Forest", "Shared", "Forest");
            var cave = Set("Cave", "Shared");
            Stackr.Load(forest);
            Settle();

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("not loaded through Stackr"));
            var operation = Stackr.Unload(cave);
            Settle();

            Assert.IsTrue(operation.IsDone);
            CollectionAssert.AreEquivalent(new[] { "Shared", "Forest" }, Backend.m_loaded);
        }

        [Test]
        public void SingleScenes_AreReferenceCountedWithSets()
        {
            var level = Set("Level", "A");
            Stackr.Load(level);
            Stackr.LoadScene("A");
            Settle();

            Stackr.Unload(level);
            Settle();
            CollectionAssert.Contains(Backend.m_loaded, "A");

            Stackr.UnloadScene("A");
            Settle();
            Assert.IsEmpty(Backend.m_loaded);
        }

        [Test]
        public void Progress_GoesFromZeroToOne()
        {
            var level = Set("Level", "A", "B");
            var operation = Stackr.Load(level);
            Assert.AreEqual(0f, operation.Progress);

            Step();
            Backend.m_pending[0].Progress = 0.9f;
            Assert.That(operation.Progress, Is.InRange(0.4f, 0.5f));

            Settle();
            Assert.AreEqual(1f, operation.Progress);
            Assert.AreEqual(1f, Stackr.Progress);
        }

        [Test]
        public void Events_AreRaisedInOrder()
        {
            var events = new List<string>();
            Stackr.SceneLoaded += path => events.Add("loaded " + path);
            Stackr.SceneUnloaded += path => events.Add("unloaded " + path);
            Stackr.BusyChanged += busy => events.Add(busy ? "busy" : "idle");
            var level = Set("Level", "A");

            var operation = Stackr.Load(level);
            operation.Completed += _ => events.Add("completed");
            Settle();
            Stackr.Unload(level);
            Settle();

            CollectionAssert.AreEqual(new[] { "busy", "loaded A", "completed", "idle", "busy", "unloaded A", "idle" }, events);
        }

        [Test]
        public void Completed_SubscribedAfterTheEnd_RunsRightAway()
        {
            var operation = Stackr.Load(Set("Level", "A"));
            Settle();

            var called = false;
            operation.Completed += _ => called = true;

            Assert.IsTrue(called);
        }

        [Test]
        public void ExternalUnload_IsLoadedAgainIfStillWanted()
        {
            Stackr.Load(Set("Level", "A"));
            Settle();

            Backend.m_loaded.Remove("A");
            Director.NotifyExternalUnload("A");
            Settle();

            CollectionAssert.Contains(Backend.m_loaded, "A");
            Assert.AreEqual(2, Backend.m_log.Count(line => line == "load A"));
        }

        [Test]
        public void LoadingPriority_IsRaisedWhileBusyAndRestoredAfter()
        {
            var before = Application.backgroundLoadingPriority;
            Director.m_settings.m_loadingPriority = ThreadPriority.High;
            try
            {
                Stackr.Load(Set("Level", "A"));
                Assert.AreEqual(ThreadPriority.High, Application.backgroundLoadingPriority);
                Settle();
                Assert.AreEqual(before, Application.backgroundLoadingPriority);
            }
            finally
            {
                Application.backgroundLoadingPriority = before;
            }
        }

        [Test]
        public void EmptySet_WarnsAndCompletes()
        {
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("has no scenes"));

            var operation = Stackr.Load(Set("Empty"));

            Assert.IsTrue(operation.IsDone);
        }

        #endregion
    }
}
