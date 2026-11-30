using System.IO;
using System.Reflection;
using Nekuzaky.Adder.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder.Dev
{
    /// <summary>
    /// Records the README screenshots from the real editor (not batch mode: windows must be drawn):
    /// Unity.exe -projectPath P -executeMethod Nekuzaky.Adder.Dev.MediaCapture.Run, with ADDER_CAPTURE_DIR set.
    /// It opens the demo, captures the Scene Sets and Audit tabs and the inspectors, enters Play Mode, captures
    /// the Live and Streaming tabs, then quits.
    /// </summary>
    [InitializeOnLoad]
    internal static class MediaCapture
    {
        #region Private and Protected

        private enum Stage
        {
            Idle,
            OpenStudio,
            CaptureSets,
            CaptureAudit,
            CaptureInspectors,
            EnterPlay,
            CaptureLive,
            CaptureStreaming,
            CaptureMap,
            ExitPlay,
            Quit,
        }

        private const string StageKey = "Adder.Capture.Stage";
        private const string OutputKey = "Adder.Capture.Output";
        private const string DueKey = "Adder.Capture.Due";
        private const string Boot = "Assets/Demo/Scenes/SC_Boot.unity";
        private static readonly Rect _studioRect = new(40f, 60f, 1320f, 760f);

        private static Stage _stage;
        private static string _output;
        private static double _due;
        private static bool _tabShown;

        #endregion


        #region Unity API

        static MediaCapture()
        {
            _stage = (Stage)SessionState.GetInt(StageKey, 0);
            _output = SessionState.GetString(OutputKey, string.Empty);
            _due = EditorApplication.timeSinceStartup + SessionState.GetFloat(DueKey, 0f);
            if (_stage != Stage.Idle) EditorApplication.update += Update;
        }

        #endregion


        #region Main API

        public static void Run()
        {
            _output = System.Environment.GetEnvironmentVariable("ADDER_CAPTURE_DIR");
            if (string.IsNullOrEmpty(_output)) _output = Path.GetFullPath("Captures");
            Directory.CreateDirectory(_output);
            SessionState.SetString(OutputKey, _output);
            EditorSceneManager.OpenScene(Boot);
            Advance(Stage.OpenStudio, 2.0);
            EditorApplication.update -= Update;
            EditorApplication.update += Update;
        }

        #endregion


        #region Tools and Utilities

        private static void Advance(Stage stage, double delay)
        {
            _stage = stage;
            _due = EditorApplication.timeSinceStartup + delay;
            SessionState.SetInt(StageKey, (int)stage);
            SessionState.SetFloat(DueKey, (float)delay);
        }

        private static void Update()
        {
            if (_stage == Stage.Idle || EditorApplication.timeSinceStartup < _due) return;
            switch (_stage)
            {
                case Stage.OpenStudio: OpenStudio(); break;
                case Stage.CaptureSets: CaptureTab(StudioWindow.SetsTab, "studio-sets", Stage.CaptureAudit, 1.0); break;
                case Stage.CaptureAudit: CaptureTab(StudioWindow.AuditTab, "studio-audit", Stage.CaptureInspectors, 1.0); break;
                case Stage.CaptureInspectors: CaptureInspectors(); break;
                case Stage.EnterPlay: EnterPlay(); break;
                case Stage.CaptureLive: CaptureTab(StudioWindow.LiveTab, "studio-live", Stage.CaptureStreaming, 1.0); break;
                case Stage.CaptureStreaming: CaptureTab(StudioWindow.StreamingTab, "studio-streaming", Stage.CaptureMap, 0.5); break;
                case Stage.CaptureMap: CaptureTab(StudioWindow.MapTab, "studio-map", Stage.ExitPlay, 0.5); break;
                case Stage.ExitPlay: ExitPlay(); break;
                case Stage.Quit: Quit(); break;
            }
        }

        private static StudioWindow Studio()
        {
            var window = StudioWindow.Open();
            window.position = _studioRect;
            window.Focus();
            return window;
        }

        private static void OpenStudio()
        {
            Studio();
            StudioWindow.Open(AssetDatabase.LoadAssetAtPath<SceneSet>("Assets/Demo/Sets/SO_Core.asset"));
            Advance(Stage.CaptureSets, 2.0);
        }

        private static void CaptureTab(int tab, string name, Stage next, double delay)
        {
            var window = Studio();
            if (!_tabShown)
            {
                window.ShowTab(tab);
                window.Repaint();
                _tabShown = true;
                _due = EditorApplication.timeSinceStartup + 0.8;
                return;
            }
            _tabShown = false;
            Save(window, name);
            Advance(next, delay);
        }

        private static void CaptureInspectors()
        {
            if (!_tabShown)
            {
                var loader = Object.FindAnyObjectByType<SceneSetLoader>();
                var zone = Object.FindAnyObjectByType<StreamingZone>();
                var screen = Object.FindAnyObjectByType<LoadingScreen>();
                ShowInspectors(new Rect(80f, 60f, 460f, 900f), loader, zone, screen);
                _tabShown = true;
                _due = EditorApplication.timeSinceStartup + 1.5;
                return;
            }
            _tabShown = false;
            foreach (var window in Resources.FindObjectsOfTypeAll<InspectorPreview>())
            {
                Save(window, "inspectors");
                window.Close();
            }
            Advance(Stage.EnterPlay, 0.5);
        }

        private static void EnterPlay()
        {
            Advance(Stage.CaptureLive, 5.0);
            EditorApplication.EnterPlaymode();
        }

        private static void ExitPlay()
        {
            Advance(Stage.Quit, 2.0);
            EditorApplication.ExitPlaymode();
        }

        private static void Quit()
        {
            _stage = Stage.Idle;
            SessionState.EraseInt(StageKey);
            foreach (var window in Resources.FindObjectsOfTypeAll<StudioWindow>()) window.Close();
            EditorApplication.Exit(0);
        }

        private static void ShowInspectors(Rect position, params Component[] components)
        {
            var window = ScriptableObject.CreateInstance<InspectorPreview>();
            window.titleContent = new GUIContent("Adder Components");
            window.ShowUtility();
            window.position = position;
            var root = window.rootVisualElement;
            root.style.backgroundColor = new Color(0.22f, 0.22f, 0.22f);
            var scroll = new ScrollView();
            root.Add(scroll);
            foreach (var component in components)
            {
                if (component == null) continue;
                var title = new Label($"{component.gameObject.name}  ·  {ObjectNames.NicifyVariableName(component.GetType().Name)}")
                {
                    style = { unityFontStyleAndWeight = FontStyle.Bold, marginTop = 10f, marginLeft = 6f, color = new Color(0.86f, 0.87f, 0.9f) },
                };
                scroll.Add(title);
                scroll.Add(new InspectorElement(component) { style = { marginLeft = 4f, marginRight = 4f } });
            }
        }

        private static void Save(EditorWindow window, string name)
        {
            var texture = GrabView(window);
            if (texture == null)
            {
                Debug.LogWarning($"[Adder] Could not capture {name}");
                return;
            }
            File.WriteAllBytes(Path.Combine(_output, name + ".png"), texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            Debug.Log($"[Adder] Captured {name}");
        }

        private static Texture2D GrabView(EditorWindow window)
        {
            var flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var parent = typeof(EditorWindow).GetField("m_Parent", flags)?.GetValue(window);
            var grab = parent?.GetType().GetMethod("GrabPixels", flags);
            if (grab == null) return null;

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
            FlipVertically(texture);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            return texture;
        }

        private static void FlipVertically(Texture2D texture)
        {
            var width = texture.width;
            var height = texture.height;
            var pixels = texture.GetPixels32();
            var flipped = new Color32[pixels.Length];
            for (var y = 0; y < height; y++) System.Array.Copy(pixels, y * width, flipped, (height - 1 - y) * width, width);
            texture.SetPixels32(flipped);
            texture.Apply();
        }

        #endregion
    }
}
