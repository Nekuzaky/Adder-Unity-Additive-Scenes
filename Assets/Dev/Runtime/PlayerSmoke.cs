using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Adder.Dev
{
    /// <summary>
    /// Watches the demo in a built player started with <c>-adderSmoke</c>: every frame, what Adder reports must
    /// match what SceneManager has loaded, the zones must hold what they say, and nothing may log an error. After
    /// <see cref="Duration"/> seconds it logs a verdict and quits with 0 (pass) or 1 (fail). Does nothing otherwise.
    /// </summary>
    internal sealed class PlayerSmoke : MonoBehaviour
    {
        #region Private and Protected

        private const float Duration = 40f;
        private const int ChunkCount = 5;

        private readonly List<(string path, SceneState state, int references)> _scenes = new();
        private readonly HashSet<string> _chunks = new();
        private readonly HashSet<string> _proxies = new();
        private readonly List<string> _failures = new();
        private int _frames;

        #endregion


        #region Unity API

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-adderSmoke") < 0) return;
            var host = new GameObject("[Adder Smoke]");
            DontDestroyOnLoad(host);
            host.AddComponent<PlayerSmoke>();
        }

        private void OnEnable() => Application.logMessageReceived += OnLog;

        private void OnDisable() => Application.logMessageReceived -= OnLog;

        private IEnumerator Start()
        {
            Debug.Log($"[Smoke] Started: {Application.unityVersion}, {SystemInfo.graphicsDeviceType}, development build {Debug.isDebugBuild}.");
            var nextReport = 0f;
            for (var time = 0f; time < Duration; time += Time.unscaledDeltaTime)
            {
                Check();
                if (time >= nextReport)
                {
                    nextReport += 5f;
                    Report(time);
                }
                yield return null;
            }

            if (_chunks.Count != ChunkCount) _failures.Add($"{_chunks.Count} of {ChunkCount} chunks were loaded.");
            if (_proxies.Count == 0) _failures.Add("No proxy was loaded.");
            var overlay = FindAnyObjectByType<AdderDebugOverlay>();
            if (Debug.isDebugBuild && overlay == null) _failures.Add("The debug overlay is missing from a development build.");
            if (!Debug.isDebugBuild && overlay != null) _failures.Add("The debug overlay is still there in a release build.");

            var verdict = _failures.Count == 0 ? "PASS" : "FAIL";
            Debug.Log($"[Smoke] {verdict}: {_frames} frames, {_chunks.Count} chunks and {_proxies.Count} proxies loaded, {Adder.Stats?.Loads ?? 0} loads, {Adder.Stats?.Unloads ?? 0} unloads, {_failures.Count} failure(s).");
            foreach (var failure in _failures) Debug.Log("[Smoke] " + failure);
            Application.Quit(_failures.Count == 0 ? 0 : 1);
        }

        #endregion


        #region Tools and Utilities

        private void Check()
        {
            _frames++;
            Adder.GetScenes(_scenes);
            foreach (var (path, state, references) in _scenes)
            {
                if (state != SceneState.Loaded) continue;
                if (!SceneManager.GetSceneByPath(path).isLoaded) Fail($"Adder says {path} is loaded, SceneManager does not.");
                if (references <= 0) Fail($"{path} is loaded with no holder.");
                if (!path.Contains("Chunk")) continue;
                if (path.EndsWith("_Far.unity")) _proxies.Add(path);
                else _chunks.Add(path);
            }
            foreach (var zone in FindObjectsByType<StreamingZone>(FindObjectsSortMode.None))
            {
                if (zone.IsInRange && !zone.HoldsSet) Fail($"{zone.name} is in range without holding its set.");
            }
        }

        private void Report(float time)
        {
            var loaded = 0;
            foreach (var (_, state, _) in _scenes) loaded += state == SceneState.Loaded ? 1 : 0;
            Debug.Log($"[Smoke] {time:0}s: {loaded} scenes loaded, busy {Adder.IsBusy}, {Adder.Stats?.Loads ?? 0} loads, {Adder.Stats?.Unloads ?? 0} unloads.");
        }

        private void Fail(string message)
        {
            if (_failures.Count < 20) _failures.Add($"Frame {_frames}: {message}");
        }

        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) Fail($"{type}: {message}");
        }

        #endregion
    }
}
