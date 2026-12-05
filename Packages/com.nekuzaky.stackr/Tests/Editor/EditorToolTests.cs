using System.Linq;
using Nekuzaky.Stackr.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Nekuzaky.Stackr.Tests
{
    public sealed class EditorToolTests
    {
        #region Private and Protected

        private const string Folder = "Assets/StackrEditorToolTests";
        private EditorBuildSettingsScene[] _buildScenes;

        #endregion


        #region Unity API

        [SetUp]
        public void CreateFolder()
        {
            _buildScenes = EditorBuildSettings.scenes;
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "StackrEditorToolTests");
        }

        [TearDown]
        public void DeleteFolder()
        {
            EditorBuildSettings.scenes = _buildScenes;
            AssetDatabase.DeleteAsset(Folder);
        }

        #endregion


        #region Main API

        [Test]
        public void SceneReference_FollowsTheSceneWhenItIsMoved()
        {
            var path = CreateScene("Before");
            var reference = new SceneReference(path, AssetDatabase.AssetPathToGUID(path));

            Assert.IsEmpty(AssetDatabase.MoveAsset(path, Folder + "/After.unity"));

            Assert.AreEqual(Folder + "/After.unity", reference.Path);
            Assert.AreEqual("After", reference.Name);
            Assert.IsTrue(reference.Refresh());
        }

        [Test]
        public void SceneObjectId_OnASecondPrefabInstance_IsSavedAsAnOverride()
        {
            var source = new GameObject("Marked");
            source.AddComponent<SceneObjectId>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(source, Folder + "/Marked.prefab");
            Object.DestroyImmediate(source);

            var first = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var second = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                var id = second.GetComponent<SceneObjectId>();

                Assert.AreNotEqual(first.GetComponent<SceneObjectId>().Id, id.Id);
                Assert.IsTrue(PrefabUtility.GetPropertyModifications(second).Any(change => change.propertyPath == "_id" && change.value == id.Id));
            }
            finally
            {
                Object.DestroyImmediate(first);
                Object.DestroyImmediate(second);
            }
        }

        [Test]
        public void SceneReference_WithoutGuid_UsesItsPath()
        {
            var reference = new SceneReference("Assets/Somewhere/Level.unity");

            Assert.AreEqual("Assets/Somewhere/Level.unity", reference.Path);
            Assert.IsTrue(reference.IsValid);
            Assert.IsFalse(new SceneReference().IsValid);
        }

        [Test]
        public void Validate_ReportsEmptySlotsMissingScenesAndDuplicates()
        {
            var path = CreateScene("Level");
            var set = ScriptableObject.CreateInstance<SceneSet>();
            set.m_scenes = new[]
            {
                new SceneReference(path, AssetDatabase.AssetPathToGUID(path)),
                new SceneReference(path, AssetDatabase.AssetPathToGUID(path)),
                null,
                new SceneReference("Assets/Nowhere.unity"),
            };

            var problems = SceneSetTools.Validate(set);
            Object.DestroyImmediate(set);

            Assert.AreEqual(3, problems.Count, string.Join("\n", problems));
            Assert.IsTrue(problems.Any(problem => problem.Contains("twice")));
            Assert.IsTrue(problems.Any(problem => problem.Contains("empty")));
            Assert.IsTrue(problems.Any(problem => problem.Contains("no longer exists")));
        }

        [Test]
        public void AddToBuild_AddsMissingScenesOnce()
        {
            var path = CreateScene("Level");
            var set = SceneSet.Create("Set", path);

            Assert.AreEqual(1, SceneSetTools.MissingFromBuild(set).Count);
            Assert.AreEqual(1, SceneSetTools.AddToBuild(SceneSetTools.MissingFromBuild(set)));
            Assert.AreEqual(0, SceneSetTools.AddToBuild(new[] { path }));
            Assert.IsEmpty(SceneSetTools.MissingFromBuild(set));
            Object.DestroyImmediate(set);
        }

        [Test]
        public void RefreshPaths_RewritesMovedScenesInSetAssets()
        {
            var path = CreateScene("Old");
            var set = ScriptableObject.CreateInstance<SceneSet>();
            set.m_scenes = new[] { new SceneReference(path, AssetDatabase.AssetPathToGUID(path)) };
            AssetDatabase.CreateAsset(set, Folder + "/SO_Set.asset");
            AssetDatabase.MoveAsset(path, Folder + "/New.unity");

            Assert.GreaterOrEqual(SceneSetTools.RefreshPaths(), 1);
            var serialized = new SerializedObject(set).FindProperty("m_scenes").GetArrayElementAtIndex(0).FindPropertyRelative("_path").stringValue;

            Assert.AreEqual(Folder + "/New.unity", serialized);
        }

        [Test]
        public void EditorStreaming_OpensNearSetsAndClosesThemFarAway()
        {
            var path = CreateScene("Chunk");
            var set = SceneSet.Create("Chunk", path);
            var zone = new GameObject("Zone").AddComponent<StreamingZone>();
            try
            {
                zone.m_sceneSet = set;
                zone.m_size = Vector3.one * 10f;
                zone.m_loadDistance = 5f;
                zone.m_unloadDistance = 10f;

                EditorStreaming.Step(new Vector3(8f, 0f, 0f));
                Assert.IsTrue(UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path).isLoaded, "Near the zone, its set opens.");

                EditorStreaming.Step(new Vector3(100f, 0f, 0f));
                Assert.IsFalse(UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path).isLoaded, "Far away, the scene editor streaming opened closes.");
            }
            finally
            {
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(set);
            }
        }

        [Test]
        public void Catalog_ListsEverySet()
        {
            var settings = ScriptableObject.CreateInstance<StackrProjectSettings>();
            AssetDatabase.CreateAsset(settings, Folder + "/StackrProjectSettings.asset");
            var set = ScriptableObject.CreateInstance<SceneSet>();
            AssetDatabase.CreateAsset(set, Folder + "/SO_Cataloged.asset");

            StackrSettingsProvider.RefreshCatalog(settings);

            CollectionAssert.Contains(settings.m_catalog, set);
        }

        [Test]
        public void FindAll_FindsSetAssets()
        {
            var set = ScriptableObject.CreateInstance<SceneSet>();
            AssetDatabase.CreateAsset(set, Folder + "/SO_Findable.asset");

            Assert.IsTrue(SceneSetTools.FindAll().Contains(set));
        }

        [Test]
        public void OneSetPerScene_MakesASetForEachScene()
        {
            var first = CreateScene("SC_First");
            var second = CreateScene("SC_Second");

            var sets = WorkflowMenus.CreateSetPerScene(new[] { second, first });

            Assert.AreEqual(2, sets.Count);
            Assert.AreEqual(Folder + "/SO_First.asset", AssetDatabase.GetAssetPath(sets[0]));
            Assert.AreEqual(first, sets[0].m_scenes[0].Path);
            Assert.AreEqual(second, sets[1].m_scenes[0].Path);
        }

        [Test]
        public void BuildCheck_UsesTheScenesTheBuildWasGiven()
        {
            var path = CreateScene("Scripted");
            var set = ScriptableObject.CreateInstance<SceneSet>();
            set.m_scenes = new[] { new SceneReference(path, AssetDatabase.AssetPathToGUID(path)) };
            AssetDatabase.CreateAsset(set, Folder + "/SO_Scripted.asset");
            EditorBuildSettings.scenes = new EditorBuildSettingsScene[0];

            try
            {
                Nekuzaky.Stackr.Editor.StackrBuildCheck.CapturedScenes = new[] { path };
                CollectionAssert.IsEmpty(SceneSetTools.MissingFrom(set, Nekuzaky.Stackr.Editor.StackrBuildCheck.BuildScenes()), "A build script or a Build Profile gave the scene: no warning.");

                Nekuzaky.Stackr.Editor.StackrBuildCheck.CapturedScenes = null;
                CollectionAssert.AreEqual(new[] { path }, SceneSetTools.MissingFrom(set, Nekuzaky.Stackr.Editor.StackrBuildCheck.BuildScenes()), "Without a given list, the Build Settings decide.");
            }
            finally
            {
                Nekuzaky.Stackr.Editor.StackrBuildCheck.CapturedScenes = null;
            }
        }

        #endregion


        #region Tools and Utilities

        private static string CreateScene(string name)
        {
            var path = $"{Folder}/{name}.unity";
            WriteScene(path, name + " Root");
            return path;
        }

        internal static void WriteScene(string path, string rootName)
        {
            var lines = new[]
            {
                "%YAML 1.1",
                "%TAG !u! tag:unity3d.com,2011:",
                "--- !u!1 &100",
                "GameObject:",
                "  m_ObjectHideFlags: 0",
                "  serializedVersion: 6",
                "  m_Component:",
                "  - component: {fileID: 200}",
                "  m_Layer: 0",
                "  m_Name: " + rootName,
                "  m_TagString: Untagged",
                "  m_Icon: {fileID: 0}",
                "  m_NavMeshLayer: 0",
                "  m_StaticEditorFlags: 0",
                "  m_IsActive: 1",
                "--- !u!4 &200",
                "Transform:",
                "  m_ObjectHideFlags: 0",
                "  serializedVersion: 2",
                "  m_GameObject: {fileID: 100}",
                "  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}",
                "  m_LocalPosition: {x: 0, y: 0, z: 0}",
                "  m_LocalScale: {x: 1, y: 1, z: 1}",
                "  m_ConstrainProportionsScale: 0",
                "  m_Children: []",
                "  m_Father: {fileID: 0}",
                "  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}",
                "--- !u!1660057539 &9223372036854775807",
                "SceneRoots:",
                "  m_ObjectHideFlags: 0",
                "  m_Roots:",
                "  - {fileID: 200}",
            };
            System.IO.File.WriteAllText(path, string.Join("\n", lines) + "\n");
            UnityEditor.AssetDatabase.ImportAsset(path, UnityEditor.ImportAssetOptions.ForceSynchronousImport);
        }

        #endregion
    }
}
