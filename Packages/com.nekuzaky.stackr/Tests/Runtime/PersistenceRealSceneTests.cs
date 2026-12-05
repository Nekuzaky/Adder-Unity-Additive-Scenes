using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Nekuzaky.Stackr.PlayTests
{
    [PrebuildSetup(typeof(PersistenceSceneSetup))]
    [PostBuildCleanup(typeof(PersistenceSceneSetup))]
    public sealed class PersistenceRealSceneTests
    {
        #region Private and Protected

        private readonly List<SceneSet> _sets = new();

        #endregion


        #region Unity API

        [SetUp]
        public void ResetWorld() => WorldPersistence.Reset();

        [UnityTearDown]
        public IEnumerator UnloadEverything()
        {
            yield return Stackr.UnloadAll(includePersistent: true);
            foreach (var set in _sets) Object.Destroy(set);
            _sets.Clear();
            WorldPersistence.Reset();
        }

        #endregion


        #region Main API

        [UnityTest]
        public IEnumerator Reload_KeepsTheDoorOpenTheCoinTakenAndTheEnemyDead()
        {
            var room = Set("Room", PersistenceSceneSetup.Room);
            yield return Stackr.Load(room);

            Find("Door").transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            Find("Door").transform.localPosition = new Vector3(1f, 0f, 2f);
            Find("Coin").SetActive(false);
            Find("Secret").SetActive(true);
            Object.Destroy(Find("Enemy"));
            yield return null;

            yield return Stackr.Unload(room);
            Assert.IsFalse(SceneManager.GetSceneByPath(PersistenceSceneSetup.Room).isLoaded);
            Assert.IsTrue(Stackr.WorldState.IsDestroyed(PersistenceSceneSetup.EnemyId));
            Assert.IsFalse(Stackr.WorldState.IsDestroyed(PersistenceSceneSetup.GuardId), "Objects destroyed by the unload are not killed.");

            yield return Stackr.Load(room);
            yield return null;

            Assert.That(Quaternion.Angle(Quaternion.Euler(0f, 90f, 0f), Find("Door").transform.localRotation), Is.LessThan(0.01f));
            Assert.AreEqual(new Vector3(1f, 0f, 2f), Find("Door").transform.localPosition);
            Assert.IsFalse(Find("Coin").activeSelf, "The picked-up coin stays hidden.");
            Assert.IsTrue(Find("Secret").activeSelf, "An object inactive in the scene and activated during play comes back active.");
            Assert.IsNull(Find("Enemy"), "The killed enemy stays dead.");
            Assert.IsNotNull(Find("Guard"));
            Assert.IsTrue(Find("Guard").activeSelf);
        }

        [UnityTest]
        public IEnumerator Reload_ThroughAStreamingZone_KeepsTheState()
        {
            Stackr.Settings.m_zonesPerFrame = 16;
            var zoneHost = new GameObject("Zone");
            var zone = zoneHost.AddComponent<StreamingZone>();
            zone.m_sceneSet = Set("Room Chunk", PersistenceSceneSetup.Room);
            zone.m_size = Vector3.one * 10f;
            zone.m_loadDistance = 5f;
            zone.m_unloadDistance = 10f;
            zone.m_minimumLoadedTime = 0f;
            var player = new GameObject("Player");
            player.AddComponent<StreamingSource>();

            yield return WaitFor(() => SceneManager.GetSceneByPath(PersistenceSceneSetup.Room).isLoaded && Find("Enemy") != null);
            Object.Destroy(Find("Enemy"));
            Find("Coin").SetActive(false);
            yield return null;

            player.transform.position = new Vector3(100f, 0f, 0f);
            yield return WaitFor(() => !SceneManager.GetSceneByPath(PersistenceSceneSetup.Room).isLoaded);
            player.transform.position = Vector3.zero;
            yield return WaitFor(() => SceneManager.GetSceneByPath(PersistenceSceneSetup.Room).isLoaded && Find("Guard") != null);
            yield return null;

            Assert.IsNull(Find("Enemy"));
            Assert.IsFalse(Find("Coin").activeSelf);

            Object.Destroy(zoneHost);
            Object.Destroy(player);
        }

        [UnityTest]
        public IEnumerator SaveFile_RoundTripsTheWorldState()
        {
            var room = Set("Room", PersistenceSceneSetup.Room);
            yield return Stackr.Load(room);
            Object.Destroy(Find("Enemy"));
            Find("Coin").SetActive(false);
            yield return null;
            var save = Stackr.CaptureWorldState();

            yield return Stackr.Unload(room);
            Stackr.WorldState.Clear();
            yield return Stackr.Load(room);
            yield return null;
            Assert.IsNotNull(Find("Enemy"), "A cleared world state brings everything back.");
            Assert.IsTrue(Find("Coin").activeSelf);

            Stackr.RestoreWorldState(save);
            yield return null;
            Assert.IsNull(Find("Enemy"), "Restoring applies to the loaded scenes at once.");
            Assert.IsFalse(Find("Coin").activeSelf);

            yield return Stackr.Unload(room);
            yield return Stackr.Load(room);
            yield return null;
            Assert.IsNull(Find("Enemy"));
            Assert.IsFalse(Find("Coin").activeSelf);
        }

        [UnityTest]
        public IEnumerator Forget_BringsTheObjectBack()
        {
            var room = Set("Room", PersistenceSceneSetup.Room);
            yield return Stackr.Load(room);
            Object.Destroy(Find("Enemy"));
            yield return null;
            yield return Stackr.Unload(room);

            Stackr.WorldState.Forget(PersistenceSceneSetup.EnemyId);
            yield return Stackr.Load(room);
            yield return null;

            Assert.IsNotNull(Find("Enemy"));
        }

        #endregion


        #region Tools and Utilities

        private SceneSet Set(string name, params string[] paths)
        {
            var set = SceneSet.Create(name, paths);
            _sets.Add(set);
            return set;
        }

        private static GameObject Find(string name)
        {
            var scene = SceneManager.GetSceneByPath(PersistenceSceneSetup.Room);
            if (!scene.IsValid() || !scene.isLoaded) return null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root != null && root.name == name) return root;
            }
            return null;
        }

        private static IEnumerator WaitFor(System.Func<bool> condition)
        {
            for (var frame = 0; frame < 600 && !condition(); frame++) yield return null;
            Assert.IsTrue(condition(), "Timed out after 600 frames.");
        }

        #endregion
    }

    public sealed class PersistenceSceneSetup : IPrebuildSetup, IPostBuildCleanup
    {
        #region Public

        public const string Folder = "Assets/StackrPersistenceTests";
        public const string Room = Folder + "/Room.unity";

        public const string DoorId = "persistence-door";
        public const string CoinId = "persistence-coin";
        public const string EnemyId = "persistence-enemy";
        public const string GuardId = "persistence-guard";
        public const string SecretId = "persistence-secret";

        #endregion


        #region Main API

        public void Setup()
        {
#if UNITY_EDITOR
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "StackrPersistenceTests");
            WriteScene(Room, new[]
            {
                ("Door", DoorId, true, true),
                ("Coin", CoinId, true, false),
                ("Enemy", EnemyId, true, false),
                ("Guard", GuardId, true, false),
                ("Secret", SecretId, false, false),
            });
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(scene => scene.path == Room)) scenes.Add(new EditorBuildSettingsScene(Room, enabled: true));
            EditorBuildSettings.scenes = scenes.ToArray();
