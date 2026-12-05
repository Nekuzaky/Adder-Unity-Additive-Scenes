using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Stackr.Editor
{
    internal static class ScenePartitioner
    {
        #region Public

        public const float MinimumCellSize = 1f;

        #endregion


        #region Private and Protected

        private static readonly string[] _coreTypes =
        {
            "Camera", "AudioListener", "Canvas", "EventSystem", "StreamingSource", "StreamingZone", "SceneSetLoader",
            "LoadingScreen", "StackrDebugOverlay", "Volume",
        };

        private static readonly HashSet<string> _hierarchyProperties = new()
        {
            "m_GameObject", "m_Father", "m_Children", "m_CorrespondingSourceObject", "m_PrefabInstance", "m_PrefabAsset",
        };

        #endregion


        #region Main API

        public static PartitionPlan Plan(Scene scene, PartitionOptions options)
        {
            var plan = new PartitionPlan();
            var cells = new Dictionary<Vector2Int, PartitionCell>();
            var size = Mathf.Max(MinimumCellSize, options.m_cellSize);
            Physics.SyncTransforms();
            foreach (var root in scene.GetRootGameObjects()) Assign(root.transform, options, size, plan, cells);

            plan.m_cells.AddRange(cells.Values.OrderBy(cell => cell.m_coordinates.x).ThenBy(cell => cell.m_coordinates.y));
            FindBrokenReferences(scene, plan);
            AddWarnings(scene, plan);
            return plan;
        }

        public static PartitionResult Split(string scenePath, PartitionOptions options)
        {
            var result = new PartitionResult();
            var source = SceneManager.GetSceneByPath(scenePath);
            if (Application.isPlaying) return Fail(result, "Leave Play Mode first.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null) return Fail(result, "Save the scene first: only a scene asset can be split.");
            if (source.isLoaded && source.isDirty) return Fail(result, "The scene has unsaved changes. Save it first.");
            if (!options.m_outputFolder.StartsWith("Assets")) return Fail(result, "The output folder must be inside Assets.");
            if (options.m_unloadDistance < options.m_loadDistance) return Fail(result, "The unload distance must not be below the load distance.");

            if (!source.isLoaded) source = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var keep = options.m_keep.Where(target => target != null && target.scene == source).Select(target => Address(target.transform)).ToList();
            var preview = Plan(source, options);
            result.m_plan = preview;
            if (preview.m_cells.Count == 0) return Fail(result, "Nothing to move: no object with a renderer, collider, light or sound fits in a cell.");
            if (preview.m_brokenReferences.Count > 0 && !options.m_allowBrokenReferences)
                return Fail(result, $"{Ui.Count(preview.m_brokenReferences.Count, "reference")} would break. Fix them, keep those objects in the core, or allow broken references.");

            var name = Path.GetFileNameWithoutExtension(scenePath).Replace("SC_", string.Empty);
            CreateFolder(options.m_outputFolder);
            result.m_corePath = AssetDatabase.GenerateUniqueAssetPath($"{options.m_outputFolder}/SC_{name}_Core.unity");
            if (!AssetDatabase.CopyAsset(scenePath, result.m_corePath)) return Fail(result, $"Could not copy the scene to {result.m_corePath}.");

            var core = EditorSceneManager.OpenScene(result.m_corePath, OpenSceneMode.Single);
            var copy = new PartitionOptions
            {
                m_cellSize = options.m_cellSize,
                m_openGroups = options.m_openGroups,
            };
            copy.m_keep.AddRange(keep.Select(address => Resolve(core, address)).Where(target => target != null).Select(target => target.gameObject));
            var plan = Plan(core, copy);
            result.m_plan = plan;

            foreach (var cell in plan.m_cells) result.m_cellPaths.Add(MoveCell(cell, name, options.m_outputFolder));
            RemoveEmptyGroups(plan);

            for (var i = 0; i < plan.m_cells.Count; i++)
            {
                result.m_sets.Add(CreateSet($"{options.m_outputFolder}/SO_{name}_{plan.m_cells[i].Label}.asset", result.m_cellPaths[i], persistent: false));
            }
            result.m_coreSet = CreateSet($"{options.m_outputFolder}/SO_{name}_Core.asset", result.m_corePath, persistent: true);

            CreateZones(core, plan, result.m_sets, options);
            if (options.m_generateProxies)
            {
                AssetDatabase.SaveAssets();
                foreach (var set in result.m_sets)
                {
                    var proxy = ProxyBuilder.Build(set, new ProxyOptions { m_addToBuild = options.m_addToBuild });
                    if (proxy.Succeeded) result.m_proxies.Add(proxy.m_proxySet);
                }
            }
            EditorSceneManager.MarkSceneDirty(core);
            EditorSceneManager.SaveScene(core);
            if (options.m_addToBuild) SceneSetTools.AddToBuild(new[] { result.m_corePath }.Concat(result.m_cellPaths));
            AssetDatabase.SaveAssets();
            return result;
        }

        #endregion


        #region Tools and Utilities

        private static void Assign(Transform target, PartitionOptions options, float size, PartitionPlan plan, Dictionary<Vector2Int, PartitionCell> cells)
        {
            if (options.m_keep.Contains(target.gameObject))
            {
                plan.m_core.Add((target, "kept by you"));
                return;
            }

            var measured = TryMeasure(target, out var bounds);
            var fits = measured && bounds.size.x <= size && bounds.size.z <= size;
            if (!fits && options.m_openGroups && IsGroup(target))
            {
                plan.m_groups.Add(target);
                foreach (Transform child in target) Assign(child, options, size, plan, cells);
                return;
            }

            var reason = CoreReason(target);
            if (reason == null && !measured) reason = "nothing to place: no renderer, collider, light or sound";
            if (reason == null && (bounds.size.x > size * 2f || bounds.size.z > size * 2f)) reason = "larger than two cells";
            if (reason != null)
            {
                plan.m_core.Add((target, reason));
                return;
            }

            var coordinates = new Vector2Int(Mathf.FloorToInt(bounds.center.x / size), Mathf.FloorToInt(bounds.center.z / size));
            if (!cells.TryGetValue(coordinates, out var cell)) cells[coordinates] = cell = new PartitionCell(coordinates) { m_bounds = bounds };
            else cell.m_bounds.Encapsulate(bounds);
            cell.m_objects.Add(target);
        }

        private static bool IsGroup(Transform target) =>
            target.childCount > 0 && target.GetComponents<Component>().Length == 1 && !PrefabUtility.IsPartOfPrefabInstance(target.gameObject) && target.CompareTag("Untagged");

        private static string CoreReason(Transform target)
        {
            if (target.CompareTag("Player") || target.CompareTag("MainCamera") || target.CompareTag("GameController")) return $"tagged {target.tag}";
            foreach (var component in target.GetComponentsInChildren<Component>(includeInactive: true))
            {
                if (component == null) continue;
                if (component is Light { type: LightType.Directional }) return "directional light";
                var type = component.GetType().Name;
                if (_coreTypes.Contains(type)) return $"has a {ObjectNames.NicifyVariableName(type)}";
            }
            return null;
        }

        private static bool TryMeasure(Transform target, out Bounds bounds)
        {
            var found = false;
            var total = new Bounds();
            foreach (var component in target.GetComponentsInChildren<Component>(includeInactive: true))
            {
                if (component == null) continue;
                var active = component.gameObject.activeInHierarchy;
                switch (component)
                {
                    case Terrain { terrainData: not null } terrain:
                        var data = terrain.terrainData.bounds;
                        Grow(new Bounds(data.center + terrain.transform.position, data.size));
                        break;
                    case Renderer renderer:
                        Grow(active ? renderer.bounds : new Bounds(renderer.transform.position, Vector3.zero));
                        break;
                    case Collider collider:
                        Grow(active && collider.enabled ? collider.bounds : new Bounds(collider.transform.position, Vector3.zero));
                        break;
                    case Light or AudioSource:
                        Grow(new Bounds(component.transform.position, Vector3.zero));
                        break;
                }
            }
            bounds = total;
            return found;

            void Grow(Bounds more)
            {
                if (!found) total = more;
                else total.Encapsulate(more);
                found = true;
            }
        }

        private static void FindBrokenReferences(Scene scene, PartitionPlan plan)
        {
            var homes = new Dictionary<Transform, PartitionCell>();
            foreach (var cell in plan.m_cells)
            {
                foreach (var moved in cell.m_objects)
                {
                    foreach (var child in moved.GetComponentsInChildren<Transform>(includeInactive: true)) homes[child] = cell;
                }
            }

            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var component in root.GetComponentsInChildren<Component>(includeInactive: true))
                {
                    if (component == null || component is Transform) continue;
                    homes.TryGetValue(component.transform, out var from);
                    var property = new SerializedObject(component).GetIterator();
                    while (property.Next(enterChildren: true))
                    {
                        if (property.propertyType != SerializedPropertyType.ObjectReference || _hierarchyProperties.Contains(property.name)) continue;
                        var transform = TransformOf(property.objectReferenceValue);
                        if (transform == null || transform.gameObject.scene != scene) continue;
                        homes.TryGetValue(transform, out var to);
                        if (from == to) continue;
                        plan.m_brokenReferences.Add($"{component.gameObject.name} ({component.GetType().Name}.{property.displayName}) → {transform.name}");
                    }
                }
            }
        }

        private static Transform TransformOf(Object value) => value switch
        {
            GameObject gameObject => gameObject.transform,
            Component component => component.transform,
            _ => null,
        };

        private static void AddWarnings(Scene scene, PartitionPlan plan)
        {
            var components = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Component>(includeInactive: true)).Where(component => component != null).ToList();
            if (!components.Any(component => component is StreamingSource)) plan.m_warnings.Add("No Streaming Source in the scene: add one to the player or the camera.");
            if (components.OfType<Renderer>().Any(renderer => renderer.lightmapIndex >= 0 && renderer.lightmapIndex < 65534)) plan.m_warnings.Add("The scene has baked lighting: bake it again with the new scenes.");
            if (components.Any(component => component.GetType().Name.StartsWith("NavMesh"))) plan.m_warnings.Add("The scene uses navigation components: check or bake the navigation again.");
        }

        private static string MoveCell(PartitionCell cell, string name, string folder)
        {
            var path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/SC_{name}_{cell.Label}.unity");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var groups = new Dictionary<Transform, Transform>();
            foreach (var moved in cell.m_objects)
            {
                var parent = moved.parent == null ? null : Mirror(moved.parent, scene, groups);
                moved.SetParent(null, worldPositionStays: true);
                SceneManager.MoveGameObjectToScene(moved.gameObject, scene);
                if (parent != null) moved.SetParent(parent, worldPositionStays: true);
            }
            EditorSceneManager.SaveScene(scene, path);
            EditorSceneManager.CloseScene(scene, removeScene: true);
            return path;
        }

        private static Transform Mirror(Transform group, Scene scene, Dictionary<Transform, Transform> groups)
        {
            if (groups.TryGetValue(group, out var existing)) return existing;
            var parent = group.parent == null ? null : Mirror(group.parent, scene, groups);
            var host = new GameObject(group.name) { layer = group.gameObject.layer, isStatic = group.gameObject.isStatic };
            SceneManager.MoveGameObjectToScene(host, scene);
            host.transform.SetParent(parent, worldPositionStays: false);
            host.transform.localPosition = group.localPosition;
            host.transform.localRotation = group.localRotation;
            host.transform.localScale = group.localScale;
            host.SetActive(group.gameObject.activeSelf);
            groups[group] = host.transform;
            return host.transform;
        }

        private static void RemoveEmptyGroups(PartitionPlan plan)
        {
            for (var i = plan.m_groups.Count - 1; i >= 0; i--)
            {
                var group = plan.m_groups[i];
                if (group != null && group.childCount == 0) Object.DestroyImmediate(group.gameObject);
            }
            plan.m_groups.Clear();
        }

        private static SceneSet CreateSet(string path, string scenePath, bool persistent)
        {
            var set = ScriptableObject.CreateInstance<SceneSet>();
            set.m_scenes = new[] { new SceneReference(scenePath, AssetDatabase.AssetPathToGUID(scenePath)) };
            set.m_persistent = persistent;
            AssetDatabase.CreateAsset(set, AssetDatabase.GenerateUniqueAssetPath(path));
            return set;
        }

        private static void CreateZones(Scene core, PartitionPlan plan, IReadOnlyList<SceneSet> sets, PartitionOptions options)
        {
            var parent = new GameObject("Streaming Zones");
            SceneManager.MoveGameObjectToScene(parent, core);
            for (var i = 0; i < plan.m_cells.Count; i++)
            {
                var host = new GameObject($"Zone {plan.m_cells[i].Label}");
                SceneManager.MoveGameObjectToScene(host, core);
                host.transform.SetParent(parent.transform, worldPositionStays: false);
                host.transform.position = plan.m_cells[i].m_bounds.center;
                var zone = host.AddComponent<StreamingZone>();
                zone.m_sceneSet = sets[i];
                zone.m_size = Vector3.Max(plan.m_cells[i].m_bounds.size, Vector3.one);
                zone.m_loadDistance = options.m_loadDistance;
                zone.m_unloadDistance = options.m_unloadDistance;
                zone.m_proxyDistance = Mathf.Max(zone.m_proxyDistance, options.m_unloadDistance);
            }
        }

        private static List<int> Address(Transform target)
        {
            var address = new List<int>();
            for (var current = target; current != null; current = current.parent) address.Insert(0, current.GetSiblingIndex());
            return address;
        }

        private static Transform Resolve(Scene scene, IReadOnlyList<int> address)
        {
            var roots = scene.GetRootGameObjects();
            if (address.Count == 0 || address[0] >= roots.Length) return null;
            var current = roots[address[0]].transform;
            for (var i = 1; i < address.Count && current != null; i++) current = address[i] < current.childCount ? current.GetChild(address[i]) : null;
            return current;
        }

        private static void CreateFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
        }

        private static PartitionResult Fail(PartitionResult result, string error)
        {
            result.m_error = error;
            return result;
        }

        #endregion
    }
}
