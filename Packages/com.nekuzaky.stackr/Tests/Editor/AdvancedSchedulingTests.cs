using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Is = UnityEngine.TestTools.Constraints.Is;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;

namespace Nekuzaky.Stackr.Tests
{
    public sealed class AdvancedSchedulingTests : Fixture
    {
        #region Main API

        [Test]
        public void Includes_LoadBeforeTheSetsOwnScenes()
        {
            var terrain = Set("Terrain", "Terrain");
            var audio = Set("Audio", "Audio");
            var forest = Set("Forest", "Forest");
            forest.m_includes = new[] { terrain, audio };

            Stackr.Load(forest);
            Settle();

            CollectionAssert.AreEquivalent(new[] { "Terrain", "Audio", "Forest" }, Backend.m_loaded);
            Assert.AreEqual("load Forest", Backend.m_log.Last(line => line.StartsWith("load")), "The set's own scenes come after its includes.");
        }

        [Test]
        public void SharedInclude_StaysLoadedWhenSwitching()
        {
            var terrain = Set("Terrain", "Terrain");
            var forest = Set("Forest", "Forest");
            var cave = Set("Cave", "Cave");
            forest.m_includes = new[] { terrain };
            cave.m_includes = new[] { terrain };
            Stackr.Load(forest);
            Settle();
            Backend.m_log.Clear();

            Stackr.Switch(forest, cave);
            Settle();

            CollectionAssert.DoesNotContain(Backend.m_log, "unload Terrain");
            CollectionAssert.AreEquivalent(new[] { "Terrain", "Cave" }, Backend.m_loaded);
        }

        [Test]
        public void IncludeCycles_AreIgnored()
        {
            var a = Set("A", "SceneA");
            var b = Set("B", "SceneB");
            a.m_includes = new[] { b };
            b.m_includes = new[] { a };

            Stackr.Load(a);
            Settle();

            CollectionAssert.AreEquivalent(new[] { "SceneA", "SceneB" }, Backend.m_loaded);
        }

        [Test]
        public void ReleasingAfterEditingIncludes_GivesBackWhatWasTaken()
        {
            var terrain = Set("Terrain", "Terrain");
            var forest = Set("Forest", "Forest");
            forest.m_includes = new[] { terrain };
            Stackr.Load(forest);
            Settle();

            forest.m_includes = new SceneSet[0];
            Stackr.Unload(forest);
            Settle();

            Assert.IsEmpty(Backend.m_loaded, "The release used the scenes taken by the load, not the edited list.");
        }

        [Test]
        public void HighPriority_LoadsFirst()
        {
            Director.m_settings.m_maxConcurrentLoads = 1;
            var background = Set("Background", "Far1", "Far2");
            var urgent = Set("Urgent", "Near");

            Stackr.Load(background, LoadPriority.Low);
            Stackr.Load(urgent, LoadPriority.High);
            Settle();

            Assert.AreEqual("load Near", Backend.m_log.First(line => line.StartsWith("load")));
        }

        [Test]
        public void Preload_StopsBeforeActivation()
        {
            var level = Set("Level", "A", "B");

            var operation = Stackr.Preload(level);
            Settle();

            Assert.IsTrue(operation.IsDone);
            Assert.IsTrue(Stackr.IsPreloaded(level));
            Assert.AreEqual(SceneState.Ready, Stackr.GetState("A"));
            Assert.IsEmpty(Backend.m_loaded, "Preloaded scenes are not activated.");
            Assert.IsFalse(Director.IsBusy);
        }

        [Test]
        public void Activate_FinishesAPreloadWithoutLoadingAgain()
        {
            var level = Set("Level", "A");
            Stackr.Preload(level);
            Settle();

            var operation = Stackr.Activate(level);
            Settle();

            Assert.IsTrue(operation.IsDone);
            Assert.IsTrue(Stackr.IsLoaded(level));
            Assert.IsFalse(Stackr.IsPreloaded(level));
            CollectionAssert.AreEqual(new[] { "preload A" }, Backend.m_log, "The scene was read once.");
            CollectionAssert.Contains(Backend.m_loaded, "A");
        }

        [Test]
        public void CancelPreload_ActivatesThenUnloads()
        {
            var level = Set("Level", "A");
            Stackr.Preload(level);
            Settle();

            Stackr.CancelPreload(level);
            Settle();

            Assert.IsEmpty(Backend.m_loaded);
            Assert.AreEqual(0, Director.EntryCount);
        }

        [Test]
        public void SwitchTo_KeepsPreloads()
        {
            var current = Set("Current", "A");
            var next = Set("Next", "B");
            Stackr.Load(current);
            Stackr.Preload(next);
            Settle();

            Stackr.SwitchTo(Set("Other", "C"));
            Settle();

            Assert.IsTrue(Stackr.IsPreloaded(next));
            Assert.AreEqual(SceneState.Ready, Stackr.GetState("B"));
        }

        [Test]
        public void SwitchTo_APreloadedSet_ConsumesThePreload()
        {
            var next = Set("Next", "B");
            Stackr.Preload(next);
            Settle();

            Stackr.SwitchTo(next);
            Settle();
            Assert.IsFalse(Stackr.IsPreloaded(next));

            Stackr.SwitchTo(Set("Other", "C"));
            Settle();

            CollectionAssert.DoesNotContain(Backend.m_loaded, "B");
        }

        [Test]
        public void LoadThenUnload_APreloadedSet_LeavesNothing()
        {
            var level = Set("Level", "A");
            Stackr.Preload(level);
            Settle();

            Stackr.Load(level);
            Settle();
            Stackr.Unload(level);
            Settle();

            Assert.IsEmpty(Backend.m_loaded);
            Assert.AreEqual(0, Director.EntryCount);
        }

