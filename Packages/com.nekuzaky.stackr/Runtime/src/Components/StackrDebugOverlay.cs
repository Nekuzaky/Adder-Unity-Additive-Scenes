using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;
#if STACKR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Nekuzaky.Stackr
{
    /// <summary>
    /// A small panel over the game with what Stackr is doing: the scenes and their states, the streaming zones,
    /// the counters and the memory in use. For development builds and consoles, where Stackr Studio is not there.
    /// Toggle it with a key or <see cref="Visible"/>.
    /// </summary>
    [AddComponentMenu("Stackr/Stackr Debug Overlay")]
    [DisallowMultipleComponent]
    public sealed class StackrDebugOverlay : MonoBehaviour
    {
        #region Public

        public enum Corner
        {
            TopLeft,
            TopRight,
            BottomLeft,
            BottomRight,
        }

        public enum ToggleKey
        {
            None,
            F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12,
            BackQuote,
        }

        [Header("Panel")]
        [Tooltip("UI Toolkit panel the overlay is drawn on. Stackr's default panel is assigned when the component is added.")]
        public PanelSettings m_panelSettings;

        [Space(10), Header("Display")]
        [Tooltip("Shown when the game starts. The toggle key shows and hides it afterwards.")]
        public bool m_visible = true;

        [Tooltip("The corner of the screen the overlay sits in.")]
        public Corner m_corner = Corner.TopLeft;

        [Tooltip("Key that shows and hides the overlay.")]
        public ToggleKey m_toggleKey = ToggleKey.F3;

        [Tooltip("Most scenes listed; the others are counted.")]
        [Min(1)] public int m_maxScenes = 12;

        [Tooltip("Seconds between two refreshes of the text.")]
        [Min(0.05f)] public float m_refreshInterval = 0.25f;

        [Space(10), Header("Builds")]
        [Tooltip("Remove the overlay from release builds: it only runs in the editor and in development builds.")]
        public bool m_developmentBuildsOnly = true;

        [Tooltip("Keep the overlay alive when scenes are unloaded. Needs the object to be at the root of its scene.")]
        public bool m_dontDestroyOnLoad = true;

        /// <summary>Shows or hides the overlay.</summary>
        public bool Visible
        {
            get => m_visible;
            set
            {
                m_visible = value;
                ApplyVisibility();
            }
        }

        /// <summary>The text shown, refreshed every <see cref="m_refreshInterval"/> seconds while visible.</summary>
        public string Text { get; private set; } = string.Empty;

        #endregion


        #region Private and Protected

        private readonly StringBuilder _builder = new(1024);
        private readonly List<(string path, SceneState state, int references)> _scenes = new();
        private UIDocument _document;
        private VisualElement _root;
        private Label _label;
        private float _nextRefresh;
        private bool _removed;

        #endregion


        #region Unity API

        private void Awake()
        {
            if (m_developmentBuildsOnly && !Debug.isDebugBuild)
            {
                _removed = true;
                Destroy(this);
                return;
            }
            if (m_dontDestroyOnLoad && transform.parent == null) DontDestroyOnLoad(gameObject);
        }

        private void OnEnable()
        {
            if (_removed) return;
            EnsureDocument();
            ApplyVisibility();
            _nextRefresh = 0f;
        }

        private void OnDisable()
        {
            if (_root != null) _root.style.display = DisplayStyle.None;
        }

        private void Update()
        {
            if (WasTogglePressed()) Visible = !Visible;
            if (!m_visible || Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + m_refreshInterval;
            Refresh();
        }

        #endregion


        #region Main API

        /// <summary>Rebuilds the text now.</summary>
        public void Refresh()
        {
            Text = Compose();
            if (_label != null) _label.text = Text;
        }

        #endregion


        #region Tools and Utilities

        private string Compose()
        {
            var b = _builder;
            b.Clear();
            b.Append("<b>Stackr</b>  ");
            b.Append(Stackr.IsBusy ? $"<color=#DEAA48>busy {Stackr.Progress * 100f:0}%</color>" : "<color=#60BE84>idle</color>");
            b.Append('\n');

            Stackr.GetScenes(_scenes);
            var loaded = 0;
            var moving = 0;
            foreach (var (_, state, _) in _scenes)
            {
                if (state == SceneState.Loaded) loaded++;
                else if (state != SceneState.Unloaded) moving++;
            }
            b.Append($"Scenes  {loaded} loaded");
            if (moving > 0) b.Append($", {moving} moving");
            b.Append('\n');

            var shown = Mathf.Min(_scenes.Count, m_maxScenes);
            for (var i = 0; i < shown; i++)
            {
                var (path, state, references) = _scenes[i];
                b.Append("  <color=").Append(StateColor(state)).Append(">●</color> ");
                b.Append(System.IO.Path.GetFileNameWithoutExtension(path));
                b.Append("  <color=#8B92A2>").Append(state);
                if (references > 1) b.Append(" x").Append(references);
                b.Append("</color>\n");
            }
            if (_scenes.Count > shown) b.Append($"  <color=#8B92A2>+{_scenes.Count - shown} more</color>\n");

            if (StreamingSystem.ZoneCount > 0)
            {
                var inRange = 0;
                var proxies = 0;
                foreach (var zone in StreamingSystem.Zones)
                {
                    if (zone == null) continue;
                    if (zone.IsInRange) inRange++;
                    else if (zone.HoldsProxy) proxies++;
                }
                b.Append($"Zones  {inRange}/{StreamingSystem.ZoneCount} in range");
                if (proxies > 0) b.Append($", {proxies} as proxy");
                b.Append($", {StreamingSystem.SourceCount} source{(StreamingSystem.SourceCount == 1 ? string.Empty : "s")}\n");
            }

            var stats = Stackr.Stats;
            if (stats != null)
            {
                b.Append($"Loads {stats.Loads}  Unloads {stats.Unloads}");
                if (stats.Loads > 0) b.Append($"  avg {stats.AverageLoadMilliseconds:0} ms");
                if (stats.Failures > 0) b.Append($"  <color=#E26060>failed {stats.Failures}</color>");
                b.Append('\n');
            }

            var memory = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            if (memory > 0) b.Append($"Memory  {memory / (1024f * 1024f):0} MB\n");
            if (m_toggleKey != ToggleKey.None) b.Append($"<color=#5C6170>{m_toggleKey} to hide</color>");
            return b.ToString();
        }

        private static string StateColor(SceneState state) => state switch
        {
            SceneState.Loaded => "#60BE84",
            SceneState.Ready => "#5CA6D6",
            SceneState.Unloaded => "#8B92A2",
            _ => "#DEAA48",
        };

        private void ApplyVisibility()
        {
            if (_root == null) return;
            _root.style.display = m_visible && enabled ? DisplayStyle.Flex : DisplayStyle.None;
            if (m_visible) Refresh();
        }

        private void EnsureDocument()
        {
            if (_root != null && _document != null && _root.parent == _document.rootVisualElement) return;
            if (m_panelSettings == null) m_panelSettings = StackrProjectSettings.Instance?.m_panelSettings;
            if (m_panelSettings == null)
            {
                Debug.LogWarning("[Stackr] The Debug Overlay has no Panel Settings: assign one (Stackr ships one in Runtime/UI).", this);
                return;
            }

            _document = GetComponent<UIDocument>();
            if (_document == null) _document = gameObject.AddComponent<UIDocument>();
            _document.hideFlags = HideFlags.HideInInspector;
            _document.panelSettings = m_panelSettings;
            _document.sortingOrder = 3000f;
            Build(_document.rootVisualElement);
        }

        private void Build(VisualElement panel)
        {
            panel.Clear();
            _root = new VisualElement { name = "stackr-debug-overlay", pickingMode = PickingMode.Ignore };
            _root.style.position = Position.Absolute;
            var top = m_corner == Corner.TopLeft || m_corner == Corner.TopRight;
            var left = m_corner == Corner.TopLeft || m_corner == Corner.BottomLeft;
            if (top) _root.style.top = 12f;
            else _root.style.bottom = 12f;
            if (left) _root.style.left = 12f;
            else _root.style.right = 12f;
            _root.style.paddingLeft = 10f;
            _root.style.paddingRight = 10f;
            _root.style.paddingTop = 8f;
            _root.style.paddingBottom = 8f;
            _root.style.backgroundColor = new Color(0.07f, 0.08f, 0.1f, 0.82f);
            _root.style.borderTopLeftRadius = 6f;
            _root.style.borderTopRightRadius = 6f;
            _root.style.borderBottomLeftRadius = 6f;
            _root.style.borderBottomRightRadius = 6f;

            _label = new Label { enableRichText = true, pickingMode = PickingMode.Ignore };
            _label.style.fontSize = 15f;
            _label.style.color = new Color(0.9f, 0.91f, 0.93f);
            _label.style.whiteSpace = WhiteSpace.Normal;
            _root.Add(_label);
            panel.Add(_root);
        }

        private bool WasTogglePressed()
        {
            if (m_toggleKey == ToggleKey.None) return false;
#if STACKR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            return keyboard != null && keyboard[ToKey(m_toggleKey)].wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(ToKeyCode(m_toggleKey));
#else
            return false;
#endif
        }

#if STACKR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
        private static Key ToKey(ToggleKey key) => key == ToggleKey.BackQuote ? Key.Backquote : Key.F1 + (key - ToggleKey.F1);
#elif ENABLE_LEGACY_INPUT_MANAGER
        private static KeyCode ToKeyCode(ToggleKey key) => key == ToggleKey.BackQuote ? KeyCode.BackQuote : KeyCode.F1 + (key - ToggleKey.F1);
#endif

        #endregion
    }
}
