using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Nekuzaky.Stackr.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace Nekuzaky.Stackr.Dev
{
    public static class OpenWorldBuilder
    {
        #region Private and Protected

        private const string Root = "Assets/OpenWorld";
        private const string SampleFolder = "Samples~/OpenWorld";
        private const string PackageJson = "Packages/com.nekuzaky.stackr/package.json";
        private const string PanelSettingsPath = "Packages/com.nekuzaky.stackr/Runtime/UI/StackrPanelSettings.asset";
        private const string RiderType = "Nekuzaky.Stackr.OpenWorld.OpenWorldRider, Nekuzaky.Stackr.OpenWorld";
        private const string MaterialsType = "Nekuzaky.Stackr.OpenWorld.OpenWorldMaterials, Nekuzaky.Stackr.OpenWorld";
        private const int Seed = 20261205;
        private const int Tiles = 6;
        private const int TileQuads = 16;
        private const float CellSize = 128f;
        private const float WorldSize = Tiles * CellSize;
        private const float Spacing = CellSize / TileQuads;
        private const int GridSize = Tiles * TileQuads + 1;
        private const float WaterLevel = 3f;
        private const float SnowLevel = 82f;
        private const float RoadWidth = 6f;
        private const float RoadStep = 4f;
        private const float VillageRadius = 90f;
        private const float LakeRadius = 105f;
        private const float TreeDensity = 0.42f;
        private const int RockCount = 150;
        private const int FarmCount = 6;

        private static readonly string[] _exported = { "Materials", "Meshes", "Scenes", "Sets" };
        private static readonly Vector2 _village = new(300f, 400f);
        private static readonly Vector2 _lake = new(620f, 170f);
        private static readonly Vector2[] _loop =
        {
            new(120f, 140f), new(300f, 90f), new(430f, 150f), new(460f, 300f), new(600f, 380f), new(680f, 500f),
            new(560f, 590f), new(420f, 600f), new(300f, 490f), new(300f, 320f), new(170f, 290f), new(80f, 210f),
        };
        private static readonly Vector2[] _street = { new(212f, 396f), new(300f, 402f), new(388f, 398f) };

        private static readonly Dictionary<string, Material> _materials = new();
        private static readonly List<Vector3> _loopPoints = new();
        private static readonly List<Vector3> _streetPoints = new();
        private static readonly List<Vector3> _roadPoints = new();
        private static readonly List<Vector3> _buildings = new();
        private static readonly HashSet<Vector2Int> _villageCells = new();
        private static float[,] _heights;
        private static Random _random;
        private static float _villageHeight;
        private static Mesh _pine;
        private static Mesh[] _broadleaves;
        private static Mesh[] _rocks;
        private static Mesh _roof;
        private static Mesh _spire;
        private static int _treeCount;

        #endregion


        #region Main API

        [MenuItem("Tools/Stackr/Dev/Build Open World")]
        public static void Build()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[Stackr] Leave Play Mode before building the Open World.");
                return;
            }
            if (Type.GetType(RiderType) == null || Type.GetType(MaterialsType) == null)
            {
                InstallScripts();
                return;
            }
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Reset();
            Clean();
            CreateMaterials();
            CreateShapes();
            ComputeHeights();
            var source = BuildSource();

            var result = ScenePartitioner.Split(source, new PartitionOptions
            {
                m_cellSize = CellSize,
                m_loadDistance = 40f,
                m_unloadDistance = 72f,
                m_outputFolder = $"{Root}/Scenes",
                m_addToBuild = false,
                m_generateProxies = false,
            });
            if (!result.Succeeded)
            {
                Debug.LogError($"[Stackr] Open World split failed: {result.m_error}");
                return;
            }

            var proxies = Finish(result);
            Organize(result, proxies);
            AssetDatabase.DeleteAsset($"{Root}/Source");
            AssetDatabase.SaveAssets();
            Debug.Log($"[Stackr] Open World built in {Root}: {result.m_cellPaths.Count} cells, {proxies.Count} proxies, {_treeCount} trees, {_buildings.Count} buildings.");
        }

        [MenuItem("Tools/Stackr/Dev/Copy Open World To Sample")]
        public static void CopyToSample()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(PackageJson);
            if (package == null || !AssetDatabase.IsValidFolder($"{Root}/Scenes"))
            {
                Debug.LogWarning("[Stackr] Build the Open World first.");
                return;
            }

            var target = Path.Combine(package.resolvedPath, SampleFolder);
            foreach (var folder in _exported)
            {
                var from = Path.GetFullPath($"{Root}/{folder}");
                var to = Path.Combine(target, folder);
                if (Directory.Exists(to)) Directory.Delete(to, recursive: true);
                CopyDirectory(from, to);
                File.Copy(from + ".meta", to + ".meta", overwrite: true);
            }
            Debug.Log($"[Stackr] Open World copied to {target}");
        }

        public static void BuildAndCopy()
        {
            Build();
            if (AssetDatabase.IsValidFolder($"{Root}/Scenes")) CopyToSample();
        }

        #endregion


        #region Tools and Utilities

        private static void InstallScripts()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(PackageJson);
            var from = package != null ? Path.Combine(package.resolvedPath, SampleFolder, "Scripts") : null;
            if (from == null || !Directory.Exists(from))
            {
                Debug.LogError("[Stackr] The Open World sample scripts are missing from the package.");
                return;
            }
            Directory.CreateDirectory(Root);
            CopyDirectory(from, Path.GetFullPath($"{Root}/Scripts"));
            AssetDatabase.Refresh();
            Debug.Log("[Stackr] The Open World scripts were copied to " + Root + "/Scripts. Run Build Open World again once Unity has compiled them.");
        }

        private static void Reset()
        {
            _random = new Random(Seed);
            _materials.Clear();
            _loopPoints.Clear();
            _streetPoints.Clear();
            _roadPoints.Clear();
            _buildings.Clear();
            _villageCells.Clear();
            _treeCount = 0;
        }

        private static void Clean()
        {
            foreach (var folder in _exported.Append("Source")) AssetDatabase.DeleteAsset($"{Root}/{folder}");
            CreateFolder($"{Root}/Materials");
            CreateFolder($"{Root}/Meshes/Proxies");
            CreateFolder($"{Root}/Scenes/Cells");
            CreateFolder($"{Root}/Scenes/Proxies");
            CreateFolder($"{Root}/Sets/Cells");
            CreateFolder($"{Root}/Sets/Proxies");
            CreateFolder($"{Root}/Source");
        }

        private static void CreateMaterials()
        {
            CreateMaterial("Grass", new Color(0.45f, 0.63f, 0.3f));
            CreateMaterial("Sand", new Color(0.86f, 0.79f, 0.58f));
            CreateMaterial("Cliff", new Color(0.52f, 0.49f, 0.45f));
            CreateMaterial("Snow", new Color(0.94f, 0.95f, 0.98f), 0.3f);
            CreateMaterial("Road", new Color(0.6f, 0.52f, 0.41f));
            CreateMaterial("Bark", new Color(0.38f, 0.27f, 0.19f));
            CreateMaterial("Leaves", new Color(0.36f, 0.6f, 0.24f));
            CreateMaterial("Autumn", new Color(0.88f, 0.56f, 0.2f));
            CreateMaterial("Pine", new Color(0.17f, 0.4f, 0.27f));
            CreateMaterial("Rock", new Color(0.58f, 0.57f, 0.55f));
            CreateMaterial("Plaster", new Color(0.94f, 0.9f, 0.8f));
            CreateMaterial("Timber", new Color(0.76f, 0.6f, 0.43f));
            CreateMaterial("Brick", new Color(0.74f, 0.43f, 0.33f));
            CreateMaterial("Barn", new Color(0.63f, 0.2f, 0.17f));
            CreateMaterial("Roof", new Color(0.66f, 0.27f, 0.21f));
            CreateMaterial("Slate", new Color(0.31f, 0.34f, 0.42f));
            CreateMaterial("Stone", new Color(0.73f, 0.7f, 0.64f));
            CreateMaterial("Hay", new Color(0.9f, 0.78f, 0.4f));
            CreateMaterial("Water", new Color(0.22f, 0.47f, 0.66f), 0.85f);
            CreateMaterial("Rider", new Color(0.96f, 0.56f, 0.18f), 0.2f);
        }

        private static void CreateMaterial(string name, Color color, float smoothness = 0.1f)
        {
            var material = new Material(Shader.Find("Standard")) { name = $"M_OW_{name}", color = color };
            material.SetFloat("_Glossiness", smoothness);
            AssetDatabase.CreateAsset(material, $"{Root}/Materials/M_OW_{name}.mat");
            _materials[name] = material;
        }

        private static void CreateShapes()
        {
            var path = $"{Root}/Meshes/OW_Shapes.asset";
            _pine = SaveMesh(Pine(), path);
            _broadleaves = new[] { SaveMesh(Broadleaf("Broadleaf A", twin: false), path), SaveMesh(Broadleaf("Broadleaf B", twin: true), path) };
            _rocks = new Mesh[3];
            for (var i = 0; i < _rocks.Length; i++) _rocks[i] = SaveMesh(Rock($"Rock {(char)('A' + i)}"), path);
            _roof = SaveMesh(Roof(), path);
            _spire = SaveMesh(Spire(), path);
        }

        private static Mesh SaveMesh(Mesh mesh, string path)
        {
            if (AssetDatabase.LoadMainAssetAtPath(path) == null) AssetDatabase.CreateAsset(mesh, path);
            else AssetDatabase.AddObjectToAsset(mesh, path);
            return mesh;
        }

        private static Mesh Pine()
        {
            var draft = new OpenWorldMesh(2);
            draft.Prism(0, Vector3.zero, 0.3f, 0.2f, 2.2f, 5);
            draft.Cone(1, new Vector3(0f, 1.4f, 0f), 2.3f, 3.2f, 7);
            draft.Cone(1, new Vector3(0f, 3.1f, 0f), 1.8f, 2.8f, 7);
            draft.Cone(1, new Vector3(0f, 4.7f, 0f), 1.2f, 2.6f, 7);
            return draft.ToMesh("Pine");
        }

        private static Mesh Broadleaf(string name, bool twin)
        {
            var draft = new OpenWorldMesh(2);
            draft.Prism(0, Vector3.zero, 0.34f, 0.22f, 3.4f, 5);
            if (!twin) draft.Blob(1, new Vector3(0f, 4.9f, 0f), new Vector3(2.6f, 2.2f, 2.6f), 0.16f, _random);
            else
            {
                draft.Blob(1, new Vector3(-0.6f, 4.4f, 0.2f), new Vector3(2.2f, 1.9f, 2.2f), 0.16f, _random);
                draft.Blob(1, new Vector3(0.9f, 5.6f, -0.3f), new Vector3(1.7f, 1.6f, 1.7f), 0.16f, _random);
            }
            return draft.ToMesh(name);
        }

        private static Mesh Rock(string name)
        {
            var draft = new OpenWorldMesh(1);
            draft.Blob(0, Vector3.zero, Vector3.one * 0.5f, 0.22f, _random);
            return draft.ToMesh(name);
        }

        private static Mesh Roof()
        {
            var draft = new OpenWorldMesh(1);
            var center = new Vector3(0f, 0.3f, 0f);
            Vector3 a = new(-0.5f, 0f, -0.5f), b = new(0.5f, 0f, -0.5f), c = new(0.5f, 0f, 0.5f), d = new(-0.5f, 0f, 0.5f);
            Vector3 front = new(0f, 1f, -0.5f), back = new(0f, 1f, 0.5f);
            draft.Quad(0, a, front, back, d, center);
            draft.Quad(0, b, c, back, front, center);
            draft.Triangle(0, a, b, front, center);
            draft.Triangle(0, c, d, back, center);
            return draft.ToMesh("Roof");
        }

        private static Mesh Spire()
        {
            var draft = new OpenWorldMesh(1);
            var center = new Vector3(0f, 0.3f, 0f);
            var apex = new Vector3(0f, 1f, 0f);
            var corners = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f) };
            for (var i = 0; i < 4; i++) draft.Triangle(0, corners[i], corners[(i + 1) % 4], apex, center);
            return draft.ToMesh("Spire");
        }

        private static void ComputeHeights()
        {
            _heights = new float[GridSize, GridSize];
            _villageHeight = NaturalHeight(_village.x, _village.y);
            for (var i = 0; i < GridSize; i++)
            {
                for (var j = 0; j < GridSize; j++)
                {
                    var x = i * Spacing;
                    var z = j * Spacing;
                    var village = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(VillageRadius + 60f, VillageRadius, Vector2.Distance(new Vector2(x, z), _village)));
                    _heights[i, j] = Mathf.Lerp(NaturalHeight(x, z), _villageHeight, village);
                }
            }

            SampleRoad(_loop, closed: true, _loopPoints);
            SampleRoad(_street, closed: false, _streetPoints);
            _roadPoints.AddRange(_loopPoints);
            _roadPoints.AddRange(_streetPoints);

            for (var i = 0; i < GridSize; i++)
            {
                for (var j = 0; j < GridSize; j++)
                {
                    var nearest = NearestRoad(new Vector3(i * Spacing, 0f, j * Spacing), out var distance);
                    if (distance >= 20f) continue;
                    var carve = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(20f, 9f, distance));
                    _heights[i, j] = Mathf.Lerp(_heights[i, j], nearest.y - 0.15f, carve);
                }
            }
        }

        private static float NaturalHeight(float x, float z)
        {
            var height = 6f + Fbm(x / 260f, z / 260f) * 30f;
            var ridge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(520f, 740f, z));
            var peaks = 1f - Mathf.Abs(Mathf.PerlinNoise(x / 120f + 11.3f, z / 120f + 4.1f) * 2f - 1f);
            height += ridge * (30f + 75f * peaks * peaks);
            var edge = Mathf.Min(Mathf.Min(x, WorldSize - x), Mathf.Min(z, WorldSize - z));
            height += Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(90f, 0f, edge)) * (16f + 22f * Mathf.PerlinNoise(x / 70f + 5.3f, z / 70f + 9.1f));
            var shore = Vector2.Distance(new Vector2(x, z), _lake) * (1f + (Mathf.PerlinNoise(x / 55f + 2.2f, z / 55f + 7.7f) - 0.5f) * 0.4f);
            var lake = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LakeRadius + 50f, LakeRadius - 35f, shore));
            return Mathf.Lerp(height, -5f, lake);
        }

        private static float Fbm(float x, float z)
        {
            var total = 0f;
            var weight = 1f;
            var frequency = 1f;
            var norm = 0f;
            for (var octave = 0; octave < 4; octave++)
            {
                total += Mathf.PerlinNoise(x * frequency + 17.1f * octave + 3.7f, z * frequency + 9.3f * octave + 5.2f) * weight;
                norm += weight;
                weight *= 0.5f;
                frequency *= 2.1f;
            }
            return total / norm;
        }

        private static void SampleRoad(Vector2[] controls, bool closed, List<Vector3> points)
        {
            var dense = new List<Vector2>();
            var count = controls.Length;
            var segments = closed ? count : count - 1;
            for (var k = 0; k < segments; k++)
            {
                var p0 = controls[closed ? (k - 1 + count) % count : Mathf.Max(k - 1, 0)];
                var p1 = controls[k];
                var p2 = controls[(k + 1) % count];
                var p3 = controls[closed ? (k + 2) % count : Mathf.Min(k + 2, count - 1)];
                for (var step = 0; step < 60; step++) dense.Add(CatmullRom(p0, p1, p2, p3, step / 60f));
            }
            if (!closed) dense.Add(controls[count - 1]);

            var flat = new List<Vector2> { dense[0] };
            var carried = 0f;
            for (var i = 1; i < dense.Count; i++)
            {
                var from = dense[i - 1];
                var length = Vector2.Distance(from, dense[i]);
                while (carried + length >= RoadStep)
                {
                    var t = (RoadStep - carried) / length;
                    from = Vector2.Lerp(from, dense[i], t);
                    length = Vector2.Distance(from, dense[i]);
                    carried = 0f;
                    flat.Add(from);
                }
                carried += length;
            }

            var raw = flat.Select(point => GroundHeight(point.x, point.y)).ToArray();
            for (var i = 0; i < flat.Count; i++)
            {
                var sum = 0f;
                var used = 0;
                for (var k = -8; k <= 8; k++)
                {
                    var index = i + k;
                    if (closed) index = (index + flat.Count) % flat.Count;
                    else if (index < 0 || index >= flat.Count) continue;
                    sum += raw[index];
                    used++;
                }
                var height = Mathf.Max(sum / used, WaterLevel + 1f);
                points.Add(new Vector3(flat[i].x, height, flat[i].y));
            }
        }

        private static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            var t2 = t * t;
            var t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }

        private static Vector3 NearestRoad(Vector3 position, out float distance)
        {
            var best = Vector3.zero;
            var bestSqr = float.MaxValue;
            foreach (var point in _roadPoints)
            {
                var dx = point.x - position.x;
                var dz = point.z - position.z;
                var sqr = dx * dx + dz * dz;
                if (sqr >= bestSqr) continue;
                bestSqr = sqr;
                best = point;
            }
            distance = Mathf.Sqrt(bestSqr);
            return best;
        }

        private static float GroundHeight(float x, float z)
        {
            var gx = Mathf.Clamp(x / Spacing, 0f, GridSize - 1.001f);
            var gz = Mathf.Clamp(z / Spacing, 0f, GridSize - 1.001f);
            var i = (int)gx;
            var j = (int)gz;
            var fx = gx - i;
            var fz = gz - j;
            var a = _heights[i, j];
            var b = _heights[i + 1, j];
            var c = _heights[i, j + 1];
            var d = _heights[i + 1, j + 1];
            return fz > fx ? a + (d - c) * fx + (c - a) * fz : a + (b - a) * fx + (d - b) * fz;
        }

        private static Vector3 GridNormal(int i, int j)
        {
            var left = _heights[Mathf.Max(i - 1, 0), j];
            var right = _heights[Mathf.Min(i + 1, GridSize - 1), j];
            var down = _heights[i, Mathf.Max(j - 1, 0)];
            var up = _heights[i, Mathf.Min(j + 1, GridSize - 1)];
            return new Vector3(left - right, 2f * Spacing, down - up).normalized;
        }

        private static float Slope(float x, float z)
        {
            var i = Mathf.Clamp(Mathf.RoundToInt(x / Spacing), 0, GridSize - 1);
            var j = Mathf.Clamp(Mathf.RoundToInt(z / Spacing), 0, GridSize - 1);
            return GridNormal(i, j).y;
        }

        private static string BuildSource()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildEnvironment();

            var terrain = Group("Terrain");
            var meshPath = $"{Root}/Meshes/OW_Terrain.asset";
            for (var tx = 0; tx < Tiles; tx++)
            {
                for (var tz = 0; tz < Tiles; tz++) BuildTile(tx, tz, terrain, meshPath);
            }

            BuildWater(Group("Water"));
            BuildRoads(Group("Roads"));
            BuildVillage(Group("Village"));
            BuildFarms(Group("Farms"));
            BuildLandmarks(Group("Landmarks"));
            BuildForest(Group("Forest"));
            BuildRocks(Group("Rocks"));
            BuildPlayer();

            var path = $"{Root}/Source/SC_OW.unity";
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        private static void BuildEnvironment()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.15f;
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);

            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.7f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.58f, 0.55f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.28f, 0.24f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.72f, 0.79f, 0.86f);
            RenderSettings.fogStartDistance = 250f;
            RenderSettings.fogEndDistance = 1100f;

            var materials = new GameObject("World Materials");
            materials.AddComponent(Type.GetType(MaterialsType));
        }

        private static void BuildTile(int tx, int tz, Transform parent, string meshPath)
        {
            var side = TileQuads + 1;
            var vertices = new Vector3[side * side];
            var normals = new Vector3[side * side];
            for (var j = 0; j < side; j++)
            {
                for (var i = 0; i < side; i++)
                {
                    var gi = tx * TileQuads + i;
                    var gj = tz * TileQuads + j;
                    vertices[j * side + i] = new Vector3(i * Spacing, _heights[gi, gj], j * Spacing);
                    normals[j * side + i] = GridNormal(gi, gj);
                }
            }

            var names = new[] { "Grass", "Sand", "Cliff", "Snow" };
            var lists = names.Select(_ => new List<int>()).ToArray();
            for (var j = 0; j < TileQuads; j++)
            {
                for (var i = 0; i < TileQuads; i++)
                {
                    var a = j * side + i;
                    var b = a + 1;
                    var c = a + side;
                    var d = c + 1;
                    AddTerrainTriangle(vertices, lists, a, c, d);
                    AddTerrainTriangle(vertices, lists, a, d, b);
                }
            }

            var used = Enumerable.Range(0, names.Length).Where(index => lists[index].Count > 0).ToArray();
            var mesh = new Mesh { name = $"Terrain {tx}_{tz}", vertices = vertices, normals = normals, subMeshCount = used.Length };
            for (var s = 0; s < used.Length; s++) mesh.SetTriangles(lists[used[s]], s);
            mesh.RecalculateBounds();
            SaveMesh(mesh, meshPath);

            var tile = new GameObject($"Terrain {tx}_{tz}");
            tile.transform.SetParent(parent, worldPositionStays: false);
            tile.transform.position = new Vector3(tx * CellSize, 0f, tz * CellSize);
            tile.AddComponent<MeshFilter>().sharedMesh = mesh;
            tile.AddComponent<MeshRenderer>().sharedMaterials = used.Select(index => _materials[names[index]]).ToArray();
            tile.AddComponent<MeshCollider>().sharedMesh = mesh;
            tile.isStatic = true;
        }

        private static void AddTerrainTriangle(Vector3[] vertices, List<int>[] lists, int a, int b, int c)
        {
            var normal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]).normalized;
            var height = (vertices[a].y + vertices[b].y + vertices[c].y) / 3f;
            var kind = height < WaterLevel + 1.2f ? 1 : height > SnowLevel && normal.y > 0.6f ? 3 : normal.y < 0.8f ? 2 : 0;
            lists[kind].Add(a);
            lists[kind].Add(b);
            lists[kind].Add(c);
        }

        private static void BuildWater(Transform parent)
        {
            var water = Primitive(PrimitiveType.Cube, "Lake", parent, "Water");
            water.transform.position = new Vector3(_lake.x, WaterLevel - 0.1f, _lake.y);
            water.transform.localScale = new Vector3(230f, 0.2f, 230f);
            water.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void BuildRoads(Transform parent)
        {
            BuildRoad(_loopPoints, closed: true, "Road", parent);
            BuildRoad(_streetPoints, closed: false, "Street", parent);
        }

        private static void BuildRoad(List<Vector3> points, bool closed, string name, Transform parent)
        {
            const int stride = 20;
            var last = closed ? points.Count : points.Count - 1;
            var index = 0;
            for (var start = 0; start < last; start += stride)
            {
                var end = Mathf.Min(start + stride, last);
                var section = new List<Vector3>();
                for (var i = start; i <= end; i++) section.Add(points[i % points.Count]);
                var pivot = section[section.Count / 2];

                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                for (var i = 0; i < section.Count; i++)
                {
                    var point = section[i];
                    var tangent = Tangent(point);
                    var across = new Vector3(tangent.z, 0f, -tangent.x) * (RoadWidth * 0.5f);
                    vertices.Add(point - across + Vector3.up * 0.06f - pivot);
                    vertices.Add(point + across + Vector3.up * 0.06f - pivot);
                    if (i == 0) continue;
                    var a = vertices.Count - 4;
                    AddUpward(vertices, triangles, a, a + 2, a + 3);
                    AddUpward(vertices, triangles, a, a + 3, a + 1);
                }

                var mesh = new Mesh { name = $"{name} {index}" };
                mesh.SetVertices(vertices);
                mesh.SetTriangles(triangles, 0);
                mesh.SetNormals(Enumerable.Repeat(Vector3.up, vertices.Count).ToList());
                mesh.RecalculateBounds();
                SaveMesh(mesh, $"{Root}/Meshes/OW_Roads.asset");

                var piece = new GameObject($"{name} {index++}") { isStatic = true };
                piece.transform.SetParent(parent, worldPositionStays: false);
                piece.transform.position = pivot;
                piece.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = piece.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _materials["Road"];
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static void AddUpward(List<Vector3> vertices, List<int> triangles, int a, int b, int c)
        {
            if (Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]).y < 0f) (b, c) = (c, b);
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        private static void BuildVillage(Transform parent)
        {
            var tower = FindTowerSpot();
            BuildTower("Bell Tower", tower, 7f, 22f, parent);

            var number = 0;
            var village = _roadPoints.Where(point => Vector2.Distance(new Vector2(point.x, point.z), _village) < VillageRadius - 4f).ToList();
            foreach (var row in new[] { 12.5f, 27f })
            {
                for (var i = 0; i < village.Count; i += 4)
                {
                    var point = village[i];
                    var tangent = Tangent(point);
                    var normal = new Vector3(tangent.z, 0f, -tangent.x);
                    foreach (var side in new[] { -1f, 1f })
                    {
                        var position = point + normal * (side * row);
                        var width = Range(6f, 9f);
                        var depth = Range(6f, 8f);
                        var radius = Mathf.Max(width, depth) * 0.62f;
                        if (Vector2.Distance(new Vector2(position.x, position.z), _village) > VillageRadius + 6f) continue;
                        NearestRoad(position, out var distance);
                        if (distance < radius + RoadWidth * 0.5f + 1.5f || Overlaps(position, radius)) continue;

                        var wall = Pick("Plaster", "Plaster", "Timber", "Brick");
                        var roof = Pick("Roof", "Roof", "Slate");
                        BuildHouse($"House {number++}", position, point - position, width, depth, Range(3.6f, 6.4f), wall, roof, parent, chimney: Chance(0.5f));
                        _villageCells.Add(CellOf(position));
                    }
                }
            }
            _villageCells.Add(CellOf(tower));
        }

        private static Vector3 FindTowerSpot()
        {
            for (var radius = 18f; radius < 60f; radius += 4f)
            {
                for (var angle = 0f; angle < 360f; angle += 30f)
                {
                    var offset = Quaternion.Euler(0f, angle + 45f, 0f) * Vector3.forward * radius;
                    var position = new Vector3(_village.x, 0f, _village.y) + offset;
                    NearestRoad(position, out var distance);
                    if (distance > 12f) return position;
                }
            }
            return new Vector3(_village.x + 25f, 0f, _village.y + 25f);
        }

        private static void BuildFarms(Transform parent)
        {
            var farms = new List<Vector3>();
            var candidates = Enumerable.Range(0, _loopPoints.Count).OrderBy(_ => _random.Next()).Select(i => _loopPoints[i]);
            foreach (var point in candidates)
            {
                if (farms.Count >= FarmCount) break;
                var flat = new Vector2(point.x, point.z);
                if (Vector2.Distance(flat, _village) < 180f || Vector2.Distance(flat, _lake) < 170f || point.z > 500f) continue;
                if (farms.Any(farm => Vector3.Distance(farm, point) < 150f)) continue;

                var tangent = Tangent(point);
                var side = Chance(0.5f) ? 1f : -1f;
                var normal = new Vector3(tangent.z, 0f, -tangent.x) * side;
                var house = point + normal * 17f;
                var barn = point + normal * 34f + tangent * 6f;
                if (Slope(house.x, house.z) < 0.93f || Slope(barn.x, barn.z) < 0.93f) continue;
                if (Overlaps(house, 7f) || Overlaps(barn, 10f)) continue;
                NearestRoad(barn, out var barnDistance);
                if (barnDistance < 14f) continue;

                var index = farms.Count;
                farms.Add(point);
                BuildHouse($"Farmhouse {index}", house, point - house, 8f, 7f, 4.5f, "Plaster", "Roof", parent, chimney: true);
                BuildHouse($"Barn {index}", barn, point - barn, 10f, 13f, 6.5f, "Barn", "Slate", parent, chimney: false);
                for (var bale = 0; bale < 3; bale++)
                {
                    var spot = barn + tangent * (9f + bale * 2.4f) + normal * 2f;
                    var hay = Primitive(PrimitiveType.Cylinder, $"Hay {index}_{bale}", parent, "Hay");
                    hay.transform.position = new Vector3(spot.x, GroundHeight(spot.x, spot.z) + 0.6f, spot.z);
                    hay.transform.rotation = Quaternion.Euler(0f, Range(0f, 360f), 90f);
                    hay.transform.localScale = new Vector3(1.4f, 0.7f, 1.4f);
                }
            }
        }

        private static void BuildLandmarks(Transform parent)
        {
            var best = Vector3.zero;
            for (var i = 4; i < GridSize - 4; i++)
            {
                for (var j = 4; j < GridSize - 4; j++)
                {
                    var x = i * Spacing;
                    var z = j * Spacing;
                    if (z < 600f || x < 100f || x > 500f) continue;
                    if (_heights[i, j] > best.y) best = new Vector3(x, _heights[i, j], z);
                }
            }
            BuildTower("Watchtower", best, 5.5f, 14f, parent);
        }

        private static void BuildForest(Transform parent)
        {
            const float step = 8f;
            for (var x = step * 0.5f; x < WorldSize; x += step)
            {
                for (var z = step * 0.5f; z < WorldSize; z += step)
                {
                    var px = Mathf.Clamp(x + Range(-3.5f, 3.5f), 3f, WorldSize - 3f);
                    var pz = Mathf.Clamp(z + Range(-3.5f, 3.5f), 3f, WorldSize - 3f);
                    var height = GroundHeight(px, pz);
                    var forest = Mathf.PerlinNoise(px / 150f + 31.7f, pz / 150f + 17.2f);
                    var mountain = Mathf.InverseLerp(30f, 60f, height);
                    var chance = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.66f, forest)) * TreeDensity + mountain * 0.12f + 0.018f;
                    if (!Chance(chance)) continue;
                    if (height < WaterLevel + 1.5f || height > SnowLevel - 6f || Slope(px, pz) < 0.72f) continue;

                    var position = new Vector3(px, height, pz);
                    NearestRoad(position, out var road);
                    if (road < 8f) continue;
                    if (Vector2.Distance(new Vector2(px, pz), _village) < VillageRadius + 10f) continue;
                    if (Overlaps(position, 2f)) continue;
                    BuildTree(position, height, parent);
                }
            }
        }

        private static void BuildTree(Vector3 position, float height, Transform parent)
        {
            var pine = height > 34f || Chance(0.3f);
            var tree = new GameObject(pine ? $"Pine {_treeCount}" : $"Tree {_treeCount}");
            _treeCount++;
            tree.transform.SetParent(parent, worldPositionStays: false);
            tree.transform.position = position + Vector3.down * 0.25f;
            tree.transform.rotation = Quaternion.Euler(Range(-4f, 4f), Range(0f, 360f), Range(-4f, 4f));
            tree.transform.localScale = Vector3.one * (pine ? Range(0.9f, 1.8f) : Range(0.85f, 1.4f));
            tree.AddComponent<MeshFilter>().sharedMesh = pine ? _pine : _broadleaves[_random.Next(_broadleaves.Length)];
            var leaves = pine ? "Pine" : Chance(0.22f) ? "Autumn" : "Leaves";
            tree.AddComponent<MeshRenderer>().sharedMaterials = new[] { _materials["Bark"], _materials[leaves] };
            tree.isStatic = true;
        }

        private static void BuildRocks(Transform parent)
        {
            var placed = 0;
            for (var attempt = 0; attempt < RockCount * 20 && placed < RockCount; attempt++)
            {
                var px = Range(6f, WorldSize - 6f);
                var pz = placed < RockCount / 2 ? Range(480f, WorldSize - 6f) : Range(6f, WorldSize - 6f);
                var height = GroundHeight(px, pz);
                if (height < WaterLevel + 0.5f) continue;
                var position = new Vector3(px, height, pz);
                NearestRoad(position, out var road);
                if (road < 7f || Overlaps(position, 3f) || Vector2.Distance(new Vector2(px, pz), _village) < VillageRadius) continue;

                var size = pz > 560f && Chance(0.35f) ? Range(5f, 10f) : Range(1.2f, 4f);
                var rock = new GameObject($"Rock {placed}");
                rock.transform.SetParent(parent, worldPositionStays: false);
                rock.transform.position = position + Vector3.down * (size * 0.18f);
                rock.transform.rotation = Quaternion.Euler(Range(-12f, 12f), Range(0f, 360f), Range(-12f, 12f));
                rock.transform.localScale = new Vector3(size * Range(0.9f, 1.3f), size * Range(0.55f, 0.85f), size * Range(0.9f, 1.3f));
                rock.AddComponent<MeshFilter>().sharedMesh = _rocks[_random.Next(_rocks.Length)];
                rock.AddComponent<MeshRenderer>().sharedMaterial = _materials["Rock"];
                rock.isStatic = true;
                placed++;
            }
        }

        private static void BuildHouse(string name, Vector3 position, Vector3 facing, float width, float depth, float height, string wall, string roof, Transform parent, bool chimney)
        {
            facing.y = 0f;
            var rotation = Quaternion.LookRotation(facing.sqrMagnitude > 0.01f ? facing : Vector3.forward);
            var ground = float.MaxValue;
            for (var corner = 0; corner < 4; corner++)
            {
                var offset = rotation * new Vector3((corner % 2 - 0.5f) * width, 0f, (corner / 2 - 0.5f) * depth);
                ground = Mathf.Min(ground, GroundHeight(position.x + offset.x, position.z + offset.z));
            }

            var root = new GameObject(name) { isStatic = true }.transform;
            root.SetParent(parent, worldPositionStays: false);
            root.position = new Vector3(position.x, ground - 0.4f, position.z);
            root.rotation = rotation;

            Part(PrimitiveType.Cube, "Walls", root, wall, new Vector3(0f, (height + 0.4f) * 0.5f, 0f), new Vector3(width, height + 0.4f, depth));
            var top = new GameObject("Roof") { isStatic = true };
            top.transform.SetParent(root, worldPositionStays: false);
            top.transform.localPosition = new Vector3(0f, height + 0.4f, 0f);
            top.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            top.transform.localScale = new Vector3(depth + 0.8f, Mathf.Min(width, depth) * 0.55f, width + 0.8f);
            top.AddComponent<MeshFilter>().sharedMesh = _roof;
            top.AddComponent<MeshRenderer>().sharedMaterial = _materials[roof];
            Part(PrimitiveType.Cube, "Door", root, "Bark", new Vector3(0f, 1.45f, depth * 0.5f + 0.05f), new Vector3(1.3f, 2.1f, 0.15f));
            if (chimney) Part(PrimitiveType.Cube, "Chimney", root, "Brick", new Vector3(width * 0.25f, height + Mathf.Min(width, depth) * 0.5f, depth * 0.15f), new Vector3(0.8f, 2.2f, 0.8f));
            _buildings.Add(new Vector3(position.x, Mathf.Max(width, depth) * 0.62f, position.z));
        }

        private static void BuildTower(string name, Vector3 position, float size, float height, Transform parent)
        {
            var ground = GroundHeight(position.x, position.z);
            var root = new GameObject(name) { isStatic = true }.transform;
            root.SetParent(parent, worldPositionStays: false);
            root.position = new Vector3(position.x, ground - 0.5f, position.z);
            Part(PrimitiveType.Cube, "Body", root, "Stone", new Vector3(0f, height * 0.5f, 0f), new Vector3(size, height, size));
            Part(PrimitiveType.Cube, "Belfry", root, "Stone", new Vector3(0f, height + 0.4f, 0f), new Vector3(size + 1f, 0.8f, size + 1f));
            var spire = new GameObject("Spire") { isStatic = true };
            spire.transform.SetParent(root, worldPositionStays: false);
            spire.transform.localPosition = new Vector3(0f, height + 0.8f, 0f);
            spire.transform.localScale = new Vector3(size + 1.2f, size * 1.4f, size + 1.2f);
            spire.AddComponent<MeshFilter>().sharedMesh = _spire;
            spire.AddComponent<MeshRenderer>().sharedMaterial = _materials["Slate"];
            _buildings.Add(new Vector3(position.x, size, position.z));
        }

        private static void BuildPlayer()
        {
            var start = _loopPoints[0];
            var ahead = _loopPoints[4] - start;
            ahead.y = 0f;

            var player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "Player";
            player.tag = "Player";
            Object.DestroyImmediate(player.GetComponent<Collider>());
            player.GetComponent<MeshRenderer>().sharedMaterial = _materials["Rider"];
            player.transform.position = start + Vector3.up * 1f;
            player.transform.rotation = Quaternion.LookRotation(ahead);
            player.AddComponent<StreamingSource>();

            var rider = new SerializedObject(player.AddComponent(Type.GetType(RiderType)));
            var path = rider.FindProperty("m_path");
            var points = _loopPoints.Where((_, index) => index % 3 == 0).ToList();
            path.arraySize = points.Count;
            for (var i = 0; i < points.Count; i++) path.GetArrayElementAtIndex(i).vector3Value = points[i];
            rider.ApplyModifiedPropertiesWithoutUndo();

            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.farClipPlane = 1600f;
            camera.fieldOfView = 55f;
            camera.gameObject.AddComponent<AudioListener>();
            camera.transform.SetParent(player.transform, worldPositionStays: false);
            camera.transform.localPosition = new Vector3(0f, 9f, -19f);
            camera.transform.localRotation = Quaternion.Euler(17f, 0f, 0f);

            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            var screen = new GameObject("Loading Screen").AddComponent<LoadingScreen>();
            screen.m_panelSettings = panel;
            screen.m_title = "Open World";
            screen.m_accent = new Color(0.45f, 0.72f, 0.36f);
            screen.m_minimumDuration = 1f;
            screen.m_tips = new[]
            {
                "The land is cut into 36 cells of 128 m. Only the cells around you are loaded: the others are light far proxies.",
                "WASD or the arrows take the controls, Q and E go down and up, R puts you back on the road.",
                "Fly high with E: the cells under you unload and their proxies take over.",
                "Village cells sit on their own Streaming Layer and load from farther away than the wilds.",
                "Press F3 for the debug overlay, or open Tools > Stackr > Stackr Studio to watch every scene.",
            };

            var overlay = new GameObject("Debug Overlay").AddComponent<StackrDebugOverlay>();
            overlay.m_panelSettings = panel;
        }

        private static List<SceneSet> Finish(PartitionResult result)
        {
            var wilds = CreateLayer("SO_OW_Layer_Wilds", 40f, 72f, 900f, 2f);
            var village = CreateLayer("SO_OW_Layer_Village", 110f, 150f, 900f, 4f);

            var core = SceneManager.GetSceneByPath(result.m_corePath);
            var zones = core.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<StreamingZone>(includeInactive: true)).ToList();
            for (var i = 0; i < result.m_sets.Count; i++)
            {
                var set = result.m_sets[i];
                var isVillage = _villageCells.Contains(result.m_plan.m_cells[i].m_coordinates);
                set.m_activeScene = -1;
                set.m_priority = isVillage ? LoadPriority.High : LoadPriority.Normal;
                EditorUtility.SetDirty(set);
                foreach (var zone in zones.Where(zone => zone.m_sceneSet == set))
                {
                    var layer = isVillage ? village : wilds;
                    zone.m_layer = layer;
                    zone.m_loadDistance = layer.m_loadDistance;
                    zone.m_unloadDistance = layer.m_unloadDistance;
                    zone.m_proxyDistance = layer.m_proxyDistance;
                    zone.m_minimumLoadedTime = layer.m_minimumLoadedTime;
                }
            }
            result.m_coreSet.m_activeScene = 0;
            EditorUtility.SetDirty(result.m_coreSet);
            AssetDatabase.SaveAssets();

            var proxies = new List<SceneSet>();
            foreach (var set in result.m_sets)
            {
                var proxy = ProxyBuilder.Build(set, new ProxyOptions { m_minimumSize = 2.5f, m_addToBuild = false });
                if (!proxy.Succeeded)
                {
                    Debug.LogWarning($"[Stackr] {set.name}: {proxy.m_error}");
                    continue;
                }
                proxy.m_proxySet.m_activeScene = -1;
                proxy.m_proxySet.m_priority = LoadPriority.Low;
                EditorUtility.SetDirty(proxy.m_proxySet);
                proxies.Add(proxy.m_proxySet);
            }

            EditorSceneManager.MarkSceneDirty(core);
            EditorSceneManager.SaveScene(core);
            AssetDatabase.SaveAssets();
            return proxies;
        }

        private static StreamingLayer CreateLayer(string name, float load, float unload, float proxy, float minimum)
        {
            var layer = ScriptableObject.CreateInstance<StreamingLayer>();
            layer.m_loadDistance = load;
            layer.m_unloadDistance = unload;
            layer.m_proxyDistance = proxy;
            layer.m_minimumLoadedTime = minimum;
            AssetDatabase.CreateAsset(layer, $"{Root}/Sets/{name}.asset");
            return layer;
        }

        private static void Organize(PartitionResult result, List<SceneSet> proxies)
        {
            var folder = $"{Root}/Scenes";
            foreach (var path in result.m_cellPaths) Move(path, $"{folder}/Cells");
            foreach (var set in result.m_sets) Move(AssetDatabase.GetAssetPath(set), $"{Root}/Sets/Cells");
            foreach (var proxy in proxies)
            {
                var name = proxy.name.Replace("SO_", string.Empty);
                Move(proxy.m_scenes[0].Path, $"{folder}/Proxies");
                Move($"{folder}/{name}_Meshes.asset", $"{Root}/Meshes/Proxies");
                Move(AssetDatabase.GetAssetPath(proxy), $"{Root}/Sets/Proxies");
            }
            Move(AssetDatabase.GetAssetPath(result.m_coreSet), $"{Root}/Sets");

            foreach (var set in result.m_sets.Concat(proxies).Append(result.m_coreSet))
            {
                foreach (var scene in set.m_scenes) scene.Refresh();
                EditorUtility.SetDirty(set);
            }
        }

        private static void Move(string path, string folder)
        {
            var error = AssetDatabase.MoveAsset(path, $"{folder}/{Path.GetFileName(path)}");
            if (!string.IsNullOrEmpty(error)) Debug.LogWarning($"[Stackr] Could not move {path}: {error}");
        }

        private static Transform Group(string name) => new GameObject(name) { isStatic = true }.transform;

        private static GameObject Primitive(PrimitiveType type, string name, Transform parent, string material)
        {
            var target = GameObject.CreatePrimitive(type);
            target.name = name;
            Object.DestroyImmediate(target.GetComponent<Collider>());
            target.transform.SetParent(parent, worldPositionStays: false);
            target.GetComponent<MeshRenderer>().sharedMaterial = _materials[material];
            target.isStatic = true;
            return target;
        }

        private static void Part(PrimitiveType type, string name, Transform parent, string material, Vector3 position, Vector3 scale)
        {
            var part = Primitive(type, name, parent, material);
            part.transform.localPosition = position;
            part.transform.localRotation = Quaternion.identity;
            part.transform.localScale = scale;
        }

        private static Vector3 Tangent(Vector3 point)
        {
            var closed = _loopPoints.Contains(point);
            var road = closed ? _loopPoints : _streetPoints;
            var index = road.IndexOf(point);
            var count = road.Count;
            var next = road[closed ? (index + 1) % count : Mathf.Min(index + 1, count - 1)];
            var previous = road[closed ? (index - 1 + count) % count : Mathf.Max(index - 1, 0)];
            var tangent = next - previous;
            tangent.y = 0f;
            return tangent.sqrMagnitude > 0.0001f ? tangent.normalized : Vector3.forward;
        }

        private static bool Overlaps(Vector3 position, float radius)
        {
            foreach (var building in _buildings)
            {
                var dx = building.x - position.x;
                var dz = building.z - position.z;
                var reach = building.y + radius;
                if (dx * dx + dz * dz < reach * reach) return true;
            }
            return false;
        }

        private static Vector2Int CellOf(Vector3 position) => new(Mathf.FloorToInt(position.x / CellSize), Mathf.FloorToInt(position.z / CellSize));

        private static float Range(float min, float max) => min + (float)_random.NextDouble() * (max - min);

        private static bool Chance(float probability) => _random.NextDouble() < probability;

        private static string Pick(params string[] options) => options[_random.Next(options.Length)];

        private static void CreateFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder)!.Replace('\\', '/');
            CreateFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        private static void CopyDirectory(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var file in Directory.GetFiles(from)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)), overwrite: true);
            foreach (var directory in Directory.GetDirectories(from)) CopyDirectory(directory, Path.Combine(to, Path.GetFileName(directory)));
        }

        #endregion
    }

    internal sealed class OpenWorldMesh
    {
        #region Private and Protected

        private static readonly int[] _icosahedron =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };

        private readonly List<Vector3> _vertices = new();
        private readonly List<int>[] _triangles;

        #endregion


        #region Main API

        public OpenWorldMesh(int subMeshes)
        {
            _triangles = new List<int>[subMeshes];
            for (var i = 0; i < subMeshes; i++) _triangles[i] = new List<int>();
        }

        public void Triangle(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - inside) < 0f) (b, c) = (c, b);
            var start = _vertices.Count;
            _vertices.Add(a);
            _vertices.Add(b);
            _vertices.Add(c);
            _triangles[sub].Add(start);
            _triangles[sub].Add(start + 1);
            _triangles[sub].Add(start + 2);
        }

        public void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
        {
            Triangle(sub, a, b, c, inside);
            Triangle(sub, a, c, d, inside);
        }

        public void Prism(int sub, Vector3 bottom, float bottomRadius, float topRadius, float height, int sides)
        {
            var inside = bottom + Vector3.up * (height * 0.5f);
            for (var k = 0; k < sides; k++)
            {
                var a0 = bottom + Ring(k, sides, bottomRadius);
                var b0 = bottom + Ring(k + 1, sides, bottomRadius);
                var a1 = bottom + Vector3.up * height + Ring(k, sides, topRadius);
                var b1 = bottom + Vector3.up * height + Ring(k + 1, sides, topRadius);
                Quad(sub, a0, a1, b1, b0, inside);
            }
        }

        public void Cone(int sub, Vector3 bottom, float radius, float height, int sides)
        {
            var apex = bottom + Vector3.up * height;
            var inside = bottom + Vector3.up * (height * 0.3f);
            for (var k = 0; k < sides; k++)
            {
                var a = bottom + Ring(k, sides, radius);
                var b = bottom + Ring(k + 1, sides, radius);
                Triangle(sub, a, apex, b, inside);
                Triangle(sub, bottom, a, b, inside);
            }
        }

        public void Blob(int sub, Vector3 center, Vector3 size, float jitter, System.Random random)
        {
            var t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var points = new[]
            {
                new Vector3(-1f, t, 0f), new Vector3(1f, t, 0f), new Vector3(-1f, -t, 0f), new Vector3(1f, -t, 0f),
                new Vector3(0f, -1f, t), new Vector3(0f, 1f, t), new Vector3(0f, -1f, -t), new Vector3(0f, 1f, -t),
                new Vector3(t, 0f, -1f), new Vector3(t, 0f, 1f), new Vector3(-t, 0f, -1f), new Vector3(-t, 0f, 1f),
            };
            for (var i = 0; i < points.Length; i++)
            {
                var scale = 1f + ((float)random.NextDouble() * 2f - 1f) * jitter;
                points[i] = center + Vector3.Scale(points[i].normalized * scale, size);
            }
            for (var i = 0; i < _icosahedron.Length; i += 3) Triangle(sub, points[_icosahedron[i]], points[_icosahedron[i + 1]], points[_icosahedron[i + 2]], center);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(_vertices);
            mesh.subMeshCount = _triangles.Length;
            for (var i = 0; i < _triangles.Length; i++) mesh.SetTriangles(_triangles[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        #endregion


        #region Tools and Utilities

        private static Vector3 Ring(int index, int sides, float radius)
        {
            var angle = index * Mathf.PI * 2f / sides;
            return new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
        }

        #endregion
    }
}
