using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Nekuzaky.Stackr.Demo;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Dev
{
    public sealed class TrailerCapture
    {
        #region Private and Protected

        private const string Boot = "Assets/Demo/Scenes/SC_Boot.unity";
        private const int Width = 1280;
        private const int Height = 720;
        private const int BootFrames = 105;
        private const int WalkFrames = 315;
        private const int TransitionFrames = 150;

        private readonly List<Object> _created = new();
        private Texture2D _readback;
        private string _output;
        private StringBuilder _state;
        private System.Globalization.CultureInfo _culture;

        #endregion


        #region Main API

        [UnityTest]
        public IEnumerator Record()
        {
            _output = System.Environment.GetEnvironmentVariable("STACKR_TRAILER_DIR");
            if (string.IsNullOrEmpty(_output)) Assert.Ignore("Set STACKR_TRAILER_DIR to film the trailer footage.");
            foreach (var folder in new[] { "game", "top", "ui" }) Directory.CreateDirectory(Path.Combine(_output, folder));
            _state = new StringBuilder();
            Time.captureFramerate = 30;

            _culture = System.Globalization.CultureInfo.CurrentCulture;
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;

            var ui = Keep(new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGB32));
            var panel = UiPanel(ui);
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(Boot, new LoadSceneParameters(LoadSceneMode.Additive));
#endif
            Object.FindAnyObjectByType<LoadingScreen>().GetComponent<UIDocument>().panelSettings = panel;
            var walker = Object.FindAnyObjectByType<DemoWalker>();
            var game = Keep(new RenderTexture(Width, Height, 24));
            walker.GetComponentInChildren<Camera>().targetTexture = game;
            var top = Keep(new RenderTexture(Width, Height, 24));
            TopCamera(top);

            var frame = 0;
            for (var i = 0; i < BootFrames + WalkFrames; i++) yield return Frame(frame++, game, top, ui, walker);

            var firstChunk = GameObject.Find("Zone 0").GetComponent<StreamingZone>().m_sceneSet;
            var fade = Keep(StackrTransition.Fade(fadeOut: 0.5f, fadeIn: 0.6f, color: new Color(0.05f, 0.06f, 0.08f)));
            fade.m_minimumDuration = 1.2f;
            Stackr.Transition(fade, () =>
            {
                walker.transform.position = new Vector3(-10f, 1f, 0f);
                return Stackr.Load(firstChunk, LoadPriority.High);
            });
            for (var i = 0; i < TransitionFrames; i++) yield return Frame(frame++, game, top, ui, walker);

            File.WriteAllText(Path.Combine(_output, "state.jsonl"), _state.ToString());
            System.Globalization.CultureInfo.CurrentCulture = _culture;
            Debug.Log($"[Stackr] Trailer footage: {frame} frames in {_output}");
        }

        [UnityTearDown]
        public IEnumerator Clean()
        {
            Time.captureFramerate = 0;
            if (_culture != null) System.Globalization.CultureInfo.CurrentCulture = _culture;
            StackrProjectSettings.SetInstance(null);
            var boot = SceneManager.GetSceneByPath(Boot);
            if (boot.isLoaded) yield return SceneManager.UnloadSceneAsync(boot);
            yield return Stackr.UnloadAll(includePersistent: true);
            foreach (var created in _created)
            {
                if (created != null) Object.Destroy(created);
            }
            _created.Clear();
        }

        #endregion


        #region Tools and Utilities

        private IEnumerator Frame(int index, RenderTexture game, RenderTexture top, RenderTexture ui, DemoWalker walker)
        {
            yield return null;
            Save(game, Path.Combine(_output, "game", $"{index:D4}.jpg"), png: false);
            Save(top, Path.Combine(_output, "top", $"{index:D4}.jpg"), png: false);
            Save(ui, Path.Combine(_output, "ui", $"{index:D4}.png"), png: true);
            RecordState(index, walker);
        }

        private void RecordState(int index, DemoWalker walker)
        {
            var scenes = new List<(string path, SceneState state, int references)>();
            Stackr.GetScenes(scenes);
            var parts = new List<string>();
            foreach (var (path, state, _) in scenes) parts.Add($"\"{Path.GetFileNameWithoutExtension(path)}\":\"{state}\"");
            var zones = new List<string>();
            foreach (var zone in StreamingSystem.Zones)
            {
                var bounds = zone.WorldBounds;
                zones.Add($"{{\"name\":\"{zone.m_sceneSet.name}\",\"x0\":{bounds.min.x:0.##},\"x1\":{bounds.max.x:0.##},\"z0\":{bounds.min.z:0.##},\"z1\":{bounds.max.z:0.##},\"load\":{zone.m_loadDistance:0.##},\"unload\":{zone.m_unloadDistance:0.##},\"in\":{(zone.IsInRange ? "true" : "false")}}}");
            }
            var position = walker.transform.position;
            var stats = Stackr.Stats;
            _state.Append($"{{\"frame\":{index},\"x\":{position.x:0.##},\"z\":{position.z:0.##},\"busy\":{(Stackr.IsBusy ? "true" : "false")},\"progress\":{Stackr.Progress:0.###},");
            _state.Append($"\"loads\":{stats?.Loads ?? 0},\"unloads\":{stats?.Unloads ?? 0},\"scenes\":{{{string.Join(",", parts)}}},\"zones\":[{string.Join(",", zones)}]}}\n");
        }

        private void Save(RenderTexture texture, string path, bool png)
        {
            if (_readback == null) _readback = Keep(new Texture2D(Width, Height, TextureFormat.RGBA32, mipChain: false));
            var previous = RenderTexture.active;
            RenderTexture.active = texture;
            _readback.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            _readback.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(path, png ? _readback.EncodeToPNG() : _readback.EncodeToJPG(92));
        }

        private PanelSettings UiPanel(RenderTexture target)
        {
#if UNITY_EDITOR
            var shipped = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>("Packages/com.nekuzaky.stackr/Runtime/UI/StackrPanelSettings.asset");
            var panel = Keep(Object.Instantiate(shipped));
#else
            var panel = Keep(ScriptableObject.CreateInstance<PanelSettings>());
#endif
            panel.targetTexture = target;
            panel.clearColor = true;
            panel.colorClearValue = Color.clear;
            var settings = Keep(ScriptableObject.CreateInstance<StackrProjectSettings>());
            settings.m_panelSettings = panel;
            StackrProjectSettings.SetInstance(settings);
            return panel;
        }

        private void TopCamera(RenderTexture target)
        {
            var camera = new GameObject("Trailer Top Camera").AddComponent<Camera>();
            _created.Add(camera.gameObject);
            camera.orthographic = true;
            camera.orthographicSize = 56f;
            camera.transform.SetPositionAndRotation(new Vector3(80f, 150f, 0f), Quaternion.Euler(90f, 0f, 0f));
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.09f, 0.12f);
            camera.farClipPlane = 400f;
            camera.targetTexture = target;
        }

        private T Keep<T>(T created) where T : Object
        {
            _created.Add(created);
            return created;
        }

        #endregion
    }
}
