using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Nekuzaky.Adder.PlayTests
{
    /// <summary>
    /// Loads real scenes through SceneManager in Play Mode. The scenes are created before the run and are not
    /// in the build list: the editor loader must handle them.
    /// </summary>
    [PrebuildSetup(typeof(RealSceneSetup))]
    [PostBuildCleanup(typeof(RealSceneSetup))]
    public sealed class RealSceneTests
    {
        #region Private and Protected

        private readonly System.Collections.Generic.List<SceneSet> _sets = new();

        #endregion


        #region Unity API

        [UnityTearDown]
        public IEnumerator UnloadEverything()
        {
            yield return Adder.UnloadAll(includePersistent: true);
            foreach (var set in _sets) Object.Destroy(set);
            _sets.Clear();
        }

        #endregion


        #region Main API

        [UnityTest]
        public IEnumerator Load_LoadsRealScenesAdditivelyAndActivatesOne()
        {
            var level = Set("Level", RealSceneSetup.Geometry, RealSceneSetup.Lighting);
            level.m_activeScene = 1;

            var operation = Adder.Load(level);
            yield return operation;

            Assert.IsFalse(operation.HasFailed);
            Assert.IsTrue(SceneManager.GetSceneByPath(RealSceneSetup.Geometry).isLoaded);
            Assert.IsTrue(SceneManager.GetSceneByPath(RealSceneSetup.Lighting).isLoaded);
            Assert.AreEqual(RealSceneSetup.Lighting, SceneManager.GetActiveScene().path);
            Assert.IsNotNull(GameObject.Find("Geometry Root"), "The scene's objects exist once the operation is done.");
        }

        [UnityTest]
        public IEnumerator Switch_KeepsTheSharedSceneObjectsAlive()
        {
            var forest = Set("Forest", RealSceneSetup.Geometry, RealSceneSetup.Lighting);
            var cave = Set("Cave", RealSceneSetup.Geometry, RealSceneSetup.Gameplay);
            yield return Adder.Load(forest);
            var shared = GameObject.Find("Geometry Root");
            shared.name = "Geometry Root (kept)";

            yield return Adder.Switch(forest, cave);

            Assert.IsTrue(shared != null, "The scene in both sets was not reloaded.");
            Assert.IsFalse(SceneManager.GetSceneByPath(RealSceneSetup.Lighting).isLoaded);
            Assert.IsTrue(SceneManager.GetSceneByPath(RealSceneSetup.Gameplay).isLoaded);
        }

        [UnityTest]
        public IEnumerator Unload_RemovesTheScenes()
        {
            var level = Set("Level", RealSceneSetup.Gameplay);
            yield return Adder.Load(level);

            yield return Adder.Unload(level);

            Assert.IsFalse(SceneManager.GetSceneByPath(RealSceneSetup.Gameplay).isLoaded);
            Assert.IsFalse(Adder.IsLoaded(level));
            yield return WaitFor(() => !Adder.IsBusy); // Unused assets are released after the request completes.
        }

        [UnityTest]
        public IEnumerator StreamingZone_LoadsAndUnloadsAroundTheSource()
        {
            Adder.Settings.m_zonesPerFrame = 16;
            var zoneHost = new GameObject("Zone");
            var zone = zoneHost.AddComponent<StreamingZone>();
            zone.m_sceneSet = Set("Chunk", RealSceneSetup.Gameplay);
            zone.m_size = Vector3.one * 10f;
            zone.m_loadDistance = 5f;
            zone.m_unloadDistance = 10f;
            zone.m_minimumLoadedTime = 0f;
            var player = new GameObject("Player");
            player.transform.position = new Vector3(8f, 0f, 0f);
            player.AddComponent<StreamingSource>();

            yield return WaitFor(() => SceneManager.GetSceneByPath(RealSceneSetup.Gameplay).isLoaded);
            Assert.IsTrue(zone.IsInRange);

            player.transform.position = new Vector3(100f, 0f, 0f);
            yield return WaitFor(() => !SceneManager.GetSceneByPath(RealSceneSetup.Gameplay).isLoaded);
            Assert.IsFalse(zone.IsInRange);

            Object.Destroy(zoneHost);
            Object.Destroy(player);
        }

        [UnityTest]
        public IEnumerator MissingScene_FailsWithoutBlocking()
        {
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Could not load"));
            var level = Set("Broken", "Assets/Does/Not/Exist.unity", RealSceneSetup.Geometry);

            var operation = Adder.Load(level);
            yield return operation;

            Assert.IsTrue(operation.HasFailed);
            Assert.IsTrue(SceneManager.GetSceneByPath(RealSceneSetup.Geometry).isLoaded);
        }

        #endregion


        #region Tools and Utilities

        private SceneSet Set(string name, params string[] paths)
        {
            var set = SceneSet.Create(name, paths);
            _sets.Add(set);
            return set;
        }

        private static IEnumerator WaitFor(System.Func<bool> condition)
        {
            for (var frame = 0; frame < 600 && !condition(); frame++) yield return null;
            Assert.IsTrue(condition(), "Timed out after 600 frames.");
        }

        #endregion
    }

    /// <summary>Creates three small scenes before the Play Mode run and deletes them after.</summary>
    public sealed class RealSceneSetup : IPrebuildSetup, IPostBuildCleanup
    {
        #region Public

        public const string Folder = "Assets/AdderPlayTests";
        public const string Geometry = Folder + "/Geometry.unity";
        public const string Lighting = Folder + "/Lighting.unity";
        public const string Gameplay = Folder + "/Gameplay.unity";

        /// <summary>The Scene Object Id of "Geometry Root", for cross-scene reference tests.</summary>
        public const string GeometryRootId = "geometry-root-id";

        #endregion


        #region Main API

        public void Setup()
        {
#if UNITY_EDITOR
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "AdderPlayTests");
            WriteScene(Geometry, "Geometry Root", GeometryRootId);
            CreateScene(Lighting, "Lighting Root");
            CreateScene(Gameplay, "Gameplay Root");
            // In the build list, so SceneManager loads them (the editor-only loader cannot preload).
            var scenes = new System.Collections.Generic.List<UnityEditor.EditorBuildSettingsScene>(UnityEditor.EditorBuildSettings.scenes);
            foreach (var path in new[] { Geometry, Lighting, Gameplay })
            {
                if (!scenes.Exists(scene => scene.path == path)) scenes.Add(new UnityEditor.EditorBuildSettingsScene(path, enabled: true));
            }
            UnityEditor.EditorBuildSettings.scenes = scenes.ToArray();
#endif
        }

        public void Cleanup()
        {
#if UNITY_EDITOR
            AssetDatabase.DeleteAsset(Folder);
            UnityEditor.EditorBuildSettings.scenes = System.Array.FindAll(UnityEditor.EditorBuildSettings.scenes, scene => !scene.path.StartsWith(Folder));
#endif
        }

        #endregion


        #region Tools and Utilities

#if UNITY_EDITOR
        private static void CreateScene(string path, string rootName) => WriteScene(path, rootName);

        /// <summary>Writes a scene file with one root object, without touching the scenes open in the editor.</summary>
        internal static void WriteScene(string path, string rootName, string objectId = null)
        {
            var lines = new System.Collections.Generic.List<string>
            {
                "%YAML 1.1",
                "%TAG !u! tag:unity3d.com,2011:",
                "--- !u!1 &100",
                "GameObject:",
                "  m_ObjectHideFlags: 0",
                "  serializedVersion: 6",
                "  m_Component:",
                "  - component: {fileID: 200}",
                objectId != null ? "  - component: {fileID: 300}" : null,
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
            if (objectId != null)
            {
                var script = UnityEditor.AssetDatabase.AssetPathToGUID("Packages/com.nekuzaky.adder/Runtime/src/References/SceneObjectId.cs");
                lines.AddRange(new[]
                {
                    "--- !u!114 &300",
                    "MonoBehaviour:",
                    "  m_ObjectHideFlags: 0",
                    "  m_CorrespondingSourceObject: {fileID: 0}",
                    "  m_PrefabInstance: {fileID: 0}",
                    "  m_PrefabAsset: {fileID: 0}",
                    "  m_GameObject: {fileID: 100}",
                    "  m_Enabled: 1",
                    "  m_EditorHideFlags: 0",
                    "  m_Script: {fileID: 11500000, guid: " + script + ", type: 3}",
                    "  m_Name: ",
                    "  m_EditorClassIdentifier: ",
                    "  _id: " + objectId,
                });
            }
            lines.RemoveAll(line => line == null);
            System.IO.File.WriteAllText(path, string.Join("\n", lines) + "\n");
            UnityEditor.AssetDatabase.ImportAsset(path, UnityEditor.ImportAssetOptions.ForceSynchronousImport);
        }
#endif

        #endregion
    }
}