#endif
        }

        public void Cleanup()
        {
#if UNITY_EDITOR
            AssetDatabase.DeleteAsset(Folder);
            EditorBuildSettings.scenes = System.Array.FindAll(EditorBuildSettings.scenes, scene => !scene.path.StartsWith(Folder));
#endif
        }

        #endregion


        #region Tools and Utilities

#if UNITY_EDITOR
        private static void WriteScene(string path, (string name, string id, bool active, bool saveTransform)[] objects)
        {
            var objectIdScript = AssetDatabase.AssetPathToGUID("Packages/com.nekuzaky.stackr/Runtime/src/References/SceneObjectId.cs");
            var persistentScript = AssetDatabase.AssetPathToGUID("Packages/com.nekuzaky.stackr/Runtime/src/Persistence/PersistentObject.cs");
            var lines = new List<string> { "%YAML 1.1", "%TAG !u! tag:unity3d.com,2011:" };
            var roots = new List<string>();
            for (var i = 0; i < objects.Length; i++)
            {
                var (name, id, active, saveTransform) = objects[i];
                var gameObject = 1000 + i * 10;
                var transform = gameObject + 1;
                var identity = gameObject + 2;
                var persistent = gameObject + 3;
                roots.Add("  - {fileID: " + transform + "}");
                lines.AddRange(new[]
                {
                    "--- !u!1 &" + gameObject,
                    "GameObject:",
                    "  m_ObjectHideFlags: 0",
                    "  serializedVersion: 6",
                    "  m_Component:",
                    "  - component: {fileID: " + transform + "}",
                    "  - component: {fileID: " + identity + "}",
                    "  - component: {fileID: " + persistent + "}",
                    "  m_Layer: 0",
                    "  m_Name: " + name,
                    "  m_TagString: Untagged",
                    "  m_Icon: {fileID: 0}",
                    "  m_NavMeshLayer: 0",
                    "  m_StaticEditorFlags: 0",
                    "  m_IsActive: " + (active ? 1 : 0),
                    "--- !u!4 &" + transform,
                    "Transform:",
                    "  m_ObjectHideFlags: 0",
                    "  serializedVersion: 2",
                    "  m_GameObject: {fileID: " + gameObject + "}",
                    "  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}",
                    "  m_LocalPosition: {x: 0, y: 0, z: 0}",
                    "  m_LocalScale: {x: 1, y: 1, z: 1}",
                    "  m_ConstrainProportionsScale: 0",
                    "  m_Children: []",
                    "  m_Father: {fileID: 0}",
                    "  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}",
                });
                lines.AddRange(Behaviour(identity, gameObject, objectIdScript, "  _id: " + id));
                lines.AddRange(Behaviour(persistent, gameObject, persistentScript,
                    "  m_saveActive: 1",
                    "  m_saveTransform: " + (saveTransform ? 1 : 0),
                    "  m_rememberDestroyed: 1",
                    "  m_saveComponents: 1"));
            }
            lines.AddRange(new[] { "--- !u!1660057539 &9223372036854775807", "SceneRoots:", "  m_ObjectHideFlags: 0", "  m_Roots:" });
            lines.AddRange(roots);
            System.IO.File.WriteAllText(path, string.Join("\n", lines) + "\n");
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }

        private static IEnumerable<string> Behaviour(int fileId, int gameObject, string script, params string[] fields)
        {
            yield return "--- !u!114 &" + fileId;
            yield return "MonoBehaviour:";
            yield return "  m_ObjectHideFlags: 0";
            yield return "  m_CorrespondingSourceObject: {fileID: 0}";
            yield return "  m_PrefabInstance: {fileID: 0}";
            yield return "  m_PrefabAsset: {fileID: 0}";
            yield return "  m_GameObject: {fileID: " + gameObject + "}";
            yield return "  m_Enabled: 1";
            yield return "  m_EditorHideFlags: 0";
            yield return "  m_Script: {fileID: 11500000, guid: " + script + ", type: 3}";
            yield return "  m_Name: ";
            yield return "  m_EditorClassIdentifier: ";
            foreach (var field in fields) yield return field;
        }
#endif

        #endregion
    }
}