        [Test]
        public void ALoadThatEndsWithoutTheScene_IsAFailure()
        {
            Backend.m_failing.Add("A");
            var level = Set("Level", "A");
            var loaded = 0;
            Stackr.SetLoaded += _ => loaded++;
            LogAssert.Expect(LogType.Error, new Regex("Could not load A"));

            var operation = Stackr.Load(level);
            Settle();

            Assert.IsTrue(operation.IsDone);
            Assert.IsTrue(operation.HasFailed);
            Assert.AreEqual(0, loaded);
            Assert.AreEqual(SceneState.Unloaded, Stackr.GetState("A"));
        }

        [Test]
        public void AThrowingHandler_DoesNotBlockStackr()
        {
            var level = Set("Level", "A");
            Stackr.Load(level);
            Settle();
            Action<string> failing = _ => throw new InvalidOperationException("unloading");
            Stackr.SceneUnloading += failing;
            var completed = false;
            LogAssert.Expect(LogType.Exception, new Regex("unloading"));
            LogAssert.Expect(LogType.Exception, new Regex("completed"));

            var operation = Stackr.Unload(level);
            operation.Completed += _ => throw new InvalidOperationException("completed");
            operation.Completed += _ => completed = true;
            try
            {
                Settle();
            }
            finally
            {
                Stackr.SceneUnloading -= failing;
            }

            Assert.IsTrue(completed);
            Assert.IsEmpty(Backend.m_loaded);
        }

        [Test]
        public void LoadingAPreloadedSet_Activates()
        {
            var level = Set("Level", "A");
            Stackr.Preload(level);
            Settle();

            Stackr.Load(level);
            Settle();

            CollectionAssert.Contains(Backend.m_loaded, "A");
            Assert.AreEqual(SceneState.Loaded, Stackr.GetState("A"));
        }

        [Test]
        public void SetEvents_AreRaisedForTheSetNotEachScene()
        {
            var loaded = new List<string>();
            var unloaded = new List<string>();
            Stackr.SetLoaded += set => loaded.Add(set.name);
            Stackr.SetUnloaded += set => unloaded.Add(set.name);
            var level = Set("Level", "A", "B", "C");

            Stackr.Load(level);
            Settle();
            Stackr.Unload(level);
            Settle();

            CollectionAssert.AreEqual(new[] { "Level" }, loaded);
            CollectionAssert.AreEqual(new[] { "Level" }, unloaded);
        }

        [Test]
        public void SceneUnloading_IsRaisedBeforeTheUnload()
        {
            var events = new List<string>();
            Stackr.SceneUnloading += path => events.Add($"unloading {path} (still loaded: {Backend.m_loaded.Contains(path)})");
            var level = Set("Level", "A");
            Stackr.Load(level);
            Settle();

            Stackr.Unload(level);
            Settle();

            CollectionAssert.AreEqual(new[] { "unloading A (still loaded: True)" }, events);
        }

        [Test]
        public void Awaiter_CompletesWithTheOperation()
        {
            var operation = Stackr.Load(Set("Level", "A"));
            var awaiter = operation.GetAwaiter();
            var continued = false;
            awaiter.OnCompleted(() => continued = true);
            Assert.IsFalse(awaiter.IsCompleted);

            Settle();

            Assert.IsTrue(awaiter.IsCompleted);
            Assert.IsTrue(continued);
            Assert.AreSame(operation, awaiter.GetResult());
        }

        [Test]
        public void SaveAndRestore_RebuildsWhatWasLoaded()
        {
            var core = Set("Core", "Core");
            core.m_persistent = true;
            var forest = Set("Forest", "Forest", "Shared");
            var cave = Set("Cave", "Cave", "Shared");
            Stackr.Load(core);
            Stackr.Load(forest);
            Stackr.LoadScene("Weather");
            Settle();

            var json = Stackr.CaptureState().ToJson();
            Stackr.SwitchTo(cave);
            Settle();
            Backend.m_log.Clear();

            Stackr.RestoreState(StackrState.FromJson(json));
            Settle();

            CollectionAssert.AreEquivalent(new[] { "Core", "Forest", "Shared", "Weather" }, Backend.m_loaded);
            CollectionAssert.DoesNotContain(Backend.m_log, "unload Shared", "What the save and the current state share does not move.");
            Assert.IsTrue(Stackr.IsLoaded(forest));
            Assert.IsFalse(Stackr.IsLoaded(cave));
        }

        [Test]
        public void CaptureState_LeavesPersistentSetsOutByDefault()
        {
            var core = Set("Core", "Core");
            core.m_persistent = true;
            Stackr.Load(core);
            Settle();

            Assert.IsEmpty(Stackr.CaptureState().m_sets);
            Assert.AreEqual(1, Stackr.CaptureState(includePersistent: true).m_sets.Length);
        }

        [Test]
        public void Find_ResolvesSetsByIdAndName()
        {
            var forest = Set("Forest", "Forest");

            Assert.AreSame(forest, Stackr.Find(forest.Id));
            Assert.AreSame(forest, Stackr.Find("Forest"));
            Assert.IsNull(Stackr.Find("Nowhere"));
        }

        [Test]
        public void TickWithAPreloadWaiting_AllocatesNothing()
        {
            Stackr.Preload(Set("Level", "A", "B"));
            Settle();

            Assert.That(() =>
            {
                for (var i = 0; i < 100; i++) Director.Tick();
            }, Is.Not.AllocatingGCMemory());
        }

        #endregion
    }
}
