using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Editor
{
    internal interface IStudioView
    {
        VisualElement Root { get; }

        void Refresh();

        void ProjectChanged();
    }

    internal sealed class StudioWindow : EditorWindow
    {
        #region Public

        public const string Title = "Stackr Studio";

        public const int SetsTab = 0;
        public const int LiveTab = 1;
        public const int StreamingTab = 2;
        public const int MapTab = 3;
        public const int AuditTab = 4;
        public const int ProfileTab = 5;

        #endregion


        #region Private and Protected

        [SerializeField] private int _tab;

        private readonly List<IStudioView> _views = new();
        private readonly List<Button> _tabs = new();
        private SetsView _sets;
        private AuditView _audit;
        private Label _modePill;
        private Label _auditBadge;
        private bool _stale;

        #endregion


        #region Unity API

        private void OnEnable()
        {
            titleContent = new GUIContent(Title, Glyphs.AssetIcon("Stackr"), "Additive scene manager");
            EditorBuildSettings.sceneListChanged += MarkStale;
            EditorSceneManager.sceneOpened += OnSceneOpened;
            EditorSceneManager.sceneClosed += OnSceneClosed;
            EditorSceneManager.newSceneCreated += OnSceneCreated;
        }

        private void OnDisable()
        {
            EditorBuildSettings.sceneListChanged -= MarkStale;
            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorSceneManager.sceneClosed -= OnSceneClosed;
            EditorSceneManager.newSceneCreated -= OnSceneCreated;
        }

        private void CreateGUI()
        {
            var root = rootVisualElement;
            Glyphs.Style(root);
            root.AddToClassList("ad-root");

            _sets = new SetsView();
            _audit = new AuditView();
            _audit.Scanned += UpdateAuditBadge;
            _views.Clear();
            _views.Add(_sets);
            _views.Add(new LiveView());
            _views.Add(new StreamingView());
            _views.Add(new MapView());
            _views.Add(_audit);
            _views.Add(new ProfileView());

            root.Add(BuildHeader());
            var body = Ui.Box("ad-body");
            foreach (var view in _views)
            {
                view.Root.style.flexGrow = 1f;
                body.Add(view.Root);
            }
            root.Add(body);
            ShowTab(_tab);
            root.schedule.Execute(Tick).Every(100);
        }

        private void OnProjectChange()
        {
            SceneSetCache.InvalidateAssets();
            RefreshViews();
        }

        #endregion


        #region Main API

        [MenuItem("Tools/Stackr/Stackr Studio %&s", priority = 0)]
        [MenuItem("Window/Stackr Studio", priority = 2100)]
        public static void OpenFromMenu() => Open();

        [MenuItem("Tools/Stackr/Documentation", priority = 40)]
        public static void OpenDocumentation() => OpenPage(StackrLinks.Index);

        internal static void OpenPage(string page) => EditorUtility.OpenWithDefaultApp(System.IO.Path.GetFullPath(StackrLinks.Folder + page));

        public static StudioWindow Open()
        {
            var window = GetWindow<StudioWindow>();
            window.minSize = new Vector2(720f, 400f);
            window.Show();
            return window;
        }

        public static void Open(SceneSet set)
        {
            var window = Open();
            window.ShowTab(SetsTab);
            window._sets?.Select(set);
        }

#if UNITY_6000_3_OR_NEWER
        [OnOpenAsset]
        public static bool OnOpenAsset(EntityId entityId, int line) => OpenAsset(EditorUtility.EntityIdToObject(entityId));
#else
        [OnOpenAsset]
        public static bool OnOpenAsset(int instanceId, int line) => OpenAsset(EditorUtility.InstanceIDToObject(instanceId));
#endif

        public void ShowTab(int index)
        {
            if (_views.Count == 0) return;
            _tab = Mathf.Clamp(index, 0, _views.Count - 1);
            for (var i = 0; i < _views.Count; i++)
            {
                Ui.Show(_views[i].Root, i == _tab);
                _tabs[i].EnableInClassList("ad-tab--active", i == _tab);
            }
            _views[_tab].Refresh();
        }

        #endregion


        #region Tools and Utilities

        private static bool OpenAsset(Object asset)
        {
            if (asset is not SceneSet set) return false;
            Open(set);
            return true;
        }

        private VisualElement BuildHeader()
        {
            var header = Ui.Box("ad-header");
            header.Add(Glyphs.Icon(Glyphs.Logo, "ad-icon--title"));
            header.Add(Ui.Styled("Stackr", "ad-title"));
            header.RegisterCallback<GeometryChangedEvent>(change =>
            {
                header.EnableInClassList("ad-header--compact", change.newRect.width < 760f);
                header.EnableInClassList("ad-header--tiny", change.newRect.width < 480f);
            });
            AddTab(header, Glyphs.Sets, "Scene Sets", SetsTab);
            AddTab(header, Glyphs.Live, "Live", LiveTab);
            AddTab(header, Glyphs.Streaming, "Streaming", StreamingTab);
            AddTab(header, Glyphs.Map, "Map", MapTab);
            var audit = AddTab(header, Glyphs.Warning, "Audit", AuditTab);
            _auditBadge = Ui.Styled(string.Empty, "ad-tab-badge");
            audit.Add(_auditBadge);
            UpdateAuditBadge();
            AddTab(header, Glyphs.Time, "Profile", ProfileTab);

            header.Add(Ui.Spacer());
            _modePill = Ui.Styled("Edit Mode", "ad-pill");
            header.Add(_modePill);
            header.Add(Ui.IconButton(Glyphs.Fix, "Quick Setup: settings, boot set, loading screen, build", QuickSetupWindow.Open, "ad-button--flat"));
            header.Add(Ui.IconButton(Glyphs.Settings, "Project Settings > Stackr", () => SettingsService.OpenProjectSettings("Project/Stackr"), "ad-button--flat"));
            header.Add(Ui.IconButton(Glyphs.Docs, "Documentation", OpenDocumentation, "ad-button--flat", "ad-header-extra"));
            return header;
        }

        private Button AddTab(VisualElement header, string glyph, string text, int index)
        {
            var tab = new Button(() => ShowTab(index));
            tab.AddToClassList("ad-tab");
            tab.tooltip = text;
            tab.Add(Glyphs.Icon(glyph));
            tab.Add(Ui.Styled(text, "ad-tab-label"));
            header.Add(tab);
            _tabs.Add(tab);
            return tab;
        }

        private void MarkStale() => _stale = true;

        private void OnSceneOpened(Scene scene, OpenSceneMode mode) => MarkStale();

        private void OnSceneClosed(Scene scene) => MarkStale();

        private void OnSceneCreated(Scene scene, NewSceneSetup setup, NewSceneMode mode) => MarkStale();

        private void RefreshViews()
        {
            _stale = false;
            foreach (var view in _views) view.ProjectChanged();
            UpdateAuditBadge();
        }

        private void UpdateAuditBadge()
        {
            if (_auditBadge == null || _audit == null) return;
            var count = _audit.ProblemCount;
            _auditBadge.text = count.ToString();
            Ui.Show(_auditBadge, count > 0);
        }

        private void Tick()
        {
            if (_views.Count == 0) return;
            if (_stale) RefreshViews();
            Glyphs.Style(rootVisualElement);
            var playing = Application.isPlaying;
            var busy = playing && Stackr.IsBusy;
            _modePill.text = !playing ? "Edit Mode" : busy ? $"Loading {Stackr.Progress:P0}" : "Play Mode";
            _modePill.EnableInClassList("ad-pill--live", playing && !busy);
            _modePill.EnableInClassList("ad-pill--busy", busy);
            _views[_tab].Refresh();
        }

        #endregion
    }
}
