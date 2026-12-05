using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
#if STACKR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Nekuzaky.Stackr
{
    /// <summary>
    /// A ready-made loading screen, drawn with UI Toolkit: a title, a progress bar, the percentage and a tip.
    /// It shows for the requests given to <see cref="Track"/> (or a Scene Set Loader with Show Loading Screen),
    /// so streaming in the background never brings it up. It fades in and out, stays a minimum time, and can wait
    /// for a key press once loading is over.
    /// </summary>
    [AddComponentMenu("Stackr/Loading Screen")]
    [DisallowMultipleComponent]
    public sealed class LoadingScreen : MonoBehaviour
    {
        #region Public

        public enum Trigger
        {
            [Tooltip("Only requests passed to LoadingScreen.Track, or loaded by a Scene Set Loader with Show Loading Screen.")] TrackedRequests,
            [Tooltip("Whenever Stackr is busy, streaming included.")] EveryLoad,
        }

        [Header("Panel")]
        [Tooltip("UI Toolkit panel the screen is drawn on. Stackr's default panel is assigned when the component is added.")]
        public PanelSettings m_panelSettings;

        [Space(10), Header("Look")]
        [Tooltip("The text above the bar.")]
        public string m_title = "Loading";

        [Tooltip("One of these is shown under the bar, picked at random every time the screen appears.")]
        [TextArea(1, 3)] public string[] m_tips = { };

        [Tooltip("Show another tip every this many unscaled seconds while the screen is up. 0: one tip per load.")]
        [Min(0f)] public float m_tipInterval;

        [Tooltip("The colour of the screen.")]
        public Color m_background = new(0.07f, 0.08f, 0.1f, 1f);

        [Tooltip("Optional picture behind the screen, scaled to fill it (cropped to keep its aspect).")]
        public Texture2D m_backgroundImage;

        [Tooltip("The colour of the progress bar.")]
        public Color m_accent = new(0.22f, 0.66f, 0.44f, 1f);

        [Space(10), Header("Behaviour")]
        [Tooltip("Which requests show the screen.")]
        public Trigger m_trigger = Trigger.TrackedRequests;

        [Tooltip("Keep the screen at least this long, in unscaled seconds, so a fast load does not flash it.")]
        [Min(0f)] public float m_minimumDuration = 0.5f;

        [Tooltip("Fade in and out time, in unscaled seconds.")]
        [Min(0f)] public float m_fadeDuration = 0.25f;

        [Tooltip("Once loading is over, keep the screen until a key, a click, a touch or a gamepad button is pressed. Transitions wait too.")]
        public bool m_waitForInput;

        [Tooltip("The text shown once loading is over, while waiting for a key press.")]
        public string m_continueText = "Press any key to continue";

        [Tooltip("Keep this object (and the screen) alive when scenes are unloaded. Needs the object to be at the root of its scene.")]
        public bool m_dontDestroyOnLoad = true;

        /// <summary>True while the screen is visible, fading in or out.</summary>
        public bool IsVisible => _opacity > 0f;

        /// <summary>The progress shown, from 0 to 1.</summary>
        public float Progress { get; private set; }

        /// <summary>True once loading is over while the screen waits for a key press (Wait For Input).</summary>
        public bool IsWaitingForInput => _wanted && m_waitForInput && !_continued && Progress >= 0.999f;

        /// <summary>The enabled loading screen, if any.</summary>
        public static LoadingScreen Current => _current;

        #endregion


        #region Private and Protected

        private static LoadingScreen _current;
        private static readonly List<LoadingScreen> _enabled = new();
        private static string[] _percents;

        private readonly List<StackrOperation> _tracked = new();
        private UIDocument _document;
        private VisualElement _root;
        private VisualElement _fill;
        private Label _title;
        private Label _percent;
        private Label _continue;
        private Label _tip;
        private bool _wanted;
        private bool _held;
        private bool _continued;
        private float _shownAt;
        private float _opacity;
        private int _shownPercent = -1;
        private int _tipIndex = -1;
        private float _tipAt;

        internal float Opacity => _opacity;

        internal string CurrentTip => _tip != null ? _tip.text : null;

        #endregion


        #region Unity API

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _current = null;
            _enabled.Clear();
        }

        private void Awake()
        {
            if (m_dontDestroyOnLoad && transform.parent == null) DontDestroyOnLoad(gameObject);
        }

        private void OnEnable()
        {
            _enabled.Remove(this);
            _enabled.Add(this);
            _current = this;
            EnsureDocument();
        }

        private void OnDisable()
        {
            _enabled.Remove(this);
            if (_current == this) _current = _enabled.Count > 0 ? _enabled[_enabled.Count - 1] : null;
        }

        private void Update()
        {
            UpdateWanted();
            UpdateProgress();
            UpdateInput();
            UpdateTip();
            UpdateFade();
        }

        #endregion


        #region Main API

        /// <summary>Shows the current loading screen until <paramref name="operation"/> is done. Returns the operation.</summary>
        public static StackrOperation Track(StackrOperation operation)
        {
            if (operation == null || operation.IsDone || _current == null) return operation;
            _current.Show(operation);
            return operation;
        }

        /// <summary>Shows this screen until <paramref name="operation"/> is done.</summary>
        public void Show(StackrOperation operation)
        {
            if (operation == null || operation.IsDone || _tracked.Contains(operation)) return;
            _tracked.Add(operation);
            if (!_wanted) Begin();
        }

        /// <summary>Hides the screen at once, without fading (a transition covers it first).</summary>
        public void HideImmediately()
        {
            _tracked.Clear();
            _wanted = false;
            _held = false;
            _opacity = 0f;
            UpdateFade();
        }

        internal void Hold(StackrOperation operation)
        {
            Show(operation);
            if (_wanted) _held = true;
        }

        internal void Continue()
        {
            if (IsWaitingForInput) _continued = true;
        }

        #endregion


        #region Tools and Utilities

        private void UpdateWanted()
        {
            for (var i = _tracked.Count - 1; i >= 0; i--)
            {
                if (_tracked[i].IsDone) _tracked.RemoveAt(i);
            }

            var busy = _tracked.Count > 0 || (m_trigger == Trigger.EveryLoad && Stackr.IsBusy);
            if (busy && !_wanted) Begin();
            if (busy || !_wanted || _held || IsWaitingForInput) return;
            if (Time.unscaledTime - _shownAt >= m_minimumDuration && Progress >= 0.999f) _wanted = false;
        }

        private void Begin()
        {
            _wanted = true;
            _held = false;
            _continued = false;
            _shownAt = Time.unscaledTime;
            Progress = 0f;
            EnsureDocument();
            ApplyLook();
            _tipIndex = -1;
            NextTip();
        }

        private void UpdateProgress()
        {
            if (!_wanted) return;
            var target = 1f;
            if (_tracked.Count > 0)
            {
                target = 0f;
                foreach (var operation in _tracked) target += operation.Progress;
                target /= _tracked.Count;
            }
            else if (Stackr.IsBusy) target = Stackr.Progress;

            Progress = Mathf.Max(Progress, Mathf.MoveTowards(Progress, target, Time.unscaledDeltaTime * 4f));
            if (_fill == null) return;
            _fill.style.width = Length.Percent(Progress * 100f);
            var percent = Mathf.RoundToInt(Progress * 100f);
            if (percent == _shownPercent) return;
            _shownPercent = percent;
            _percent.text = PercentText(percent);
        }

        private void UpdateInput()
        {
            var waiting = IsWaitingForInput;
            if (_continue != null)
            {
                _continue.style.display = waiting ? DisplayStyle.Flex : DisplayStyle.None;
                if (waiting) _continue.style.opacity = 0.45f + 0.55f * Mathf.PingPong(Time.unscaledTime, 1f);
            }
            if (waiting && WasContinuePressed()) Continue();
        }

        private void UpdateTip()
        {
            if (!_wanted || m_tipInterval <= 0f || m_tips == null || m_tips.Length < 2) return;
            if (Time.unscaledTime - _tipAt >= m_tipInterval) NextTip();
        }

        private void NextTip()
        {
            _tipAt = Time.unscaledTime;
            var count = m_tips != null ? m_tips.Length : 0;
            if (count == 0)
            {
                _tipIndex = -1;
                if (_tip != null) _tip.text = string.Empty;
                return;
            }

            _tipIndex = _tipIndex < 0 || count == 1 ? Random.Range(0, count) : (_tipIndex + 1 + Random.Range(0, count - 1)) % count;
            if (_tip != null) _tip.text = m_tips[_tipIndex];
        }

        private void UpdateFade()
        {
            var target = _wanted ? 1f : 0f;
            _opacity = m_fadeDuration <= 0f ? target : Mathf.MoveTowards(_opacity, target, Time.unscaledDeltaTime / m_fadeDuration);
            if (_root == null) return;
            _root.style.opacity = _opacity;
            _root.style.display = _opacity > 0f ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static bool WasContinuePressed()
        {
#if STACKR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.anyKey.wasPressedThisFrame) return true;
            var mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)) return true;
            var touchscreen = Touchscreen.current;
            if (touchscreen != null && touchscreen.primaryTouch.press.wasPressedThisFrame) return true;
            var gamepads = Gamepad.all;
            for (var i = 0; i < gamepads.Count; i++)
            {
                if (WasPressed(gamepads[i])) return true;
            }
            return false;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.anyKeyDown || (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began);
#else
            return false;
#endif
        }

