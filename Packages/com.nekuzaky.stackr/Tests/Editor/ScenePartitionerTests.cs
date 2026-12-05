using System.Collections;
using System.Linq;
using Nekuzaky.Stackr.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Nekuzaky.Stackr.Tests
{
    public sealed class ScenePartitionerTests
    {
        #region Private and Protected

        private const string Folder = "Assets/StackrPartitionTests";
        private const string Source = Folder + "/World.unity";

        private EditorBuildSettingsScene[] _buildScenes;

        #endregion


        #region Unity API

        [SetUp]
        public void CreateWorld()
        {
            if (Application.isPlaying) return;
            _buildScenes = EditorBuildSettings.scenes;
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "StackrPartitionTests");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var group = new GameObject("Environment");
            Box("Near", new Vector3(10f, 0f, 10f), group.transform);
            Box("Far", new Vector3(210f, 0f, 10f), group.transform);
            new GameObject("Manager");
            new GameObject("Eye").AddComponent<Camera>();
            Box("Ground", Vector3.zero, null).transform.localScale = new Vector3(1000f, 1f, 1000f);
            EditorSceneManager.SaveScene(scene, Source);
        }

        [TearDown]
        public void CleanUp()
        {
            if (Application.isPlaying) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorBuildSettings.scenes = _buildScenes;
            AssetDatabase.DeleteAsset(Folder);
        }

        #endregion


        #region Main API

        [Test]
        public void Plan_PutsObjectsInCellsAndKeepsTheRestInTheCore()
        {
            var plan = ScenePartitioner.Plan(SceneManager.GetSceneByPath(Source), Options());

            CollectionAssert.AreEqual(new[] { "0_0", "2_0" }, plan.m_cells.Select(cell => cell.Label));
            CollectionAssert.AreEquivalent(new[] { "Manager", "Eye", "Ground" }, plan.m_core.Select(item => item.target.name));
            CollectionAssert.IsEmpty(plan.m_brokenReferences);
        }

        [Test]
        public void Split_CreatesScenesSetsAndZones_AndLeavesTheSourceAlone()
        {
            var before = System.IO.File.ReadAllText(Source);

            var result = ScenePartitioner.Split(Source, Options());

            Assert.IsTrue(result.Succeeded, result.m_error);
            Assert.AreEqual(before, System.IO.File.ReadAllText(Source));
            Assert.AreEqual(2, result.m_cellPaths.Count);
            Assert.IsTrue(result.m_coreSet.m_persistent);
            var core = SceneManager.GetSceneByPath(result.m_corePath);
            var zones = core.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<StreamingZone>()).ToList();
            CollectionAssert.AreEqual(result.m_sets, zones.Select(zone => zone.m_sceneSet));
            Assert.IsFalse(core.GetRootGameObjects().Any(root => root.name == "Environment"), "The emptied group is gone from the core.");

            var cell = EditorSceneManager.OpenScene(result.m_cellPaths[1], OpenSceneMode.Additive);
            var environment = cell.GetRootGameObjects().Single();
            Assert.AreEqual("Environment", environment.name);
            Assert.AreEqual(new Vector3(210f, 0f, 10f), environment.transform.Find("Far").position);
        }

        [UnityTest]
        public IEnumerator Split_StreamsTheCellAroundTheSourceInPlayMode()
        {
            var enabled = EditorSettings.enterPlayModeOptionsEnabled;
            var previous = EditorSettings.enterPlayModeOptions;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;

            var result = ScenePartitioner.Split(Source, Options());
            Assert.IsTrue(result.Succeeded, result.m_error);
            var core = SceneManager.GetSceneByPath(result.m_corePath);
            var player = new GameObject("Source");
            player.transform.position = new Vector3(210f, 0f, 10f);
            player.AddComponent<StreamingSource>();
            EditorSceneManager.SaveScene(core);

            yield return new EnterPlayMode();
            for (var frame = 0; frame < 600 && !SceneManager.GetSceneByPath(result.m_cellPaths[1]).isLoaded; frame++) yield return null;
            var near = SceneManager.GetSceneByPath(result.m_cellPaths[1]).isLoaded;
            var far = SceneManager.GetSceneByPath(result.m_cellPaths[0]).isLoaded;
            yield return new ExitPlayMode();

            EditorSettings.enterPlayModeOptions = previous;
            EditorSettings.enterPlayModeOptionsEnabled = enabled;
            Assert.IsTrue(near, "The cell around the source streams in.");
            Assert.IsFalse(far, "The distant cell stays out.");
        }

        [Test]
        public void Split_RefusesToBreakAReference()
        {
            var scene = SceneManager.GetSceneByPath(Source);
            var roots = scene.GetRootGameObjects();
            var near = roots.Single(root => root.name == "Environment").transform.Find("Near");
            var joint = roots.Single(root => root.name == "Ground").AddComponent<FixedJoint>();
            joint.connectedBody = near.gameObject.AddComponent<Rigidbody>();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            var result = ScenePartitioner.Split(Source, Options());

            Assert.IsFalse(result.Succeeded);
            Assert.AreEqual(1, result.m_plan.m_brokenReferences.Count);
            Assert.IsFalse(AssetDatabase.IsValidFolder(Folder + "/Cells"), "Nothing is written when it refuses.");
        }

        [Test]
        public void Split_KeepsTheObjectsYouChoose()
        {
            var options = Options();
            options.m_keep.Add(SceneManager.GetSceneByPath(Source).GetRootGameObjects().Single(root => root.name == "Environment").transform.Find("Near").gameObject);

            var result = ScenePartitioner.Split(Source, options);

            Assert.IsTrue(result.Succeeded, result.m_error);
            Assert.AreEqual(1, result.m_cellPaths.Count);
        }

        #endregion


        #region Tools and Utilities

        private static PartitionOptions Options() => new() { m_cellSize = 100f, m_outputFolder = Folder + "/Cells" };

        private static GameObject Box(string name, Vector3 position, Transform parent)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent);
            box.transform.position = position;
            return box;
        }

        #endregion
    }
}
