using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Nekuzaky.Stackr.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Tests
{
    public sealed class WelcomeAndProfileTests : Fixture
    {
        #region Main API

        [Test]
        public void Welcome_WithoutSettings_NothingIsDone()
        {
            var status = WelcomeSteps.Evaluate(null, 0, 0, null);

            Assert.IsFalse(status.m_settings);
            Assert.IsFalse(status.m_bootSet);
            Assert.IsFalse(status.SetUp);
        }

        [Test]
        public void Welcome_SettingsWithoutBootSet_IsNotSetUp()
        {
            var settings = Keep(ScriptableObject.CreateInstance<StackrProjectSettings>());

            var status = WelcomeSteps.Evaluate(settings, 2, 0, null);

            Assert.IsTrue(status.m_settings);
            Assert.IsFalse(status.m_bootSet);
            Assert.IsFalse(status.SetUp);
            Assert.AreEqual(2, status.m_sets);
        }

        [Test]
        public void Welcome_SettingsWithBootSet_IsSetUp()
        {
            var settings = Keep(ScriptableObject.CreateInstance<StackrProjectSettings>());
            settings.m_bootSet = Set("Boot", "Assets/Boot.unity");

            var status = WelcomeSteps.Evaluate(settings, 1, 3, "Assets/Samples/Stackr/1.0.0/Stackr Demo/Scenes/SC_Boot.unity");

            Assert.IsTrue(status.SetUp);
            Assert.AreEqual(3, status.m_zones);
            Assert.IsNotNull(status.m_demoBoot);
        }

        [Test]
        public void Welcome_CountsZones_IncludingInactiveChildren()
        {
            var empty = Track(new GameObject("Empty"));
            var root = Track(new GameObject("Root"));
            var child = new GameObject("Child");
            child.transform.SetParent(root.transform);
            child.AddComponent<StreamingZone>();
            child.SetActive(false);
            root.AddComponent<StreamingZone>();

            Assert.AreEqual(0, WelcomeSteps.CountZones(new[] { empty }));
            Assert.AreEqual(2, WelcomeSteps.CountZones(new[] { empty, root, null }));
        }

        [TestCase("Assets/Samples/Stackr/1.0.0/Stackr Demo/Scenes/SC_Boot.unity", true)]
        [TestCase("Assets\\Samples\\Stackr\\1.0.0\\Stackr Demo\\Scenes\\SC_Boot.unity", true)]
        [TestCase("Assets/Demo/Scenes/SC_Boot.unity", false)]
        [TestCase("Assets/Samples/Other/1.0.0/Demo/SC_Boot.unity", false)]
        [TestCase("Assets/Samples/Stackr/1.0.0/Stackr Demo/Scenes/SC_Boot2.unity", false)]
        [TestCase(null, false)]
        public void Welcome_RecognisesTheDemoBootScene(string path, bool expected)
        {
            Assert.AreEqual(expected, WelcomeSteps.IsDemoBoot(path));
        }

        [Test]
        public void Welcome_FindsTheNewestDemo()
        {
            var found = WelcomeSteps.FindDemoBoot(new[]
            {
                "Assets/Scenes/SC_Boot.unity",
                "Assets/Samples/Stackr/0.9.0/Stackr Demo/Scenes/SC_Boot.unity",
                "Assets/Samples/Stackr/1.0.0/Stackr Demo/Scenes/SC_Boot.unity",
            });

            Assert.AreEqual("Assets/Samples/Stackr/1.0.0/Stackr Demo/Scenes/SC_Boot.unity", found);
            Assert.IsNull(WelcomeSteps.FindDemoBoot(new[] { "Assets/Scenes/SC_Boot.unity" }));
        }

        [TestCase(false, false, false, false, true)]
        [TestCase(true, false, false, false, false)]
        [TestCase(false, true, false, false, false)]
        [TestCase(false, false, true, false, false)]
        [TestCase(false, false, false, true, false)]
        public void Welcome_OpensAutomaticallyOnlyWhenAllowed(bool hidden, bool opened, bool batch, bool playing, bool expected)
        {
            Assert.AreEqual(expected, WelcomeWindow.ShouldOpenAutomatically(hidden, opened, batch, playing));
        }

        [Test]
        public void Profile_AggregatesPerScene()
        {
            var profile = new SceneProfile();
            profile.Add(Event(StackrEventKind.Loaded, "Assets/A.unity", 10f), 100L);
            profile.Add(Event(StackrEventKind.Loaded, "Assets/A.unity", 30f), 50L);
            profile.Add(Event(StackrEventKind.Loaded, "Assets/B.unity", 50f));
            profile.Add(Event(StackrEventKind.Unloaded, "Assets/A.unity", 4f));
            profile.Add(Event(StackrEventKind.Unloaded, "Assets/A.unity", 6f));
            profile.Add(Event(StackrEventKind.Failed, "Assets/C.unity", 0f));
            profile.Add(Event(StackrEventKind.Cleanup, null, 2f));
            profile.Add(Event(StackrEventKind.LightProbes, null, 0f));

            Assert.AreEqual(3, profile.Loads);
            Assert.AreEqual(2, profile.Unloads);
            Assert.AreEqual(1, profile.Failures);
            Assert.AreEqual(1, profile.Cleanups);
            Assert.AreEqual(3, profile.Count);
            Assert.AreEqual(30f, profile.AverageLoadMilliseconds, 0.001f);

            var a = profile.Find("Assets/A.unity");
            Assert.AreEqual(2, a.m_loads);
            Assert.AreEqual(20f, a.AverageLoad, 0.001f);
            Assert.AreEqual(30f, a.m_lastLoad);
            Assert.AreEqual(30f, a.m_maxLoad);
            Assert.AreEqual(5f, a.AverageUnload, 0.001f);
            Assert.AreEqual(6f, a.m_lastUnload);
            Assert.AreEqual(150L, a.m_memory);
            Assert.AreEqual(1, profile.Find("Assets/C.unity").m_failures);
        }

        [Test]
        public void Profile_SortsSlowestFirst()
        {
            var profile = new SceneProfile();
            profile.Add(Event(StackrEventKind.Loaded, "Assets/Fast.unity", 5f));
            profile.Add(Event(StackrEventKind.Failed, "Assets/Broken.unity", 0f));
            profile.Add(Event(StackrEventKind.Loaded, "Assets/Slow.unity", 80f));
            profile.Add(Event(StackrEventKind.Loaded, "Assets/Medium.unity", 20f));
            profile.Add(Event(StackrEventKind.Loaded, "Assets/Spiky.unity", 10f));
            profile.Add(Event(StackrEventKind.Loaded, "Assets/Spiky.unity", 30f));

            var rows = new List<SceneRecord>();
            profile.Sorted(rows);

            CollectionAssert.AreEqual(new[] { "Slow", "Spiky", "Medium", "Fast", "Broken" }, rows.ConvertAll(row => row.Name));
        }

        [Test]
        public void Profile_ClearResetsEverything()
        {
            var profile = new SceneProfile();
            profile.Add(Event(StackrEventKind.Loaded, "Assets/A.unity", 10f));
            profile.Add(Event(StackrEventKind.Cleanup, null, 1f));
            var version = profile.Version;

            profile.Clear();

            Assert.AreEqual(0, profile.Count);
            Assert.AreEqual(0, profile.Loads);
            Assert.AreEqual(0, profile.Cleanups);
            Assert.AreNotEqual(version, profile.Version);
        }

        [Test]
        public void Profile_Csv_IsInvariantAndEscaped()
        {
            var culture = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = new CultureInfo("fr-FR");
            try
            {
                var profile = new SceneProfile();
                profile.Add(Event(StackrEventKind.Loaded, "Assets/Levels/Cave, Deep.unity", 12.5f), 2048L);
                profile.Add(Event(StackrEventKind.Unloaded, "Assets/Levels/Cave, Deep.unity", 3.25f));

                var lines = profile.ToCsv().TrimEnd('\n').Split('\n');

                Assert.AreEqual(2, lines.Length);
                Assert.AreEqual(SceneProfile.CsvHeader, lines[0]);
                Assert.AreEqual("\"Cave, Deep\",\"Assets/Levels/Cave, Deep.unity\",1,12.5,12.5,12.5,1,3.25,3.25,0,2048", lines[1]);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = culture;
            }
        }

        [TestCase("plain", "plain")]
        [TestCase("a,b", "\"a,b\"")]
        [TestCase("say \"hi\"", "\"say \"\"hi\"\"\"")]
        [TestCase(null, "")]
        public void Profile_EscapesCsvFields(string value, string expected)
        {
            Assert.AreEqual(expected, SceneProfile.Escape(value));
        }

        [Test]
        public void Recorder_IngestsEachEventOnce()
        {
            var stats = new StackrStats();
            var recorder = new ProfileRecorder();
            stats.RecordLoad("Assets/A.unity", StackrStats.Now, 1);

            recorder.Poll(stats, false, 0L);
            recorder.Poll(stats, false, 0L);
            Assert.AreEqual(1, recorder.Profile.Loads);

            stats.RecordLoad("Assets/B.unity", StackrStats.Now, 2);
            stats.RecordUnload("Assets/A.unity", StackrStats.Now);
            stats.RecordCleanup(StackrStats.Now);
            recorder.Poll(stats, false, 0L);

            Assert.AreEqual(2, recorder.Profile.Loads);
            Assert.AreEqual(1, recorder.Profile.Unloads);
            Assert.AreEqual(1, recorder.Profile.Cleanups);
        }

        [Test]
        public void Recorder_SharesAllocatedMemoryBetweenTheScenesOfABatch()
        {
            var stats = new StackrStats();
            var recorder = new ProfileRecorder();
            recorder.Poll(stats, false, 500L);
            recorder.Poll(stats, true, 1000L);
            stats.RecordLoad("Assets/A.unity", StackrStats.Now, 1);
            stats.RecordLoad("Assets/B.unity", StackrStats.Now, 2);

            recorder.Poll(stats, true, 3000L);

            Assert.AreEqual(1000L, recorder.Profile.Find("Assets/A.unity").m_memory);
            Assert.AreEqual(1000L, recorder.Profile.Find("Assets/B.unity").m_memory);

            stats.RecordLoad("Assets/C.unity", StackrStats.Now, 3);
            recorder.Poll(stats, false, 3500L);

            Assert.AreEqual(500L, recorder.Profile.Find("Assets/C.unity").m_memory);
        }

        [Test]
        public void Recorder_KeepsTheProfileWhenStatsAreReplaced()
        {
            var recorder = new ProfileRecorder();
            var first = new StackrStats();
            first.RecordLoad("Assets/A.unity", StackrStats.Now, 1);
            recorder.Poll(first, false, 0L);

            var second = new StackrStats();
            second.RecordLoad("Assets/A.unity", StackrStats.Now, 1);
            recorder.Poll(second, false, 0L);

            Assert.AreEqual(2, recorder.Profile.Find("Assets/A.unity").m_loads);
        }

        [Test]
        public void Recorder_ReadsAtMostTheLog()
        {
            var stats = new StackrStats();
            var recorder = new ProfileRecorder();
            for (var i = 0; i < StackrStats.LogCapacity + 10; i++) stats.RecordLoad($"Assets/S{i}.unity", StackrStats.Now, 1);

            recorder.Poll(stats, false, 0L);

            Assert.AreEqual(StackrStats.LogCapacity, recorder.Profile.Loads);
            Assert.IsNull(recorder.Profile.Find("Assets/S0.unity"));
            Assert.IsNotNull(recorder.Profile.Find($"Assets/S{StackrStats.LogCapacity + 9}.unity"));
        }

        [Test]
        public void ProfileView_ShowsTheSessionAndHighlightsTheSlowest()
        {
            ProfileSession.Recorder.Clear();
            try
            {
                for (var i = 0; i < 5; i++) ProfileSession.Profile.Add(Event(StackrEventKind.Loaded, $"Assets/S{i}.unity", 10f * (i + 1)));

                var view = new ProfileView();

                Assert.AreEqual(5, view.Root.Query(className: "ad-table-row").ToList().Count);
                Assert.AreEqual(ProfileView.Highlighted, view.Root.Query(className: "ad-table-row--slow").ToList().Count);
            }
            finally
            {
                ProfileSession.Recorder.Clear();
            }
        }

        [TestCase(0L, "+0 B")]
        [TestCase(1536L, "+1.5 KB")]
        [TestCase(-3145728L, "-3.0 MB")]
        public void ProfileView_FormatsBytes(long bytes, string expected)
        {
            var culture = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            try
            {
                Assert.AreEqual(expected, ProfileView.Bytes(bytes));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = culture;
            }
        }

        [Test]
        public void WelcomeWindow_BuildsItsCards()
        {
            var window = UnityEditor.EditorWindow.GetWindow<WelcomeWindow>();
            try
            {
                Assert.AreEqual(6, window.rootVisualElement.Query(className: "ad-welcome-card").ToList().Count);
                Assert.AreEqual(4, window.rootVisualElement.Query(className: "ad-welcome-check").ToList().Count);
            }
            finally
            {
                window.Close();
            }
        }

        #endregion


        #region Tools and Utilities

        private static StackrEvent Event(StackrEventKind kind, string path, float milliseconds) => new(0d, kind, path, milliseconds);

        #endregion
    }
}
