using System.Collections.Generic;
using NUnit.Framework;

namespace Nekuzaky.Stackr.Tests
{
    public sealed class StatsTests : Fixture
    {
        #region Main API

        [Test]
        public void Stats_CountLoadsUnloadsAndCleanups()
        {
            var level = Set("Level", "A", "B");
            Stackr.Load(level);
            Settle();
            Stackr.Unload(level);
            Settle();

            var stats = Stackr.Stats;
            Assert.AreEqual(2, stats.Loads);
            Assert.AreEqual(2, stats.Unloads);
            Assert.AreEqual(1, stats.Cleanups);
            Assert.AreEqual(2, stats.PeakLoaded);
        }

        [Test]
        public void Log_ListsEventsNewestFirst()
        {
            Stackr.Load(Set("Level", "A"));
            Settle();
            Stackr.UnloadAll();
            Settle();

            var log = new List<StackrEvent>();
            Stackr.Stats.CopyLog(log);

            Assert.AreEqual(3, log.Count);
            Assert.AreEqual(StackrEventKind.Cleanup, log[0].m_kind);
            Assert.AreEqual(StackrEventKind.Unloaded, log[1].m_kind);
            Assert.AreEqual(StackrEventKind.Loaded, log[2].m_kind);
            Assert.AreEqual("A", log[2].m_path);
        }

        [Test]
        public void Log_KeepsTheLastEntriesOnly()
        {
            for (var i = 0; i < StackrStats.LogCapacity + 10; i++) Stackr.LoadScene("Scene" + i);
            Settle();

            var log = new List<StackrEvent>();
            Stackr.Stats.CopyLog(log);

            Assert.AreEqual(StackrStats.LogCapacity, log.Count);
            Assert.AreEqual("Scene" + (StackrStats.LogCapacity + 9), log[0].m_path);
        }

        [Test]
        public void Failures_AreCountedAndLogged()
        {
            Backend.m_missing.Add("Ghost");
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Error, new System.Text.RegularExpressions.Regex("Could not load Ghost"));

            Stackr.Load(Set("Level", "Ghost"));
            Settle();

            Assert.AreEqual(1, Stackr.Stats.Failures);
        }

        [Test]
        public void Operation_MeasuresItsDuration()
        {
            var operation = Stackr.Load(Set("Level", "A"));
            Settle();

            Assert.GreaterOrEqual(operation.Duration, 0f);
            Assert.AreEqual(0f, StackrOperation.AlreadyDone.Duration);
        }

        #endregion
    }
}
