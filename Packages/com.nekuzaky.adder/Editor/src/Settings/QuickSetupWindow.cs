using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder.Editor
{
    /// <summary>
    /// Sets a project up for Adder in one click: settings, a persistent boot set loaded at start, a Loading
    /// Screen in the boot scene, a default fade transition, and the build's scene list.
    /// </summary>
    internal sealed class QuickSetupWindow : EditorWindow
    {
        #region Private and Protected

        private const string Folder = "Assets/Settings/Adder";

        private ObjectField _bootScene;
        private Toggle _loadingScreen;
        private Toggle _transition;
        private Toggle _build;
        private VisualElement _report;

        #endregion


        #region Unity API

        private void CreateGUI()
        {
            var root = rootVisualElement;
            Glyphs.Style(root);
            root.AddToClassList("ad-root");
            var content = Ui.Box("ad-content");
            root.Add(content);

            content.Add(InspectorKit.Card("Adder", "Quick Setup", "Everything a project needs to use Adder, in one click. Each step is skipped if it is already done.", AdderLinks.Settings));
            content.Add(Ui.GroupTitle(Glyphs.Persistent, "Boot scene"));
            content.Add(Ui.Help("The scene with the player, cameras, managers and UI. Adder makes it a persistent set loaded when the game starts, so you can press Play from any level scene."));
            _bootScene = new ObjectField("Boot Scene") { objectType = typeof(SceneAsset), allowSceneObjects = false, value = GuessBootScene() };
            content.Add(_bootScene);

            content.Add(Ui.GroupTitle(Glyphs.Fix, "Extras"));
            _loadingScreen = new Toggle("Add a Loading Screen to it") { value = true };
            _transition = new Toggle("Create a default fade transition") { value = true };
            _build = new Toggle("Add every set to the build (boot scene first)") { value = true };
            content.Add(_loadingScreen);
            content.Add(_transition);
            content.Add(_build);

            var run = Ui.TextButton(Glyphs.Ok, "Set Up Adder", Run, "ad-button--primary");
            run.style.marginTop = 12f;
            run.style.height = 30f;
            content.Add(run);
            _report = new VisualElement { style = { marginTop = 8f } };
            content.Add(_report);
        }

        #endregion


        #region Main API

        [MenuItem("Tools/Adder/Quick Setup...", priority = 10)]
        public static void Open()
        {
            var window = GetWindow<QuickSetupWindow>(utility: true, title: "Adder Quick Setup");
            window.minSize = new Vector2(460f, 420f);
            window.Show();
        }

        #endregion


        #region Tools and Utilities

        private void Run()
        {
            _report.Clear();
            var settings = AdderSettingsProvider.GetOrCreate();
            Report("Adder settings ready (Project Settings > Adder).");
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();

            var scene = _bootScene.value as SceneAsset;
            if (scene != null) SetUpBoot(settings, AssetDatabase.GetAssetPath(scene));
            else Report("No boot scene chosen: the boot set is left as it is.", warn: true);

            if (_transition.value && settings.m_defaultTransition == null)
            {
                var fade = AdderTransition.Fade();
                AssetDatabase.CreateAsset(fade, $"{Folder}/SO_Transition_Fade.asset");
                settings.m_defaultTransition = fade;
                Report("Created SO_Transition_Fade, the default transition.");
            }

            if (_build.value) SetUpBuild(settings);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            AdderSettingsProvider.RefreshCatalog(settings);
            Report("Done. Press Play from any scene: the boot set comes with it.");
        }

        private void SetUpBoot(AdderProjectSettings settings, string scenePath)
        {
            var set = settings.m_bootSet;
            if (set == null || !set.Contains(scenePath))
            {
                set = CreateInstance<SceneSet>();
                set.m_scenes = new[] { new SceneReference(scenePath, AssetDatabase.AssetPathToGUID(scenePath)) };
                set.m_persistent = true;
                set.m_priority = LoadPriority.High;
                AssetDatabase.CreateAsset(set, AssetDatabase.GenerateUniqueAssetPath($"{Folder}/SO_Boot.asset"));
                settings.m_bootSet = set;
                Report($"Created the persistent boot set {set.name} with {Path.GetFileNameWithoutExtension(scenePath)}.");
            }
            settings.m_loadBootSetOnStart = true;
            if (_loadingScreen.value) AddLoadingScreen(settings, scenePath);
        }

        private void AddLoadingScreen(AdderProjectSettings settings, string scenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = SceneManager.GetSceneByPath(scenePath);
            var opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);

            if (scene.GetRootGameObjects().Any(root => root.GetComponentInChildren<LoadingScreen>(includeInactive: true) != null))
                Report("The boot scene already has a Loading Screen.");
            else
            {
                var host = new GameObject("Loading Screen");
                SceneManager.MoveGameObjectToScene(host, scene);
                host.AddComponent<LoadingScreen>().m_panelSettings = settings.m_panelSettings;
                Undo.RegisterCreatedObjectUndo(host, "Add Loading Screen");
                EditorSceneManager.SaveScene(scene);
                Report("Added a Loading Screen to the boot scene.");
            }
            if (opened && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, removeScene: true);
        }

        private void SetUpBuild(AdderProjectSettings settings)
        {
            var paths = new List<string>();
            settings.m_bootSet?.CollectScenes(paths);
            foreach (var set in SceneSetTools.FindAll()) paths.AddRange(SceneSetTools.MissingFromBuild(set));
            SceneSetTools.AddToBuild(paths.Distinct());

            // The first scene of the build is what a player opens: make it the boot scene.
            if (paths.Count > 0)
            {
                var scenes = EditorBuildSettings.scenes.ToList();
                var index = scenes.FindIndex(scene => scene.path == paths[0]);
                if (index > 0)
                {
                    var boot = scenes[index];
                    scenes.RemoveAt(index);
                    scenes.Insert(0, boot);
                    EditorBuildSettings.scenes = scenes.ToArray();
                }
            }
            Report("The build's scene list has every scene of every set, the boot scene first.");
        }

        private static Object GuessBootScene()
        {
            var settings = AdderSettingsProvider.Find();
            var path = settings?.m_bootSet != null && settings.m_bootSet.Count > 0 ? settings.m_bootSet.m_scenes[0]?.Path : null;
            path ??= EditorBuildSettings.scenes.FirstOrDefault(scene => scene.enabled)?.path;
            path ??= SceneManager.GetActiveScene().path;
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        }

        private void Report(string text, bool warn = false) => _report.Add(warn ? Ui.Problem(text) : Ui.Ok(text));

        #endregion
    }
}