#if STACKR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
        private static bool WasPressed(Gamepad gamepad) =>
            gamepad.buttonSouth.wasPressedThisFrame || gamepad.buttonEast.wasPressedThisFrame || gamepad.buttonWest.wasPressedThisFrame ||
            gamepad.buttonNorth.wasPressedThisFrame || gamepad.startButton.wasPressedThisFrame || gamepad.selectButton.wasPressedThisFrame ||
            gamepad.leftShoulder.wasPressedThisFrame || gamepad.rightShoulder.wasPressedThisFrame;
#endif

        private static string PercentText(int percent)
        {
            if (_percents == null)
            {
                _percents = new string[101];
                for (var i = 0; i <= 100; i++) _percents[i] = i + "%";
            }
            return _percents[Mathf.Clamp(percent, 0, 100)];
        }

        private void EnsureDocument()
        {
            if (_root != null && _document != null && _root.parent == _document.rootVisualElement) return;
            if (m_panelSettings == null) m_panelSettings = StackrProjectSettings.Instance?.m_panelSettings;
            if (m_panelSettings == null)
            {
                Debug.LogWarning("[Stackr] The Loading Screen has no Panel Settings: assign one (Stackr ships one in Runtime/UI).", this);
                return;
            }

            _document = GetComponent<UIDocument>();
            if (_document == null) _document = gameObject.AddComponent<UIDocument>();
            _document.hideFlags = HideFlags.HideInInspector;
            _document.panelSettings = m_panelSettings;
            _document.sortingOrder = 1000f;
            Build(_document.rootVisualElement);
        }

        private void Build(VisualElement panel)
        {
            panel.Clear();
            _root = new VisualElement { name = "stackr-loading-screen", pickingMode = PickingMode.Position };
            Stretch(_root);
            _root.style.alignItems = Align.Center;
            _root.style.justifyContent = Justify.Center;
            _root.style.display = DisplayStyle.None;
            _root.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            _root.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            _root.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            _root.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);

            _title = Text(m_title, 42, FontStyle.Bold, new Color(0.92f, 0.93f, 0.95f));
            _title.style.marginBottom = 28f;
            _root.Add(_title);

            var track = new VisualElement();
            track.style.width = Length.Percent(42f);
            track.style.height = 8f;
            Round(track, 4f);
            track.style.backgroundColor = new Color(1f, 1f, 1f, 0.1f);
            _fill = new VisualElement();
            _fill.style.height = 8f;
            _fill.style.width = Length.Percent(0f);
            Round(_fill, 4f);
            track.Add(_fill);
            _root.Add(track);

            _percent = Text("0%", 20, FontStyle.Normal, new Color(0.7f, 0.72f, 0.76f));
            _percent.style.marginTop = 14f;
            _shownPercent = 0;
            _root.Add(_percent);

            _continue = Text(m_continueText, 22, FontStyle.Bold, new Color(0.92f, 0.93f, 0.95f));
            _continue.style.marginTop = 24f;
            _continue.style.display = DisplayStyle.None;
            _root.Add(_continue);

            _tip = Text(string.Empty, 18, FontStyle.Italic, new Color(0.55f, 0.57f, 0.62f));
            _tip.style.marginTop = 36f;
            _tip.style.maxWidth = Length.Percent(60f);
            _tip.style.whiteSpace = WhiteSpace.Normal;
            _tip.style.unityTextAlign = TextAnchor.MiddleCenter;
            _root.Add(_tip);
            panel.Add(_root);
            ApplyLook();
        }

        private void ApplyLook()
        {
            if (_root == null) return;
            _root.style.backgroundColor = m_background;
            _root.style.backgroundImage = m_backgroundImage != null ? new StyleBackground(m_backgroundImage) : new StyleBackground(StyleKeyword.None);
            _fill.style.backgroundColor = m_accent;
            _title.text = m_title;
            _continue.text = m_continueText;
        }

        private static Label Text(string text, int size, FontStyle style, Color color)
        {
            var label = new Label(text);
            label.style.fontSize = size;
            label.style.unityFontStyleAndWeight = style;
            label.style.color = color;
            return label;
        }

        private static void Stretch(VisualElement element)
        {
            element.style.position = Position.Absolute;
            element.style.left = 0f;
            element.style.right = 0f;
            element.style.top = 0f;
            element.style.bottom = 0f;
        }

        private static void Round(VisualElement element, float radius)
        {
            element.style.borderTopLeftRadius = radius;
            element.style.borderTopRightRadius = radius;
            element.style.borderBottomLeftRadius = radius;
            element.style.borderBottomRightRadius = radius;
        }

        #endregion
    }
}
