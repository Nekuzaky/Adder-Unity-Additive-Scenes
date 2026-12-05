using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Stackr.Editor
{
    internal sealed class ProxyOptions
    {
        #region Public

        public float m_minimumSize = 2f;
        public bool m_lowestLod = true;
        public float m_simplifyCell = 1f;
        public bool m_castShadows;
        public bool m_assignToZones = true;
        public bool m_addToBuild = true;

        #endregion
    }

    internal sealed class ProxyResult
    {
        #region Public

        public SceneSet m_proxySet;
        public string m_scenePath;
        public int m_sourceRenderers;
        public int m_vertices;
        public int m_sourceVertices;
        public int m_meshes;
        public int m_zones;
        public string m_error;

        public bool Succeeded => m_error == null;

        #endregion
    }

    internal static class ProxyBuilder
    {
        #region Main API

        [MenuItem("Tools/Stackr/Generate Far Proxies For Selected Sets", priority = 24)]
        public static void GenerateForSelection()
        {
            var sets = Selection.objects.OfType<SceneSet>().ToList();
            if (sets.Count == 0)
            {
                EditorUtility.DisplayDialog("Stackr", "Select one or more Scene Sets in the Project window first. Each gets a light proxy set made of its meshes, assigned to the zones that load it.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var made = new List<Object>();
            foreach (var set in sets)
            {
                var result = Build(set, new ProxyOptions());
                if (!result.Succeeded) Debug.LogWarning($"[Stackr] {set.name}: {result.m_error}", set);
                else
                {
                    made.Add(result.m_proxySet);
                    Debug.Log($"[Stackr] {result.m_proxySet.name}: {Ui.Count(result.m_sourceRenderers, "renderer")} merged into {Ui.Count(result.m_meshes, "mesh")}, {result.m_sourceVertices} vertices down to {result.m_vertices}, assigned to {Ui.Count(result.m_zones, "zone")}.", result.m_proxySet);
                }
            }
            if (made.Count > 0) Selection.objects = made.ToArray();
        }

        [MenuItem("Tools/Stackr/Generate Far Proxies For Selected Sets", validate = true)]
        public static bool CanGenerateForSelection() => !EditorApplication.isPlayingOrWillChangePlaymode && Selection.objects.OfType<SceneSet>().Any();

        public static ProxyResult Build(SceneSet set, ProxyOptions options)
        {
            var result = new ProxyResult();
            if (Application.isPlaying) return Fail(result, "Leave Play Mode first.");
            var setPath = AssetDatabase.GetAssetPath(set);
            if (string.IsNullOrEmpty(setPath)) return Fail(result, "Save the Scene Set as an asset first.");
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var open = SceneManager.GetSceneAt(i);
                if (string.IsNullOrEmpty(open.path)) return Fail(result, "Save or close the untitled scene first: Unity cannot create the proxy scene beside it.");
            }

            var paths = new List<string>();
            set.CollectScenes(paths);
            var opened = new List<Scene>();
            var parts = new Dictionary<Material, List<CombineInstance>>();
            try
            {
                foreach (var path in paths)
                {
                    var scene = SceneManager.GetSceneByPath(path);
                    if (!scene.isLoaded)
                    {
                        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) continue;
                        scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                        opened.Add(scene);
                    }
                    result.m_sourceRenderers += Collect(scene, options, parts);
                }
            }
            finally
            {
                foreach (var scene in opened) EditorSceneManager.CloseScene(scene, removeScene: true);
            }
            if (parts.Count == 0) return Fail(result, $"No mesh of at least {options.m_minimumSize} m to merge.");

            var folder = Path.GetDirectoryName(setPath)!.Replace('\\', '/');
            var name = set.name.Replace("SO_", string.Empty);
            var meshPath = $"{folder}/{name}_Proxy_Meshes.asset";
            var meshes = BuildMeshes(parts, meshPath, options.m_simplifyCell, out result.m_sourceVertices, out result.m_vertices);
            result.m_meshes = meshes.Count;

            result.m_scenePath = $"{folder}/SC_{name}_Proxy.unity";
            var proxyScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var root = new GameObject($"Proxy {name}") { isStatic = true };
            SceneManager.MoveGameObjectToScene(root, proxyScene);
            foreach (var (material, mesh) in meshes)
            {
                var part = new GameObject(material.name) { isStatic = true };
                part.transform.SetParent(root.transform, worldPositionStays: false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = options.m_castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows = options.m_castShadows;
            }
            EditorSceneManager.SaveScene(proxyScene, result.m_scenePath);
            EditorSceneManager.CloseScene(proxyScene, removeScene: true);

            var setAssetPath = $"{folder}/SO_{name}_Proxy.asset";
            result.m_proxySet = AssetDatabase.LoadAssetAtPath<SceneSet>(setAssetPath);
            if (result.m_proxySet == null)
            {
                result.m_proxySet = ScriptableObject.CreateInstance<SceneSet>();
                result.m_proxySet.m_priority = LoadPriority.Low;
                AssetDatabase.CreateAsset(result.m_proxySet, setAssetPath);
            }
            result.m_proxySet.m_scenes = new[] { new SceneReference(result.m_scenePath, AssetDatabase.AssetPathToGUID(result.m_scenePath)) };
            EditorUtility.SetDirty(result.m_proxySet);

            if (options.m_assignToZones) result.m_zones = AssignToZones(set, result.m_proxySet);
            if (options.m_addToBuild) SceneSetTools.AddToBuild(new[] { result.m_scenePath });
            AssetDatabase.SaveAssets();
            return result;
        }

        public static int AssignToZones(SceneSet set, SceneSet proxy)
        {
            var count = 0;
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var zone in root.GetComponentsInChildren<StreamingZone>(includeInactive: true))
                    {
                        if (zone.m_sceneSet != set || zone.m_proxySet == proxy) continue;
                        Undo.RecordObject(zone, "Assign Far Proxy");
                        zone.m_proxySet = proxy;
                        zone.m_proxyDistance = Mathf.Max(zone.m_proxyDistance, zone.UnloadDistance);
                        EditorSceneManager.MarkSceneDirty(scene);
                        count++;
                    }
                }
            }
            return count;
        }

        #endregion


        #region Tools and Utilities

        private static int Collect(Scene scene, ProxyOptions options, Dictionary<Material, List<CombineInstance>> parts)
        {
            var skipped = new HashSet<Renderer>();
            var lowest = new HashSet<Renderer>();
            var first = new HashSet<Renderer>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var group in root.GetComponentsInChildren<LODGroup>())
                {
                    var lods = group.GetLODs();
                    if (lods.Length == 0) continue;
                    foreach (var lod in lods)
                    {
                        foreach (var renderer in lod.renderers) if (renderer != null) skipped.Add(renderer);
                    }
                    foreach (var renderer in lods[0].renderers) if (renderer != null) first.Add(renderer);
                    foreach (var renderer in lods[lods.Length - 1].renderers) if (renderer != null) lowest.Add(renderer);
                }
            }

            var used = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!renderer.enabled) continue;
                    if (skipped.Contains(renderer) && !(options.m_lowestLod ? lowest : first).Contains(renderer)) continue;
                    var size = renderer.bounds.size;
                    if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) < options.m_minimumSize) continue;
                    var filter = renderer.GetComponent<MeshFilter>();
                    var mesh = filter != null ? filter.sharedMesh : null;
                    if (mesh == null) continue;

                    var materials = renderer.sharedMaterials;
                    for (var sub = 0; sub < mesh.subMeshCount && sub < materials.Length; sub++)
                    {
                        if (materials[sub] == null) continue;
                        if (!parts.TryGetValue(materials[sub], out var list)) parts[materials[sub]] = list = new List<CombineInstance>();
                        list.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = renderer.localToWorldMatrix });
                    }
                    used++;
                }
            }
            return used;
        }

        private static List<(Material, Mesh)> BuildMeshes(Dictionary<Material, List<CombineInstance>> parts, string path, float cell, out int sourceVertices, out int vertices)
        {
            vertices = 0;
            sourceVertices = 0;
            var container = AssetDatabase.LoadAssetAtPath<Object>(path);
            if (container != null) AssetDatabase.DeleteAsset(path);

            var meshes = new List<(Material, Mesh)>();
            foreach (var pair in parts.OrderBy(pair => pair.Key.name))
            {
                var mesh = new Mesh { name = $"Proxy {pair.Key.name}", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(pair.Value.ToArray(), mergeSubMeshes: true, useMatrices: true);
                sourceVertices += mesh.vertexCount;
                if (cell > 0f) Simplify(mesh, cell);
                mesh.RecalculateBounds();
                vertices += mesh.vertexCount;
                if (meshes.Count == 0) AssetDatabase.CreateAsset(mesh, path);
                else AssetDatabase.AddObjectToAsset(mesh, path);
                meshes.Add((pair.Key, mesh));
            }
            return meshes;
        }

        internal static void Simplify(Mesh mesh, float cell)
        {
            var positions = mesh.vertices;
            var normals = mesh.normals;
            var uvs = mesh.uv;
            var hasNormals = normals.Length == positions.Length;
            var hasUvs = uvs.Length == positions.Length;
            var clusters = new Dictionary<Vector3Int, int>();
            var remap = new int[positions.Length];
            var sums = new List<Vector3>();
            var counts = new List<int>();
            var newNormals = new List<Vector3>();
            var newUvs = new List<Vector2>();
            var inverse = 1f / cell;
            for (var i = 0; i < positions.Length; i++)
            {
                var p = positions[i];
                var key = new Vector3Int(Mathf.FloorToInt(p.x * inverse), Mathf.FloorToInt(p.y * inverse), Mathf.FloorToInt(p.z * inverse));
                if (!clusters.TryGetValue(key, out var index))
                {
                    index = sums.Count;
                    clusters[key] = index;
                    sums.Add(Vector3.zero);
                    counts.Add(0);
                    newNormals.Add(Vector3.zero);
                    newUvs.Add(hasUvs ? uvs[i] : Vector2.zero);
                }
                sums[index] += p;
                counts[index]++;
                if (hasNormals) newNormals[index] += normals[i];
                remap[i] = index;
            }

            var triangles = mesh.triangles;
            var kept = new List<int>(triangles.Length);
            var seen = new HashSet<(int, int, int)>();
            for (var i = 0; i < triangles.Length; i += 3)
            {
                var a = remap[triangles[i]];
                var b = remap[triangles[i + 1]];
                var c = remap[triangles[i + 2]];
                if (a == b || b == c || a == c) continue;
                var low = Mathf.Min(a, Mathf.Min(b, c));
                var key = low == a ? (a, b, c) : low == b ? (b, c, a) : (c, a, b);
                if (!seen.Add(key)) continue;
                kept.Add(a);
                kept.Add(b);
                kept.Add(c);
            }

            var vertices = new Vector3[sums.Count];
            for (var i = 0; i < vertices.Length; i++) vertices[i] = sums[i] / counts[i];
            mesh.Clear();
            mesh.indexFormat = vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = vertices;
            if (hasUvs) mesh.SetUVs(0, newUvs);
            mesh.SetTriangles(kept, 0);
            if (hasNormals)
            {
                for (var i = 0; i < newNormals.Count; i++) newNormals[i] = newNormals[i].sqrMagnitude > 0f ? newNormals[i].normalized : Vector3.up;
                mesh.SetNormals(newNormals);
            }
            else mesh.RecalculateNormals();
        }

        private static ProxyResult Fail(ProxyResult result, string error)
        {
            result.m_error = error;
            return result;
        }

        #endregion
    }
}
