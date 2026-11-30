using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder
{
    /// <summary>
    /// A ready-made loading screen, drawn with UI Toolkit: a title, a progress bar, the percentage and a tip.
    /// It shows for the requests given to <see cref="Track"/> (or a Scene Set Loader with Show Loading Screen),
    /// so streaming in the background never brings it up. It fades in and out and stays a minimum time.
    /// </summary>
    [AddComponentMenu("Adder/Loading Screen")]
    [HelpURL(AdderLinks.Components)]
    [DisallowMultipleComponent]
    public sealed class LoadingScreen : MonoBehaviour
    {
        #region Public

        public enum Trigger
        {
            [Tooltip("Only requests passed to LoadingScreen.Track, or loaded by a Scene Set Loader with Show Loading Screen.")] TrackedRequests,
            [Tooltip("Whenever Adder is busy, streaming included.")] EveryLoad,
        }

        [Header("Panel")]
        [Tooltip("UI Toolkit panel the screen is drawn on. Adder's default panel is assigned when the component is added.")]
        public PanelSettings m_panelSettings;

        [Space(10), Header("Look")]
        [Tooltip("The text above the bar.")]
        public string m_title = "Loading";

        [Tooltip("One of these is shown under the bar, picked at random every time the screen appears.")]
        [TextArea(1, 3)] public string[] m_tips = { };

        [Tooltip("The colour of the screen.")]
        public Color m_background = new(0.07f, 0.08f, 0.1f, 1f);
        [Tooltip("The colour of the progress bar.")]
        public Color m_accent = new(0.22f, 0.66f, 0.44f, 1f);

        [Space(10), Header("Behaviour")]
        [Tooltip("Which requests show the screen.")]
        public Trigger m_trigger = Trigger.TrackedRequests;

        [Tooltip("Keep the screen at least this long, in unscaled seconds, so a fast load does not flash it.")]
        [Min(0f)] public float m_minimumDuration = 0.5f;

        [Tooltip("Fade in and out time, in unscaled seconds.")]
        [Min(0f)] public float m_fadeDuration = 0.25f;

        [Tooltip("Keep this object (and the screen) alive when scenes are unloaded. Needs the object to be at the root of its scene.")]
        public bool m_dontDestroyOnLoad = true;

        /// <summary>True while the screen is visible, fading in or out.</summary>
        public bool IsVisible => _opacity > 0f;

        /// <summary>The progress shown, from 0 to 1.</summary>
        public float Progress { get; private set; }

        /// <summary>The enabled loading screen, if any.</summary>
        public static LoadingScreen Current => _current;

        #endregion


        #region Private and Protected

        private static LoadingScreen _current;

        private readonly List<AdderOperation> _tracked = new();
        private UIDocument _document;
        private VisualElement _root;
        private VisualElement _fill;
        private Label _title;
        private Label _percent;
        private Label _tip;
        private bool _wanted;
        private float _shownAt;
        private float _opacity;

        #endregion


        #region Unity API

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _current = null;

        private void Awake()
        {
            if (m_dontDestroyOnLoad && transform.parent == null) DontDestroyOnLoad(gameObject);
        }

        private void OnEnable()
        {
            _current = this;
            EnsureDocument();
        }

        private void OnDisable()
        {
            if (_current == this) _current = null;
        }

        private void Update()
        {
            UpdateWanted();
            UpdateProgress();
            UpdateFade();
        }

        #endregion


        #region Main API

        /// <summary>Shows the current loading screen until <paramref name="operation"/> is done. Returns the operation.</summary>
        public static AdderOperation Track(AdderOperation operation)
        {
            if (operation == null || operation.IsDone || _current == null) return operation;
            _current.Show(operation);
            return operation;
        }

        /// <summary>Shows this screen until <paramref name="operation"/> is done.</summary>
        public void Show(AdderOperation operation)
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
            _opacity = 0f;
            UpdateFade();
        }

        #endregion


        #region Tools and Utilities

        private void UpdateWanted()
        {
            for (var i = _tracked.Count - 1; i >= 0; i--)
            {
                if (_tracked[i].IsDone) _tracked.RemoveAt(i);
            }

            var busy = _tracked.Count > 0 || (m_trigger == Trigger.EveryLoad && Adder.IsBusy);
            if (busy && !_wanted) Begin();
            if (!busy && _wanted && Time.unscaledTime - _shownAt >= m_minimumDuration && Progress >= 0.999f) _wanted = false;
        }

        private void Begin()
        {
            _wanted = true;
            _shownAt = Time.unscaledTime;
            Progress = 0f;
            EnsureDocument();
            if (_title != null) _title.text = m_title;
            if (_tip != null) _tip.text = m_tips != null && m_tips.Length > 0 ? m_tips[Random.Range(0, m_tips.Length)] : string.Empty;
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
            else if (Adder.IsBusy) target = Adder.Progress;

            Progress = Mathf.Max(Progress, Mathf.MoveTowards(Progress, target, Time.unscaledDeltaTime * 4f));
            if (_fill == null) return;
            _fill.style.width = Length.Percent(Progress * 100f);
            _percent.text = $"{Mathf.RoundToInt(Progress * 100f)}%";
        }

        private void UpdateFade()
        {
            var target = _wanted ? 1f : 0f;
            _opacity = m_fadeDuration <= 0f ? target : Mathf.MoveTowards(_opacity, target, Time.unscaledDeltaTime / m_fadeDuration);
            if (_root == null) return;
            _root.style.opacity = _opacity;
            _root.style.display = _opacity > 0f ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void EnsureDocument()
        {
            if (_root != null && _document != null) return;
            if (m_panelSettings == null) m_panelSettings = AdderProjectSettings.Instance?.m_panelSettings;
            if (m_panelSettings == null)
            {
                Debug.LogWarning("[Adder] The Loading Screen has no Panel Settings: assign one (Adder ships one in Runtime/UI).", this);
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
            _root = new VisualElement { name = "adder-loading-screen", pickingMode = PickingMode.Position };
            Stretch(_root);
            _root.style.backgroundColor = m_background;
            _root.style.alignItems = Align.Center;
            _root.style.justifyContent = Justify.Center;
            _root.style.display = DisplayStyle.None;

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
            _fill.style.backgroundColor = m_accent;
            track.Add(_fill);
            _root.Add(track);

            _percent = Text("0%", 20, FontStyle.Normal, new Color(0.7f, 0.72f, 0.76f));
            _percent.style.marginTop = 14f;
            _root.Add(_percent);

            _tip = Text(string.Empty, 18, FontStyle.Italic, new Color(0.55f, 0.57f, 0.62f));
            _tip.style.marginTop = 36f;
            _tip.style.maxWidth = Length.Percent(60f);
            _tip.style.whiteSpace = WhiteSpace.Normal;
            _tip.style.unityTextAlign = TextAnchor.MiddleCenter;
            _root.Add(_tip);
            panel.Add(_root);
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
