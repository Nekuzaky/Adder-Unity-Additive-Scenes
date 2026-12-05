using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Editor
{
    internal sealed class WelcomeWindow : EditorWindow
    {
        #region Public

        public const string Title = "Welcome to Stackr";
        public const string GettingStarted = "getting-started.md";

        #endregion


        #region Private and Protected

        private const string HiddenKey = "Stackr.Welcome.Hidden.";
        private const string SessionKey = "Stackr.Welcome.Opened";

        private readonly List<(VisualElement card, Func<WelcomeStatus, bool> done, Func<WelcomeStatus, string> detail, Label label)> _cards = new();
        private VisualElement _checklist;

        #endregion


        #region Unity API

        private void CreateGUI()
        {
            var root = rootVisualElement;
            Glyphs.Style(root);
            root.AddToClassList("ad-root");
            var scroll = new ScrollView();
            root.Add(scroll);
            var content = Ui.Box("ad-content", "ad-welcome");
            scroll.Add(content);

            content.Add(InspectorKit.Card("Stackr", Title, "Stackr loads scenes additively in Scene Sets. These steps take a project from nothing to a working setup. Each one is a single click and can be redone at any time.", GettingStarted));

            content.Add(Ui.GroupTitle(Glyphs.Ok, "Your project"));
            _checklist = Ui.Box("ad-welcome-checklist");
            content.Add(_checklist);

            content.Add(Ui.GroupTitle(Glyphs.Fix, "Steps"));
            AddCard(content, Glyphs.Fix, "Quick Setup",
                "Creates the Stackr settings, makes your main scene the persistent boot set loaded at start, adds a loading screen and fills the build list.",
                "Open Quick Setup", QuickSetupWindow.Open,
                status => status.SetUp,
                status => status.SetUp ? "Settings and boot set are ready." : status.m_settings ? "Settings exist, no boot set yet." : "No Stackr settings yet.");
            AddCard(content, Glyphs.Sets, "Import my build scenes",
                "Creates one Scene Set per enabled scene of the build list that is not in a set yet, then offers to make the first one the boot set.",
                "Import Build Scenes", ImportBuildScenes,
                status => status.m_sets > 0,
                status => status.m_sets > 0 ? $"{Ui.Count(status.m_sets, "Scene Set")} in the project." : "No Scene Set yet.");
            AddCard(content, Glyphs.Zone, "Split the open scene into cells",
                "Cuts a large scene into a grid of cell scenes, one Scene Set and one Streaming Zone per cell, so the world streams around the player.",
                "Split Scene", OpenSplit,
                status => status.m_zones > 0,
                status => status.m_zones > 0 ? $"{Ui.Count(status.m_zones, "Streaming Zone")} in the open scenes." : "No Streaming Zone in the open scenes.");
            AddCard(content, Glyphs.Open, "Open the demo",
                "A persistent core and five chunks along a road that stream in and out as the player walks. Open it and press Play.",
                "Open Demo", OpenDemo,
                status => status.m_demoBoot != null,
                status => status.m_demoBoot ?? "Not imported: Window > Package Manager > Stackr > Samples > Stackr Demo > Import.");
            AddCard(content, Glyphs.Logo, "Open Stackr Studio",
                "Browse and edit every Scene Set, watch loads live in Play Mode, profile load times, check streaming zones and audit the project.",
                "Open Studio", () => StudioWindow.Open(),
                null, null);
            AddCard(content, Glyphs.Docs, "Read the documentation",
                "Getting started, concepts, streaming, transitions, scripting and troubleshooting. The pages ship with the package and work offline.",
                "Open Documentation", StudioWindow.OpenDocumentation,
                null, null);

            var footer = Ui.Box("ad-welcome-footer");
            var hide = new Toggle("Don't show again") { value = IsHidden, tooltip = "Stop opening this window when the project opens. It stays in Tools > Stackr > Welcome." };
            hide.RegisterValueChangedCallback(change => IsHidden = change.newValue);
            footer.Add(hide);
            footer.Add(Ui.Spacer());
            footer.Add(Ui.TextButton(null, "Close", Close, "ad-button--small"));
            content.Add(footer);

            RefreshStatus();
        }

        private void OnFocus() => RefreshStatus();

        private void OnProjectChange() => RefreshStatus();

        private void OnHierarchyChange() => RefreshStatus();

        #endregion


        #region Main API

        public static bool IsHidden
        {
            get => EditorPrefs.GetBool(HiddenKey + ProjectKey, false);
            set => EditorPrefs.SetBool(HiddenKey + ProjectKey, value);
        }

        public static string ProjectKey => PlayerSettings.productGUID.ToString("N");

        [MenuItem("Tools/Stackr/Welcome", priority = 41)]
        public static void Open()
        {
            var window = GetWindow<WelcomeWindow>(utility: false, title: Title, focus: true);
            window.minSize = new Vector2(520f, 560f);
            window.Show();
        }

        public static bool ShouldOpenAutomatically(bool hidden, bool openedThisSession, bool batchMode, bool playing) =>
            !hidden && !openedThisSession && !batchMode && !playing;

        internal static void OpenOnStartup()
        {
            var opened = SessionState.GetBool(SessionKey, false);
            if (!ShouldOpenAutomatically(IsHidden, opened, Application.isBatchMode, EditorApplication.isPlayingOrWillChangePlaymode)) return;
            SessionState.SetBool(SessionKey, true);
            Open();
        }

        #endregion


        #region Tools and Utilities

        private void AddCard(VisualElement parent, string glyph, string title, string description, string action, Action click, Func<WelcomeStatus, bool> done, Func<WelcomeStatus, string> detail)
        {
            var card = Ui.Box("ad-welcome-card");
            var icon = Glyphs.Icon(glyph, "ad-welcome-icon");
            card.Add(icon);
            var text = Ui.Box("ad-welcome-text");
            text.Add(Ui.Styled(title, "ad-welcome-title"));
            text.Add(Ui.Styled(description, "ad-welcome-description"));
            var label = Ui.Styled(string.Empty, "ad-welcome-detail");
            text.Add(label);
            card.Add(text);
            card.Add(Ui.TextButton(null, action, () =>
            {
                click();
                RefreshStatus();
            }, "ad-welcome-action"));
            parent.Add(card);
            _cards.Add((card, done, detail, label));
        }

        private void RefreshStatus()
        {
            if (_checklist == null) return;
            var status = WelcomeSteps.Read();

            _checklist.Clear();
            AddCheck(status.m_settings, "Stackr settings exist (Project Settings > Stackr).", "No Stackr settings yet: Quick Setup creates them.");
            AddCheck(status.m_bootSet, "A boot set is loaded when the game starts.", "No boot set: Quick Setup or Import Build Scenes makes one.");
            AddCheck(status.m_sets > 0, $"{Ui.Count(status.m_sets, "Scene Set")} in the project.", "No Scene Set yet.");
            AddCheck(status.m_zones > 0, $"{Ui.Count(status.m_zones, "Streaming Zone")} in the open scenes.", "No Streaming Zone in the open scenes (only needed to stream a world).");

            foreach (var (card, done, detail, label) in _cards)
            {
                var finished = done != null && done(status);
                card.EnableInClassList("ad-welcome-card--done", finished);
                label.text = detail?.Invoke(status) ?? string.Empty;
                Ui.Show(label, detail != null);
            }
        }

        private void AddCheck(bool done, string doneText, string todoText)
        {
            var row = Ui.Box("ad-welcome-check");
            row.Add(Glyphs.Icon(done ? Glyphs.Ok : Glyphs.Unloaded, done ? "ad-icon--good" : "ad-icon--dim"));
            row.Add(Ui.Styled(done ? doneText : todoText, done ? "ad-welcome-check-done" : "ad-welcome-check-todo"));
            _checklist.Add(row);
        }

        private static void ImportBuildScenes() => EditorApplication.ExecuteMenuItem("Tools/Stackr/Import Build Scenes...");

        private static void OpenSplit()
        {
            if (!SplitWindow.CanOpen())
            {
                EditorUtility.DisplayDialog("Stackr", "Leave Play Mode first: splitting a scene edits and saves scene files.", "OK");
                return;
            }
            SplitWindow.Open();
        }

        private static void OpenDemo()
        {
            var path = WelcomeSteps.Read().m_demoBoot;
            if (path == null)
            {
                if (EditorUtility.DisplayDialog("Stackr Demo", "The demo is a sample of the package and is not imported yet.\n\nOpen Window > Package Manager, select Stackr, open the Samples tab and click Import next to Stackr Demo. Then click Open Demo again.", "Open Package Manager", "Cancel"))
                    UnityEditor.PackageManager.UI.Window.Open("com.nekuzaky.stackr");
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Stackr", "Leave Play Mode first, then open the demo.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            if (scene != null) EditorGUIUtility.PingObject(scene);
        }

        #endregion
    }

    [InitializeOnLoad]
    internal static class WelcomeStartup
    {
        #region Unity API

        static WelcomeStartup() => EditorApplication.delayCall += WelcomeWindow.OpenOnStartup;

        #endregion
    }
}
