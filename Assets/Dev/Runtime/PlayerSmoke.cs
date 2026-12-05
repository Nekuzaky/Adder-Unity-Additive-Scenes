using System.Collections;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Stackr.Dev
{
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
        private ProfilerRecorder _tick;
        private ProfilerRecorder _streaming;
        private readonly List<long> _tickTimes = new(1 << 16);
        private readonly List<long> _streamingTimes = new(1 << 16);
        private readonly List<long> _frameTimes = new(1 << 16);

        #endregion


        #region Unity API

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-stackrSmoke") < 0) return;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            var host = new GameObject("[Stackr Smoke]");
            DontDestroyOnLoad(host);
            host.AddComponent<PlayerSmoke>();
        }

        private void OnEnable()
        {
            Application.logMessageReceived += OnLog;
            _tick = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Stackr.Tick");
            _streaming = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Stackr.Streaming");
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= OnLog;
            _tick.Dispose();
            _streaming.Dispose();
        }

        private IEnumerator Start()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-stackrNoCleanup") >= 0) Stackr.Settings.m_unloadUnusedAssets = false;
            Debug.Log($"[Smoke] Started: {Application.unityVersion}, {SystemInfo.graphicsDeviceType}, development build {Debug.isDebugBuild}, asset cleanup {Stackr.Settings.m_unloadUnusedAssets}.");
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
            var overlay = FindAnyObjectByType<StackrDebugOverlay>();
            if (Debug.isDebugBuild && overlay == null) _failures.Add("The debug overlay is missing from a development build.");
            if (!Debug.isDebugBuild && overlay != null) _failures.Add("The debug overlay is still there in a release build.");

            ReportCost("Frame time", _frameTimes, slowNanoseconds: 25_000_000);
            ReportCost("Stackr.Tick", _tickTimes, slowNanoseconds: 500_000);
            ReportCost("Stackr.Streaming", _streamingTimes, slowNanoseconds: 500_000);
            var verdict = _failures.Count == 0 ? "PASS" : "FAIL";
            Debug.Log($"[Smoke] {verdict}: {_frames} frames, {_chunks.Count} chunks and {_proxies.Count} proxies loaded, {Stackr.Stats?.Loads ?? 0} loads, {Stackr.Stats?.Unloads ?? 0} unloads, {_failures.Count} failure(s).");
            foreach (var failure in _failures) Debug.Log("[Smoke] " + failure);
            Application.Quit(_failures.Count == 0 ? 0 : 1);
        }

        #endregion


        #region Tools and Utilities

        private void Check()
        {
            _frames++;
            if (_frames > 60 && _frameTimes.Count < _frameTimes.Capacity) _frameTimes.Add((long)(Time.unscaledDeltaTime * 1e9));
            if (_tick.Valid && _tickTimes.Count < _tickTimes.Capacity) _tickTimes.Add(_tick.LastValue);
            if (_streaming.Valid && _streamingTimes.Count < _streamingTimes.Capacity) _streamingTimes.Add(_streaming.LastValue);
            Stackr.GetScenes(_scenes);
            foreach (var (path, state, references) in _scenes)
            {
                if (state != SceneState.Loaded) continue;
                if (!SceneManager.GetSceneByPath(path).isLoaded) Fail($"Stackr says {path} is loaded, SceneManager does not.");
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
            Debug.Log($"[Smoke] {time:0}s: {loaded} scenes loaded, busy {Stackr.IsBusy}, {Stackr.Stats?.Loads ?? 0} loads, {Stackr.Stats?.Unloads ?? 0} unloads.");
        }

        private static void ReportCost(string marker, List<long> nanoseconds, long slowNanoseconds)
        {
            if (nanoseconds.Count == 0)
            {
                Debug.Log($"[Smoke] {marker}: not recorded (release builds have no Profiler).");
                return;
            }
            var slow = new List<string>();
            for (var i = 0; i < nanoseconds.Count && slow.Count < 8; i++)
            {
                if (nanoseconds[i] > slowNanoseconds) slow.Add($"frame {i} ({nanoseconds[i] / 1000.0:0} µs)");
            }
            if (slow.Count > 0) Debug.Log($"[Smoke] {marker} over {slowNanoseconds / 1_000_000.0:0.#} ms: {string.Join(", ", slow)}.");
            nanoseconds.Sort();
            var sum = 0L;
            foreach (var value in nanoseconds) sum += value;
            Debug.Log($"[Smoke] {marker}: mean {sum / nanoseconds.Count / 1000.0:0.0} µs, p99 {nanoseconds[(int)(nanoseconds.Count * 0.99)] / 1000.0:0.0} µs, max {nanoseconds[nanoseconds.Count - 1] / 1000.0:0.0} µs over {nanoseconds.Count} frames.");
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
