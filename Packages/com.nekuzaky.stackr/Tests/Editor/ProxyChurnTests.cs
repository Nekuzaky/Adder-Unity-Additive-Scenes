using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Nekuzaky.Stackr.Tests
{
    public sealed class ProxyChurnTests : Fixture
    {
        #region Main API

        [Test]
        public void DemoRoad_ProxiesSwapOnlyWhereTheyShould()
        {
            var zones = new List<StreamingZone>();
            for (var i = 0; i < 5; i++)
            {
                var host = Track(new GameObject("Zone " + i));
                host.transform.position = new Vector3(i * 40f, 0f, 0f);
                var zone = host.AddComponent<StreamingZone>();
                zone.m_sceneSet = Set("Chunk" + i, "Chunk" + i);
                zone.m_proxySet = Set("Far" + i, "Far" + i);
                zone.m_size = new Vector3(40f, 12f, 30f);
                zone.m_loadDistance = 12f;
                zone.m_unloadDistance = 24f;
                zone.m_proxyDistance = 70f;
                zone.m_minimumLoadedTime = 0f;
                StreamingSystem.Register(zone);
                zones.Add(zone);
            }
            var player = Track(new GameObject("Player"));
            player.transform.position = new Vector3(-10f, 1f, 0f);
            var source = player.AddComponent<StreamingSource>();
            StreamingSystem.Register(source);

            const float delta = 1f / 60f;
            var direction = 1f;
            var frames = Mathf.CeilToInt(2f * 180f / 12f / delta);
            for (var frame = 0; frame < frames; frame++)
            {
                var position = player.transform.position;
                position.x += direction * 12f * delta;
                if (position.x > 170f || position.x < -10f) direction = -direction;
                position.x = Mathf.Clamp(position.x, -10f, 170f);
                player.transform.position = position;
                StreamingSystem.Tick(budget: 16, deltaTime: delta);
                Director.Tick();
                if (frame % 6 == 0) Backend.CompleteAll();
            }
            Settle();

            for (var i = 0; i < zones.Count; i++)
            {
                Assert.LessOrEqual(Backend.m_log.FindAll(line => line == "load Far" + i).Count, 4, $"Far{i} loaded too often.");
                Assert.LessOrEqual(Backend.m_log.FindAll(line => line == "load Chunk" + i).Count, 2, $"Chunk{i} loaded too often.");
            }
        }

        #endregion
    }
}
