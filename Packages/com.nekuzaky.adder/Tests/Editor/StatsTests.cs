using System.Collections.Generic;
using NUnit.Framework;

namespace Nekuzaky.Adder.Tests
{
    public sealed class StatsTests : Fixture
    {
        #region Main API

        [Test]
        public void Stats_CountLoadsUnloadsAndCleanups()
        {
            var level = Set("Level", "A", "B");
            Adder.Load(level);
            Settle();
            Adder.Unload(level);
            Settle();

            var stats = Adder.Stats;
            Assert.AreEqual(2, stats.Loads);
            Assert.AreEqual(2, stats.Unloads);
            Assert.AreEqual(1, stats.Cleanups);
            Assert.AreEqual(2, stats.PeakLoaded);
        }

        [Test]
        public void Log_ListsEventsNewestFirst()
        {
            Adder.Load(Set("Level", "A"));
            Settle();
            Adder.UnloadAll();
            Settle();

            var log = new List<AdderEvent>();
            Adder.Stats.CopyLog(log);

            Assert.AreEqual(3, log.Count);
            Assert.AreEqual(AdderEventKind.Cleanup, log[0].m_kind);
            Assert.AreEqual(AdderEventKind.Unloaded, log[1].m_kind);
            Assert.AreEqual(AdderEventKind.Loaded, log[2].m_kind);
            Assert.AreEqual("A", log[2].m_path);
        }

        [Test]
        public void Log_KeepsTheLastEntriesOnly()
        {
            for (var i = 0; i < AdderStats.LogCapacity + 10; i++) Adder.LoadScene("Scene" + i);
            Settle();

            var log = new List<AdderEvent>();
            Adder.Stats.CopyLog(log);

            Assert.AreEqual(AdderStats.LogCapacity, log.Count);
            Assert.AreEqual("Scene" + (AdderStats.LogCapacity + 9), log[0].m_path);
        }

        [Test]
        public void Failures_AreCountedAndLogged()
        {
            Backend.m_missing.Add("Ghost");
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Error, new System.Text.RegularExpressions.Regex("Could not load Ghost"));

            Adder.Load(Set("Level", "Ghost"));
            Settle();

            Assert.AreEqual(1, Adder.Stats.Failures);
        }

        [Test]
        public void Operation_MeasuresItsDuration()
        {
            var operation = Adder.Load(Set("Level", "A"));
            Settle();

            Assert.GreaterOrEqual(operation.Duration, 0f);
            Assert.AreEqual(0f, AdderOperation.AlreadyDone.Duration);
        }

        #endregion
    }
}
