using System.Collections;
using System.Collections.Generic;
using System.IO;
using Nekuzaky.Adder.Demo;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Nekuzaky.Adder.Dev
{
    /// <summary>
    /// Plays the demo end to end: the walker crosses the road and every chunk must stream in and out, never
    /// more than three at once. Set ADDER_CAPTURE to a file path to save a screenshot on the way.
    /// </summary>
    public sealed class DemoSmokeTest
    {
        #region Private and Protected

        private const string Boot = "Assets/Demo/Scenes/SC_Boot.unity";
        private const int ChunkCount = 5;

        #endregion


        #region Main API

        [UnityTest]
        public IEnumerator Demo_StreamsEveryChunkInAndOut()
        {
#if UNITY_EDITOR
            // Additive: the test runner's own scene stays, so the tests after this one start from a clean state.
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(Boot, new LoadSceneParameters(LoadSceneMode.Additive));
#else
            Assert.Ignore("Editor only.");
#endif
            var loaded = new HashSet<string>();
            var unloaded = new HashSet<string>();
            var proxies = new HashSet<string>();
            var scenes = new List<(string path, SceneState state, int references)>();
            var peak = 0;

            // Five times the demo's speed to cross the road quickly: shorten the prediction and the minimum time to match.
            var walker = Object.FindAnyObjectByType<DemoWalker>();
            walker.m_speed = 60f;
            walker.GetComponent<StreamingSource>().m_lookahead = 0.2f;
            foreach (var zone in Object.FindObjectsByType<StreamingZone>(FindObjectsSortMode.None)) zone.m_minimumLoadedTime = 0.3f;
            var captured = false;

            for (var time = 0f; time < 9f; time += Time.deltaTime)
            {
                var current = Observe(scenes, loaded, unloaded, proxies);
                peak = Mathf.Max(peak, current);
                if (!captured && time > 1.4f && current >= 2) captured = Capture(walker);
                yield return null;
            }

            Assert.AreEqual(ChunkCount, loaded.Count, "Every chunk was loaded.");
            Assert.AreEqual(ChunkCount, unloaded.Count, "Every chunk was unloaded once the player left.");
            Assert.LessOrEqual(peak, 3, "At most three chunks are in memory at once.");
            Assert.Greater(proxies.Count, 0, "Chunks were shown from afar through their proxy.");
            Assert.IsTrue(Adder.IsLoaded(Object.FindAnyObjectByType<SceneSetLoader>().m_sceneSet), "The persistent core stayed loaded.");
        }

        [UnityTearDown]
        public IEnumerator UnloadTheDemo()
        {
            var boot = SceneManager.GetSceneByPath(Boot);
            if (boot.isLoaded) yield return SceneManager.UnloadSceneAsync(boot);
            yield return Adder.UnloadAll(includePersistent: true);
        }

        #endregion


        #region Tools and Utilities

        /// <summary>
        /// Records full chunks seen loaded, those seen loaded before that are gone, and the proxies seen loaded.
        /// Returns the full chunks in memory.
        /// </summary>
        private static int Observe(List<(string path, SceneState state, int references)> scenes, HashSet<string> loaded, HashSet<string> unloaded, HashSet<string> proxies)
        {
            Adder.GetScenes(scenes);
            var inMemory = 0;
            foreach (var chunk in loaded)
            {
                if (!SceneManager.GetSceneByPath(chunk).isLoaded) unloaded.Add(chunk);
            }
            foreach (var (path, state, _) in scenes)
            {
                if (!path.Contains("Chunk") || state == SceneState.Unloaded) continue;
                if (path.EndsWith("_Far.unity"))
                {
                    if (state == SceneState.Loaded) proxies.Add(path);
                    continue;
                }
                inMemory++;
                if (state == SceneState.Loaded) loaded.Add(path);
            }
            return inMemory;
        }

        private static bool Capture(DemoWalker walker)
        {
            var path = System.Environment.GetEnvironmentVariable("ADDER_CAPTURE");
            if (string.IsNullOrEmpty(path)) return true;

            var camera = walker.GetComponentInChildren<Camera>();
            var texture = new RenderTexture(1280, 640, 24);
            camera.targetTexture = texture;
            camera.Render();
            RenderTexture.active = texture;
            var image = new Texture2D(1280, 640, TextureFormat.RGB24, mipChain: false);
            image.ReadPixels(new Rect(0, 0, 1280, 640), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
            camera.targetTexture = null;
            RenderTexture.active = null;
            Object.Destroy(texture);
            Object.Destroy(image);
            return true;
        }

        #endregion
    }
}
