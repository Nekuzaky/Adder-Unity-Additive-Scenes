using System.IO;
using System.Linq;
using System.Reflection;
using Nekuzaky.Stackr.Editor;
using UnityEditor;
using UnityEngine;

namespace Nekuzaky.Stackr.Dev
{
    internal static class MediaRecorder
    {
        #region Private and Protected

        private const float FramesPerSecond = 12f;
        private const float StreamingSeconds = 14f;
        private const float LiveSeconds = 6f;
        private static readonly Rect _studioRect = new(60f, 80f, 1100f, 640f);

        private static string _output;
        private static double _start;
        private static double _next;
        private static int _frame;
        private static bool _live;

        #endregion


        #region Main API

        [MenuItem("Tools/Stackr/Dev/Record Media (Play Mode)")]
        public static void Record()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[Stackr] Enter Play Mode with SC_Boot first.");
                return;
            }
            _output = Path.GetFullPath("Temp/StackrMedia");
            if (Directory.Exists(_output)) Directory.Delete(_output, recursive: true);
            Directory.CreateDirectory(Path.Combine(_output, "game"));
            Directory.CreateDirectory(Path.Combine(_output, "map"));
            Directory.CreateDirectory(Path.Combine(_output, "live"));
            Studio().ShowTab(StudioWindow.MapTab);
            _live = false;
            _frame = 0;
            _start = _next = EditorApplication.timeSinceStartup + 0.5;
            EditorApplication.update -= Update;
            EditorApplication.update += Update;
            Debug.Log("[Stackr] Recording media...");
        }

        #endregion


        #region Tools and Utilities

        private static void Update()
        {
            var now = EditorApplication.timeSinceStartup;
            if (now < _next) return;
            _next += 1.0 / FramesPerSecond;

            if (!_live && now - _start >= StreamingSeconds)
            {
                _live = true;
                _frame = 0;
                _start = now;
                Studio().ShowTab(StudioWindow.LiveTab);
                return;
            }
            if (_live && now - _start >= LiveSeconds)
            {
                EditorApplication.update -= Update;
                Debug.Log($"[Stackr] Media recorded in {_output}");
                return;
            }

            var name = $"{_frame++:D4}.png";
            if (_live) Save(Studio(), Path.Combine(_output, "live", name));
            else
            {
                Save(Studio(), Path.Combine(_output, "map", name));
                var game = Resources.FindObjectsOfTypeAll<EditorWindow>().FirstOrDefault(window => window.GetType().Name == "GameView");
                if (game != null) Save(game, Path.Combine(_output, "game", name));
            }
        }

        private static StudioWindow Studio()
        {
            var window = StudioWindow.Open();
            if (window.position != _studioRect) window.position = _studioRect;
            return window;
        }

        private static void Save(EditorWindow window, string path)
        {
            var flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var parent = typeof(EditorWindow).GetField("m_Parent", flags)?.GetValue(window);
            var grab = parent?.GetType().GetMethod("GrabPixels", flags);
            if (grab == null) return;

            var scale = EditorGUIUtility.pixelsPerPoint;
            var width = Mathf.RoundToInt(window.position.width * scale);
            var height = Mathf.RoundToInt(window.position.height * scale);
            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            typeof(EditorWindow).GetMethod("RepaintImmediately", flags)?.Invoke(window, null);
            grab.Invoke(parent, new object[] { target, new Rect(0f, 0f, width, height) });
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }

        #endregion
    }
}
