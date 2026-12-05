using System.Linq;
using Nekuzaky.Stackr.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Stackr.Tests
{
    public sealed class ProxyBuilderTests
    {
        #region Private and Protected

        private const string Folder = "Assets/StackrProxyTests";

        private EditorBuildSettingsScene[] _buildScenes;

        #endregion


        #region Unity API

        [SetUp]
        public void CreateFolder()
        {
            _buildScenes = EditorBuildSettings.scenes;
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "StackrProxyTests");
        }

        [TearDown]
        public void CleanUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorBuildSettings.scenes = _buildScenes;
            AssetDatabase.DeleteAsset(Folder);
        }

        #endregion


        #region Main API

        [Test]
        public void Build_MergesBigMeshesByMaterial_AndAssignsTheZone()
        {
            var set = CreateChunk();
            var host = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var zone = new GameObject("Zone").AddComponent<StreamingZone>();
            zone.m_sceneSet = set;
            EditorSceneManager.SaveScene(host, Folder + "/Host.unity");

            var result = ProxyBuilder.Build(set, new ProxyOptions { m_minimumSize = 2f, m_simplifyCell = 0f });

            Assert.IsTrue(result.Succeeded, result.m_error);
            Assert.AreEqual(2, result.m_sourceRenderers, "The pebble is too small to show from afar.");
            Assert.AreEqual(1, result.m_meshes, "Both rocks share a material.");
            Assert.AreEqual(result.m_proxySet, zone.m_proxySet);
            Assert.AreEqual(LoadPriority.Low, result.m_proxySet.m_priority);
            Assert.IsFalse(SceneManager.GetSceneByPath(Folder + "/Chunk.unity").isLoaded, "The chunk is closed again.");

            var proxy = EditorSceneManager.OpenScene(result.m_scenePath, OpenSceneMode.Additive);
            var filters = proxy.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeshFilter>()).ToList();
            Assert.AreEqual(1, filters.Count);
            Assert.AreEqual(48, filters[0].sharedMesh.vertexCount);
            Assert.That(filters[0].sharedMesh.bounds.max.x, Is.EqualTo(52f).Within(0.01f));
            Assert.IsTrue(host.isLoaded);
        }

        [Test]
        public void Simplify_MergesCloseVerticesAndKeepsTheShape()
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var mesh = Object.Instantiate(sphere.GetComponent<MeshFilter>().sharedMesh);
            Object.DestroyImmediate(sphere);
            mesh.vertices = mesh.vertices.Select(vertex => vertex * 20f).ToArray();
            var before = mesh.vertexCount;

            ProxyBuilder.Simplify(mesh, 4f);
            mesh.RecalculateBounds();

            Assert.Less(mesh.vertexCount, before / 4);
            Assert.Greater(mesh.triangles.Length, 0);
            Assert.That(mesh.bounds.size.x, Is.InRange(14f, 21f));
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void Build_AgainReplacesTheProxy()
        {
            var set = CreateChunk();
            var first = ProxyBuilder.Build(set, new ProxyOptions());
            var second = ProxyBuilder.Build(set, new ProxyOptions());

            Assert.AreEqual(first.m_proxySet, second.m_proxySet);
            Assert.AreEqual(1, AssetDatabase.FindAssets("t:SceneSet", new[] { Folder }).Count(guid => AssetDatabase.GUIDToAssetPath(guid).EndsWith("_Proxy.asset")));
        }

        #endregion


        #region Tools and Utilities

        private static SceneSet CreateChunk()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Rock("Rock A", Vector3.zero, 4f);
            Rock("Rock B", new Vector3(50f, 0f, 0f), 4f);
            Rock("Pebble", new Vector3(20f, 0f, 0f), 0.5f);
            var path = Folder + "/Chunk.unity";
            EditorSceneManager.SaveScene(scene, path);
            EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single), Folder + "/Empty.unity");

            var set = ScriptableObject.CreateInstance<SceneSet>();
            set.m_scenes = new[] { new SceneReference(path, AssetDatabase.AssetPathToGUID(path)) };
            AssetDatabase.CreateAsset(set, Folder + "/SO_Chunk.asset");
            return set;
        }

        private static void Rock(string name, Vector3 position, float size)
        {
            var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rock.name = name;
            rock.transform.position = position;
            rock.transform.localScale = Vector3.one * size;
        }

        #endregion
    }
}
