using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Nekuzaky.Adder.Tests
{
    /// <summary>Includes, priorities, preloading, set events, awaiting and saves.</summary>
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

            Adder.Load(forest);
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
            Adder.Load(forest);
            Settle();
            Backend.m_log.Clear();

            Adder.Switch(forest, cave);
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

            Adder.Load(a);
            Settle();

            CollectionAssert.AreEquivalent(new[] { "SceneA", "SceneB" }, Backend.m_loaded);
        }

        [Test]
        public void ReleasingAfterEditingIncludes_GivesBackWhatWasTaken()
        {
            var terrain = Set("Terrain", "Terrain");
            var forest = Set("Forest", "Forest");
            forest.m_includes = new[] { terrain };
            Adder.Load(forest);
            Settle();

            forest.m_includes = new SceneSet[0];
            Adder.Unload(forest);
            Settle();

            Assert.IsEmpty(Backend.m_loaded, "The release used the scenes taken by the load, not the edited list.");
        }

        [Test]
        public void HighPriority_LoadsFirst()
        {
            Director.m_settings.m_maxConcurrentLoads = 1;
            var background = Set("Background", "Far1", "Far2");
            var urgent = Set("Urgent", "Near");

            Adder.Load(background, LoadPriority.Low);
            Adder.Load(urgent, LoadPriority.High);
            Settle();

            Assert.AreEqual("load Near", Backend.m_log.First(line => line.StartsWith("load")));
        }

        [Test]
        public void Preload_StopsBeforeActivation()
        {
            var level = Set("Level", "A", "B");

            var operation = Adder.Preload(level);
            Settle();

            Assert.IsTrue(operation.IsDone);
            Assert.IsTrue(Adder.IsPreloaded(level));
            Assert.AreEqual(SceneState.Ready, Adder.GetState("A"));
            Assert.IsEmpty(Backend.m_loaded, "Preloaded scenes are not activated.");
            Assert.IsFalse(Director.IsBusy);
        }

        [Test]
        public void Activate_FinishesAPreloadWithoutLoadingAgain()
        {
            var level = Set("Level", "A");
            Adder.Preload(level);
            Settle();

            var operation = Adder.Activate(level);
            Settle();

            Assert.IsTrue(operation.IsDone);
            Assert.IsTrue(Adder.IsLoaded(level));
            Assert.IsFalse(Adder.IsPreloaded(level));
            CollectionAssert.AreEqual(new[] { "preload A" }, Backend.m_log, "The scene was read once.");
            CollectionAssert.Contains(Backend.m_loaded, "A");
        }

        [Test]
        public void CancelPreload_ActivatesThenUnloads()
        {
            var level = Set("Level", "A");
            Adder.Preload(level);
            Settle();

            Adder.CancelPreload(level);
            Settle();

            Assert.IsEmpty(Backend.m_loaded);
            Assert.AreEqual(0, Director.EntryCount);
        }

        [Test]
        public void SwitchTo_KeepsPreloads()
        {
            var current = Set("Current", "A");
            var next = Set("Next", "B");
            Adder.Load(current);
            Adder.Preload(next);
            Settle();

            Adder.SwitchTo(Set("Other", "C"));
            Settle();

            Assert.IsTrue(Adder.IsPreloaded(next));
            Assert.AreEqual(SceneState.Ready, Adder.GetState("B"));
        }

        [Test]
        public void LoadingAPreloadedSet_Activates()
        {
            var level = Set("Level", "A");
            Adder.Preload(level);
            Settle();

            Adder.Load(level);
            Settle();

            CollectionAssert.Contains(Backend.m_loaded, "A");
            Assert.AreEqual(SceneState.Loaded, Adder.GetState("A"));
        }

        [Test]
        public void SetEvents_AreRaisedForTheSetNotEachScene()
        {
            var loaded = new List<string>();
            var unloaded = new List<string>();
            Adder.SetLoaded += set => loaded.Add(set.name);
            Adder.SetUnloaded += set => unloaded.Add(set.name);
            var level = Set("Level", "A", "B", "C");

            Adder.Load(level);
            Settle();
            Adder.Unload(level);
            Settle();

            CollectionAssert.AreEqual(new[] { "Level" }, loaded);
            CollectionAssert.AreEqual(new[] { "Level" }, unloaded);
        }

        [Test]
        public void SceneUnloading_IsRaisedBeforeTheUnload()
        {
            var events = new List<string>();
            Adder.SceneUnloading += path => events.Add($"unloading {path} (still loaded: {Backend.m_loaded.Contains(path)})");
            var level = Set("Level", "A");
            Adder.Load(level);
            Settle();

            Adder.Unload(level);
            Settle();

            CollectionAssert.AreEqual(new[] { "unloading A (still loaded: True)" }, events);
        }

        [Test]
        public void Awaiter_CompletesWithTheOperation()
        {
            var operation = Adder.Load(Set("Level", "A"));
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
            Adder.Load(core);
            Adder.Load(forest);
            Adder.LoadScene("Weather");
            Settle();

            var json = Adder.CaptureState().ToJson();
            Adder.SwitchTo(cave);
            Settle();
            Backend.m_log.Clear();

            Adder.RestoreState(AdderState.FromJson(json));
            Settle();

            CollectionAssert.AreEquivalent(new[] { "Core", "Forest", "Shared", "Weather" }, Backend.m_loaded);
            CollectionAssert.DoesNotContain(Backend.m_log, "unload Shared", "What the save and the current state share does not move.");
            Assert.IsTrue(Adder.IsLoaded(forest));
            Assert.IsFalse(Adder.IsLoaded(cave));
        }

        [Test]
        public void CaptureState_LeavesPersistentSetsOutByDefault()
        {
            var core = Set("Core", "Core");
            core.m_persistent = true;
            Adder.Load(core);
            Settle();

            Assert.IsEmpty(Adder.CaptureState().m_sets);
            Assert.AreEqual(1, Adder.CaptureState(includePersistent: true).m_sets.Length);
        }

        [Test]
        public void Find_ResolvesSetsByIdAndName()
        {
            var forest = Set("Forest", "Forest");

            Assert.AreSame(forest, Adder.Find(forest.Id));
            Assert.AreSame(forest, Adder.Find("Forest"));
            Assert.IsNull(Adder.Find("Nowhere"));
        }

        [Test]
        public void TickWithAPreloadWaiting_AllocatesNothing()
        {
            Adder.Preload(Set("Level", "A", "B"));
            Settle();

            Assert.That(() =>
            {
                for (var i = 0; i < 100; i++) Director.Tick();
            }, Is.Not.AllocatingGCMemory());
        }

        #endregion
    }
}
