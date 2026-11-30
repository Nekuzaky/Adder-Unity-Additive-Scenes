using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Nekuzaky.Adder.PlayTests
{
    /// <summary>
    /// Random streaming with real scenes loaded by Unity: zones sharing the same three scenes, proxies, a zone
    /// budget, two players walking and teleporting. Every frame checks that what Adder reports matches what
    /// SceneManager has loaded; at the end, memory holds exactly what the zones hold. Any error logged fails it.
    /// </summary>
    [PrebuildSetup(typeof(RealSceneSetup))]
    [PostBuildCleanup(typeof(RealSceneSetup))]
    public sealed class StressRealSceneTests
    {
        #region Private and Protected

        private static readonly string[] _scenes = { RealSceneSetup.Geometry, RealSceneSetup.Lighting, RealSceneSetup.Gameplay };
        private readonly List<Object> _created = new();
        private int _maxZones;

        #endregion


        #region Unity API

        [UnityTearDown]
        public IEnumerator Clean()
        {
            Adder.Settings.m_maxStreamedZones = _maxZones;
            foreach (var created in _created)
            {
                if (created != null) Object.Destroy(created);
            }
            _created.Clear();
            yield return null;
            yield return Adder.UnloadAll(includePersistent: true);
        }

        #endregion


        #region Main API

        [UnityTest]
        public IEnumerator RandomStreaming_AdderAndSceneManagerAgree()
        {
            var random = new System.Random(7);
            _maxZones = Adder.Settings.m_maxStreamedZones;
            Adder.Settings.m_maxStreamedZones = 3;

            var zones = new List<StreamingZone>();
            for (var i = 0; i < 6; i++) zones.Add(Zone(i, new Vector3(i * 30f, 0f, 0f)));
            var players = new[] { Player(Vector3.zero), Player(new Vector3(150f, 0f, 0f)) };
            var scenes = new List<(string path, SceneState state, int references)>();

            for (var frame = 0; frame < 480; frame++)
            {
                foreach (var player in players)
                {
                    if (random.NextDouble() < 0.03) player.position = new Vector3((float)random.NextDouble() * 180f, 0f, 0f);
                    else player.position += new Vector3(((float)random.NextDouble() - 0.5f) * 6f, 0f, 0f);
                }
                yield return null;

                Adder.GetScenes(scenes);
                foreach (var (path, state, references) in scenes)
                {
                    var loaded = SceneManager.GetSceneByPath(path).isLoaded;
                    if (state == SceneState.Loaded) Assert.IsTrue(loaded, $"Frame {frame}: Adder says {path} is loaded, SceneManager does not.");
                    if (state == SceneState.Loaded) Assert.Greater(references, 0, $"Frame {frame}: {path} is loaded with no holder.");
                }
                var inRange = 0;
                foreach (var zone in zones) inRange += zone.IsInRange ? 1 : 0;
                Assert.LessOrEqual(inRange, 3, $"Frame {frame}: zone budget exceeded.");
            }

            // Players stop: wait for everything to settle, then memory holds exactly what the zones hold.
            for (var frame = 0; frame < 30 || Adder.IsBusy; frame++)
            {
                Assert.Less(frame, 600, "Adder never settled.");
                yield return null;
            }
            var expected = new HashSet<string>();
            foreach (var zone in zones)
            {
                if (zone.HoldsSet) expected.Add(zone.m_sceneSet.m_scenes[0].Path);
                if (zone.HoldsProxy) expected.Add(zone.m_proxySet.m_scenes[0].Path);
            }
            foreach (var path in _scenes) Assert.AreEqual(expected.Contains(path), SceneManager.GetSceneByPath(path).isLoaded, $"{path} in memory should be {expected.Contains(path)}.");
        }

        #endregion


        #region Tools and Utilities

        private StreamingZone Zone(int index, Vector3 position)
        {
            var host = Keep(new GameObject("Zone " + index));
            host.SetActive(false);
            host.transform.position = position;
            var zone = host.AddComponent<StreamingZone>();
            zone.m_sceneSet = Keep(SceneSet.Create("Near " + index, _scenes[index % 3]));
            if (index % 2 == 0) zone.m_proxySet = Keep(SceneSet.Create("Far " + index, _scenes[(index + 1) % 3]));
            zone.m_size = new Vector3(20f, 10f, 20f);
            zone.m_loadDistance = 8f;
            zone.m_unloadDistance = 16f;
            zone.m_proxyDistance = 40f;
            zone.m_minimumLoadedTime = 0f;
            host.SetActive(true);
            return zone;
        }

        private Transform Player(Vector3 position)
        {
            var host = Keep(new GameObject("Player"));
            host.transform.position = position;
            host.AddComponent<StreamingSource>().m_lookahead = 0f;
            return host.transform;
        }

        private T Keep<T>(T created) where T : Object
        {
            _created.Add(created);
            return created;
        }

        #endregion
    }
}
