using System.Collections.Generic;
using System.Linq;
using Nekuzaky.Stackr.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Stackr.Tests
{
    public sealed class WorkflowTests
    {
        #region Private and Protected

        private const string Folder = "Assets/StackrWorkflowTests";
        private readonly List<Object> _created = new();
        private EditorBuildSettingsScene[] _buildScenes;

        #endregion


        #region Unity API

        [SetUp]
        public void CreateFolder()
        {
            _buildScenes = EditorBuildSettings.scenes;
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "StackrWorkflowTests");
        }

        [TearDown]
        public void CleanUp()
        {
            EditorBuildSettings.scenes = _buildScenes;
            foreach (var created in _created)
            {
                if (created != null) Object.DestroyImmediate(created);
            }
            _created.Clear();
            for (var i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.path.StartsWith(Folder) && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, removeScene: true);
            }
            AssetDatabase.DeleteAsset(Folder);
        }

        #endregion


        #region Main API

        [Test]
        public void AppendScenes_AddsNewScenesOnce_AndSkipsMissingOnes()
        {
            var first = CreateScene("First");
            var second = CreateScene("Second");
            var third = CreateScene("Third");
            var set = Set("Level", first);

            var added = SceneSetWorkflow.AppendScenes(set, new[] { second, first, second, third, Folder + "/Missing.unity" });

            Assert.AreEqual(2, added);
            CollectionAssert.AreEqual(new[] { first, second, third }, set.m_scenes.Select(reference => reference.Path));
            Assert.AreEqual(0, SceneSetWorkflow.AppendScenes(set, new[] { first, third }));
        }

        [Test]
        public void AppendScenes_IsUndoable()
        {
            var first = CreateScene("First");
            var second = CreateScene("Second");
            var set = Set("Level", first);
            Undo.IncrementCurrentGroup();

            SceneSetWorkflow.AppendScenes(set, new[] { second });
            Undo.PerformUndo();

            CollectionAssert.AreEqual(new[] { first }, set.m_scenes.Select(reference => reference.Path));
        }

        [Test]
        public void ScenePaths_KeepsOnlySceneAssets()
        {
            var path = CreateScene("First");
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            var other = Set("Other");

            CollectionAssert.AreEqual(new[] { path }, SceneSetWorkflow.ScenePaths(new Object[] { scene, other, scene }));
            CollectionAssert.IsEmpty(SceneSetWorkflow.ScenePaths(null));
        }

        [Test]
        public void UpdateFromScenes_ReplacesItsScenes_KeepsIncludes_AndFollowsTheActiveScene()
        {
            var terrain = CreateScene("Terrain");
            var oldScene = CreateScene("Old");
            var gameplay = CreateScene("Gameplay");
            var lighting = CreateScene("Lighting");
            var include = Set("Terrain", terrain);
            var set = Set("Level", oldScene);
            set.m_includes = new[] { include };

            Assert.IsTrue(SceneSetWorkflow.UpdateFromScenes(set, new List<string> { terrain, gameplay, lighting }, lighting));

            CollectionAssert.AreEqual(new[] { gameplay, lighting }, set.m_scenes.Select(reference => reference.Path));
            CollectionAssert.AreEqual(new[] { include }, set.m_includes);
            Assert.AreEqual(1, set.m_activeScene);
        }

        [Test]
        public void UpdateFromScenes_WithTheActiveSceneElsewhere_KeepsTheCurrentActiveScene()
        {
            var terrain = CreateScene("Terrain");
            var gameplay = CreateScene("Gameplay");
            var include = Set("Terrain", terrain);
            var set = Set("Level");
            set.m_includes = new[] { include };

            Assert.IsTrue(SceneSetWorkflow.UpdateFromScenes(set, new List<string> { terrain, gameplay }, terrain));

            Assert.AreEqual(-1, set.m_activeScene);
        }

        [Test]
        public void UpdateFromScenes_WithoutSavedScenes_ChangesNothing()
        {
            var first = CreateScene("First");
            var set = Set("Level", first);

            Assert.IsFalse(SceneSetWorkflow.UpdateFromScenes(set, new List<string> { string.Empty, Folder + "/Missing.unity" }, string.Empty));
            CollectionAssert.AreEqual(new[] { first }, set.m_scenes.Select(reference => reference.Path));
        }

        [Test]
        public void UpdateFromScenes_IsUndoable()
        {
            var first = CreateScene("First");
            var second = CreateScene("Second");
            var set = Set("Level", first);
            Undo.IncrementCurrentGroup();

            SceneSetWorkflow.UpdateFromScenes(set, new List<string> { second }, second);
            Undo.PerformUndo();

            CollectionAssert.AreEqual(new[] { first }, set.m_scenes.Select(reference => reference.Path));
        }

        [Test]
        public void OpenSavedScenes_ListsTheOpenScenes()
        {
            var path = CreateScene("Open");
            EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

            CollectionAssert.Contains(SceneSetWorkflow.OpenSavedScenes(), path);
        }

        [Test]
        public void Panel_KeepsAnActiveSceneSetWithTheScenes()
        {
            var first = CreateScene("First");
            var second = CreateScene("Second");
            var set = Set("Level", first);
            var panel = new SceneSetPanel(new SerializedObject(set), withActions: false);

            SceneSetWorkflow.UpdateFromScenes(set, new List<string> { first, second }, second);
            panel.Refresh(force: false);

            Assert.AreEqual(1, set.m_activeScene);
        }

        [Test]
        public void BuildScenesWithoutSet_ListsEnabledBuildScenesNoSetUses()
        {
            var free = CreateScene("Free");
            var used = CreateScene("Used");
            var disabled = CreateScene("Disabled");
            var set = Set("Used", used);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(free, true),
                new EditorBuildSettingsScene(used, true),
                new EditorBuildSettingsScene(disabled, false),
            };

            CollectionAssert.AreEqual(new[] { free }, SceneSetWorkflow.BuildScenesWithoutSet(new[] { set }));
        }

        [Test]
        public void ImportBuildScenes_CreatesOneSetPerSceneInTheFolder()
        {
            var first = CreateScene("SC_First");
            var second = CreateScene("SC_Second");
            AssetDatabase.CreateFolder(Folder, "Sets");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(second, true), new EditorBuildSettingsScene(first, true) };

            var created = SceneSetWorkflow.ImportBuildScenes(Folder + "/Sets");

            Assert.AreEqual(2, created.Count);
            Assert.AreEqual(Folder + "/Sets/SO_First.asset", AssetDatabase.GetAssetPath(created[0]));
            Assert.AreEqual(first, created[0].m_scenes[0].Path);
            Assert.AreEqual(second, created[1].m_scenes[0].Path);
            CollectionAssert.IsEmpty(SceneSetWorkflow.ImportBuildScenes(Folder + "/Sets"));
        }

        [Test]
        public void ProjectRelative_AcceptsOnlyFoldersOfTheProject()
        {
            Assert.AreEqual("Assets", SceneSetWorkflow.ProjectRelative(Application.dataPath));
            Assert.AreEqual("Assets/Sets/Levels", SceneSetWorkflow.ProjectRelative(Application.dataPath + "/Sets/Levels/"));
            Assert.IsNull(SceneSetWorkflow.ProjectRelative(System.IO.Path.GetTempPath()));
        }

        [Test]
        public void EmptySet_Duplicate_AndRename_WorkOnAssets()
        {
            var set = SceneSetWorkflow.CreateEmptySet(Folder);
            Assert.AreEqual(Folder + "/SO_SceneSet.asset", AssetDatabase.GetAssetPath(set));
            Assert.AreEqual(0, set.Count);

            var copy = SceneSetWorkflow.Duplicate(set);
            Assert.IsNotNull(copy);
            Assert.AreNotEqual(AssetDatabase.GetAssetPath(set), AssetDatabase.GetAssetPath(copy));

            Assert.IsNull(SceneSetWorkflow.Rename(copy, "SO_Renamed"));
            Assert.AreEqual(Folder + "/SO_Renamed.asset", AssetDatabase.GetAssetPath(copy));
        }

        [Test]
        public void Audit_MissingBootSet_OnlyWhenLoadingOnStart()
        {
            var settings = ScriptableObject.CreateInstance<StackrProjectSettings>();
            _created.Add(settings);

            Assert.IsFalse(AuditView.MissesBootSet(null));
            settings.m_loadBootSetOnStart = true;
            Assert.IsTrue(AuditView.MissesBootSet(settings));
            settings.m_loadBootSetOnStart = false;
            Assert.IsFalse(AuditView.MissesBootSet(settings));
            settings.m_loadBootSetOnStart = true;
            settings.m_bootSet = Set("Boot");
            Assert.IsFalse(AuditView.MissesBootSet(settings));
        }

        [Test]
        public void Audit_FindsLoadersWithoutASet()
        {
            var empty = Track(new GameObject("Empty")).AddComponent<SceneSetLoader>();
            var full = Track(new GameObject("Full")).AddComponent<SceneSetLoader>();
            full.m_sceneSet = Set("Level");

            CollectionAssert.AreEqual(new[] { empty }, AuditView.LoadersWithoutSet(new[] { empty, full, null }));
        }

        [Test]
        public void Audit_FindsDuplicateIds_AndNewIdsKeepsTheFirst()
        {
            var first = Id("First", "same");
            var second = Id("Second", "same");
            var other = Id("Other", "other");

            var duplicates = AuditView.DuplicateIds(new[] { first, second, other });
            Assert.AreEqual(1, duplicates.Count);
            CollectionAssert.AreEquivalent(new[] { first, second }, duplicates[0]);

            AuditView.GiveNewIds(duplicates[0]);
            Assert.AreEqual("same", duplicates[0][0].Id);
            Assert.AreNotEqual("same", duplicates[0][1].Id);
            CollectionAssert.IsEmpty(AuditView.DuplicateIds(new[] { first, second, other }));
        }

        [Test]
        public void LiveFilter_HidesCleanups()
        {
            Assert.IsTrue(LiveView.Matches(0, StackrEventKind.Cleanup));
            Assert.IsFalse(LiveView.Matches(1, StackrEventKind.Cleanup));
            Assert.IsFalse(LiveView.Matches(1, StackrEventKind.LightProbes));
            Assert.IsTrue(LiveView.Matches(1, StackrEventKind.Failed));
            Assert.IsTrue(LiveView.Matches(4, StackrEventKind.Failed));
            Assert.IsFalse(LiveView.Matches(2, StackrEventKind.Unloaded));
        }

        [Test]
        public void TriggerTag_ShowsOnlyForTriggerTiming()
        {
            var loader = Track(new GameObject("Loader")).AddComponent<SceneSetLoader>();
            Assert.IsFalse(SceneSetLoaderEditor.ShowsTriggerTag(new[] { loader }));
            loader.m_timing = SceneSetLoader.Timing.OnTriggerEnter;
            Assert.IsTrue(SceneSetLoaderEditor.ShowsTriggerTag(new[] { loader }));
        }

        [Test]
        public void TransitionDescription_NamesTheStyleAndTheImage()
        {
            var wipe = StackrTransition.Wipe(StackrTransition.WipeDirection.Right, 0.4f, 0.4f);
            var circle = StackrTransition.Circle(0.5f, 0.5f);
            var image = new Texture2D(2, 2) { name = "Logo" };
            _created.Add(wipe);
            _created.Add(circle);
            _created.Add(image);
            circle.m_image = image;

            StringAssert.StartsWith("Wipe right in 0.4 s", StackrTransitionEditor.Describe(wipe));
            StringAssert.StartsWith("Circle closes in 0.5 s with Logo", StackrTransitionEditor.Describe(circle));
        }

        [Test]
        public void LoadingScreen_WarnsWhenWaitingOnEveryLoad()
        {
            var screen = Track(new GameObject("Screen")).AddComponent<LoadingScreen>();
            screen.m_waitForInput = true;
            Assert.IsFalse(LoadingScreenEditor.WaitsOnEveryLoad(screen));
            screen.m_trigger = LoadingScreen.Trigger.EveryLoad;
            Assert.IsTrue(LoadingScreenEditor.WaitsOnEveryLoad(screen));
        }

        [Test]
        public void Fit_OpensAClosedSetForTheMeasure()
        {
            var path = CreateScene("Chunk");
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SceneManager.MoveGameObjectToScene(cube, scene);
            cube.transform.position = new Vector3(4f, 0f, 0f);
            EditorSceneManager.SaveScene(scene);
            EditorSceneManager.CloseScene(scene, removeScene: true);
            var zone = Track(new GameObject("Zone")).AddComponent<StreamingZone>();
            zone.m_sceneSet = Set("Chunk", path);

            Assert.IsTrue(StreamingZoneEditor.Fit(zone));

            Assert.IsFalse(SceneSetTools.IsOpen(path));
            Assert.AreEqual(0f, Vector3.Distance(new Vector3(4f, 0f, 0f), zone.m_center), 0.001f);
            Assert.AreEqual(1f, zone.m_size.x, 0.001f);
        }

        #endregion


        #region Tools and Utilities

        private static string CreateScene(string name)
        {
            var path = $"{Folder}/{name}.unity";
            EditorToolTests.WriteScene(path, name + " Root");
            return path;
        }

        private SceneSet Set(string name, params string[] scenes)
        {
            var set = SceneSet.Create(name, scenes);
            _created.Add(set);
            return set;
        }

        private GameObject Track(GameObject gameObject)
        {
            _created.Add(gameObject);
            return gameObject;
        }

        private SceneObjectId Id(string name, string id)
        {
            var host = Track(new GameObject(name));
            host.SetActive(false);
            var component = host.AddComponent<SceneObjectId>();
            var serialized = new SerializedObject(component);
            serialized.FindProperty("_id").stringValue = id;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return component;
        }

        #endregion
    }
}
