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
    public sealed class EditorFixTests
    {
        #region Private and Protected

        private const string Folder = "Assets/StackrEditorFixTests";
        private readonly List<Object> _created = new();

        #endregion


        #region Unity API

        [SetUp]
        public void CreateFolder()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "StackrEditorFixTests");
        }

        [TearDown]
        public void CleanUp()
        {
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
        public void IncludeOnlySet_IsNotEmpty_AndReportsTheIncludedScenes()
        {
            var path = CreateScene("Terrain");
            var terrain = Set("Terrain", path);
            var level = Including("Level", terrain);

            CollectionAssert.IsEmpty(SceneSetTools.Validate(level));
            CollectionAssert.AreEqual(new[] { path }, SceneSetTools.MissingFromBuild(level));
            var users = SceneSetTools.UsageMap(new[] { terrain, level })[path];
            CollectionAssert.AreEquivalent(new[] { terrain, level }, users);
            CollectionAssert.AreEqual(new[] { level }, SceneSetTools.Independent(users));
        }

        [Test]
        public void IncludeOnlySet_OpensAndCloses()
        {
            var path = CreateScene("Terrain");
            var terrain = Set("Terrain", path);
            var level = Including("Level", terrain);

            SceneSetTools.OpenScenes(level, additive: true);
            Assert.IsTrue(SceneSetTools.IsOpen(level));

            SceneSetTools.CloseScenes(SceneSetTools.ScenesToClose(level, new[] { terrain, level }));
            Assert.IsFalse(SceneSetTools.IsOpen(path));
        }

        [Test]
        public void Close_KeepsTheScenesAnotherOpenSetNeeds()
        {
            var corePath = CreateScene("Core");
            var firstPath = CreateScene("First");
            var secondPath = CreateScene("Second");
            var core = Set("Core", corePath);
            var first = Including("First", core, firstPath);
            var second = Including("Second", core, secondPath);
            var all = new[] { core, first, second };
            SceneSetTools.OpenScenes(first, additive: true);
            SceneSetTools.OpenScenes(second, additive: true);

            SceneSetTools.CloseScenes(SceneSetTools.ScenesToClose(first, all));

            Assert.IsFalse(SceneSetTools.IsOpen(firstPath));
            Assert.IsTrue(SceneSetTools.IsOpen(second));
            CollectionAssert.AreEquivalent(new[] { corePath, secondPath }, SceneSetTools.ScenesToClose(second, all).Select(scene => scene.path));
        }

        [Test]
        public void PartlyOpenSet_CanBeClosed()
        {
            var firstPath = CreateScene("First");
            var set = Set("Level", firstPath, CreateScene("Second"));
            EditorSceneManager.OpenScene(firstPath, OpenSceneMode.Additive);
            SceneSetCache.InvalidateStates();

            Assert.AreEqual(SetOpenState.Partial, SceneSetTools.OpenState(set));
            Assert.IsFalse(SceneSetTools.IsOpen(set));
            Assert.IsTrue(SceneSetCache.CanClose(set));
            Assert.AreEqual(1, SceneSetTools.ScenesToClose(set, new[] { set }).Count);
        }

        [Test]
        public void ActiveScene_FollowsReordering()
        {
            var set = Set("Level", "Assets/A.unity", "Assets/B.unity", "Assets/C.unity");
            set.m_activeScene = 2;
            var serialized = new SerializedObject(set);
            var panel = new SceneSetPanel(serialized, withActions: false);

            serialized.FindProperty("m_scenes").MoveArrayElement(2, 0);
            serialized.ApplyModifiedProperties();
            panel.Refresh(force: false);

            Assert.AreEqual(0, set.m_activeScene);
        }

        [Test]
        public void ActiveScene_FollowsRemovals()
        {
            var set = Set("Level", "Assets/A.unity", "Assets/B.unity", "Assets/C.unity");
            set.m_activeScene = 2;
            var serialized = new SerializedObject(set);
            var panel = new SceneSetPanel(serialized, withActions: false);

            serialized.FindProperty("m_scenes").DeleteArrayElementAtIndex(0);
            serialized.ApplyModifiedProperties();
            panel.Refresh(force: false);
            Assert.AreEqual(1, set.m_activeScene);

            serialized.Update();
            serialized.FindProperty("m_scenes").DeleteArrayElementAtIndex(1);
            serialized.ApplyModifiedProperties();
            panel.Refresh(force: false);
            Assert.AreEqual(-1, set.m_activeScene);
        }

        [Test]
        public void ActiveScene_StaysOnASlotWhoseSceneIsReplaced()
        {
            Assert.AreEqual(1, SceneSetPanel.RemapActiveScene(new[] { "a", "b" }, 1, new[] { "a", "c" }, 1));
            Assert.AreEqual(1, SceneSetPanel.RemapActiveScene(new[] { "a", "b" }, 1, new[] { "a", "b", "b" }, 1));
            Assert.AreEqual(-1, SceneSetPanel.RemapActiveScene(new[] { "a", "b" }, -1, new[] { "b", "a" }, -1));
        }

        [Test]
        public void Fit_OnARotatedZone_ContainsTheRenderers()
        {
            var path = CreateScene("Chunk");
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SceneManager.MoveGameObjectToScene(cube, scene);
            cube.transform.position = new Vector3(10f, 0f, 0f);
            var zone = Track(new GameObject("Zone")).AddComponent<StreamingZone>();
            zone.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            zone.m_sceneSet = Set("Chunk", path);

            Assert.IsTrue(StreamingZoneEditor.Fit(zone));

            var center = zone.transform.InverseTransformPoint(cube.transform.position);
            Assert.AreEqual(0f, Vector3.Distance(center, zone.m_center), 0.001f);
            Assert.AreEqual(Mathf.Sqrt(2f), zone.m_size.x, 0.001f);
            Assert.AreEqual(1f, zone.m_size.y, 0.001f);
            Assert.AreEqual(Mathf.Sqrt(2f), zone.m_size.z, 0.001f);
        }

        [Test]
        public void CrossSceneDrawer_FindsAnInactiveTarget()
        {
            var host = Track(new GameObject("Hidden"));
            var id = host.AddComponent<SceneObjectId>().Id;
            host.SetActive(false);

            Assert.IsNull(SceneObjects.Find(id));
            Assert.AreSame(host, CrossSceneReferenceDrawer.FindTarget(id, host.scene.path));
        }

        [Test]
        public void EditorStreaming_RemembersTheScenesItOpened()
        {
            var path = CreateScene("Chunk");
            var zone = Track(new GameObject("Zone")).AddComponent<StreamingZone>();
            zone.m_sceneSet = Set("Chunk", path);
            zone.m_size = Vector3.one * 10f;
            zone.m_loadDistance = 5f;
            zone.m_unloadDistance = 10f;

            EditorStreaming.Step(new Vector3(8f, 0f, 0f));
            StringAssert.Contains(path, SessionState.GetString(EditorStreaming.OpenedKey, string.Empty));

            EditorStreaming.Restore();
            CollectionAssert.Contains(EditorStreaming.Opened, path);

            EditorStreaming.Step(new Vector3(100f, 0f, 0f));
            Assert.IsFalse(SceneSetTools.IsOpen(path));
            CollectionAssert.DoesNotContain(EditorStreaming.Opened, path);
        }

        [Test]
        public void AddTrigger_AppliesToEveryLoaderThatNeedsOne()
        {
            var first = Track(new GameObject("First")).AddComponent<SceneSetLoader>();
            var second = Track(new GameObject("Second")).AddComponent<SceneSetLoader>();
            first.m_timing = second.m_timing = SceneSetLoader.Timing.OnTriggerEnter;

            SceneSetLoaderEditor.AddTriggers(new[] { first, second });
            SceneSetLoaderEditor.AddTriggers(new[] { first, second });

            Assert.AreEqual(1, first.GetComponents<BoxCollider>().Length);
            Assert.IsTrue(second.GetComponent<BoxCollider>().isTrigger);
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

        private SceneSet Including(string name, SceneSet include, params string[] scenes)
        {
            var set = Set(name, scenes);
            set.m_includes = new[] { include };
            return set;
        }

        private GameObject Track(GameObject gameObject)
        {
            _created.Add(gameObject);
            return gameObject;
        }

        #endregion
    }
}
