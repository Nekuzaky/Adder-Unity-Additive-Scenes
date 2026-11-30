using System.IO;
using Nekuzaky.Adder.Demo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Nekuzaky.Adder.Dev
{
    /// <summary>
    /// Builds the demo: a persistent Core set, five streamed chunks along a road, and a Boot scene where a
    /// walker streams them in and out. Run it from Tools > Adder > Dev > Build Demo, or in batch mode with
    /// -executeMethod Nekuzaky.Adder.Dev.DemoBuilder.Build.
    /// </summary>
    public static class DemoBuilder
    {
        #region Private and Protected

        private const string Root = "Assets/Demo";
        private const int ChunkCount = 5;
        private const float ChunkLength = 40f;

        private static readonly Color[] _palette =
        {
            new(0.95f, 0.45f, 0.35f), new(0.98f, 0.75f, 0.3f), new(0.45f, 0.85f, 0.5f), new(0.35f, 0.7f, 0.95f), new(0.7f, 0.5f, 0.95f),
        };

        #endregion


        #region Main API

        [MenuItem("Tools/Adder/Dev/Build Demo")]
        public static void Build()
        {
            Directory.CreateDirectory($"{Root}/Scenes");
            Directory.CreateDirectory($"{Root}/Sets");
            AssetDatabase.Refresh();

            var core = SaveScene("SC_Core", BuildCore);
            var coreSet = SaveSet("SO_Core", persistent: true, core);
            var chunkSets = new SceneSet[ChunkCount];
            var farSets = new SceneSet[ChunkCount];
            for (var i = 0; i < ChunkCount; i++)
            {
                var index = i;
                var chunk = SaveScene($"SC_Chunk_{i}", () => BuildChunk(index));
                chunkSets[i] = SaveSet($"SO_Chunk_{i}", persistent: false, chunk);
                chunkSets[i].m_activeScene = -1;
                EditorUtility.SetDirty(chunkSets[i]);

                var far = SaveScene($"SC_Chunk_{i}_Far", () => BuildFarChunk(index));
                farSets[i] = SaveSet($"SO_Chunk_{i}_Far", persistent: false, far);
                farSets[i].m_activeScene = -1;
                farSets[i].m_priority = LoadPriority.Low;
                EditorUtility.SetDirty(farSets[i]);
            }

            SaveScene("SC_Boot", () => BuildBoot(coreSet, chunkSets, farSets));
            AssetDatabase.SaveAssets();
            Debug.Log("[Adder] Demo built in " + Root);
        }

        #endregion


        #region Tools and Utilities

        private static string SaveScene(string name, System.Action build)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            build();
            var path = $"{Root}/Scenes/{name}.unity";
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        private static SceneSet SaveSet(string name, bool persistent, params string[] scenes)
        {
            var path = $"{Root}/Sets/{name}.asset";
            var set = AssetDatabase.LoadAssetAtPath<SceneSet>(path);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<SceneSet>();
                AssetDatabase.CreateAsset(set, path);
            }
            set.m_scenes = new SceneReference[scenes.Length];
            for (var i = 0; i < scenes.Length; i++) set.m_scenes[i] = new SceneReference(scenes[i], AssetDatabase.AssetPathToGUID(scenes[i]));
            set.m_persistent = persistent;
            set.m_activeScene = 0;
            EditorUtility.SetDirty(set);
            return set;
        }

        private static void BuildCore()
        {
            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            Block("Road", new Vector3(80f, -0.5f, 0f), new Vector3(220f, 1f, 8f), new Color(0.32f, 0.33f, 0.36f));
        }

        private static void BuildChunk(int index)
        {
            var origin = new Vector3(index * ChunkLength, 0f, 0f);
            var color = _palette[index % _palette.Length];
            var parent = new GameObject($"Chunk {index}").transform;
            parent.position = origin;

            Block("Ground", origin + new Vector3(0f, -0.55f, 0f), new Vector3(ChunkLength - 1f, 1f, 30f), color * 0.55f, parent);
            for (var house = 0; house < 6; house++)
            {
                var side = house % 2 == 0 ? 1f : -1f;
                var x = -15f + house * 6f;
                var height = 3f + (house * 7 + index * 3) % 6;
                Block($"House {house}", origin + new Vector3(x, height * 0.5f, side * 9f), new Vector3(4f, height, 4f), color, parent);
            }
        }

        /// <summary>The proxy of a chunk: its ground and one flat block per side of the street, seen from afar.</summary>
        private static void BuildFarChunk(int index)
        {
            var origin = new Vector3(index * ChunkLength, 0f, 0f);
            var color = _palette[index % _palette.Length];
            var parent = new GameObject($"Chunk {index} (far)").transform;
            parent.position = origin;

            Block("Ground", origin + new Vector3(0f, -0.55f, 0f), new Vector3(ChunkLength - 1f, 1f, 30f), color * 0.55f, parent);
            Block("Houses North", origin + new Vector3(0f, 2.5f, 9f), new Vector3(34f, 5f, 4f), color * 0.85f, parent);
            Block("Houses South", origin + new Vector3(0f, 2.5f, -9f), new Vector3(34f, 5f, 4f), color * 0.85f, parent);
        }

        private static void BuildBoot(SceneSet core, SceneSet[] chunks, SceneSet[] farChunks)
        {
            var player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "Player";
            player.transform.position = new Vector3(-10f, 1f, 0f);
            player.AddComponent<DemoWalker>();
            player.AddComponent<StreamingSource>();
            player.AddComponent<DemoColor>().m_color = Color.white;

            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.09f, 0.12f);
            camera.transform.SetParent(player.transform, worldPositionStays: false);
            camera.transform.localPosition = new Vector3(0f, 28f, -34f);
            camera.transform.localRotation = Quaternion.Euler(38f, 0f, 0f);

            var loader = new GameObject("Core Loader").AddComponent<SceneSetLoader>();
            loader.m_sceneSet = core;
            loader.m_showLoadingScreen = true;

            var screen = new GameObject("Loading Screen").AddComponent<LoadingScreen>();
            screen.m_panelSettings = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>("Packages/com.nekuzaky.adder/Runtime/UI/AdderPanelSettings.asset");
            screen.m_title = "Adder Demo";
            screen.m_tips = new[]
            {
                "Chunks along the road stream in as you get close and unload behind you.",
                "The road and the light live in a persistent Core set that never unloads.",
                "Open Tools > Adder > Adder Studio in Play Mode to watch every scene.",
            };
            screen.m_minimumDuration = 1f;

            var zones = new GameObject("Streaming Zones").transform;
            for (var i = 0; i < chunks.Length; i++)
            {
                var zone = new GameObject($"Zone {i}").AddComponent<StreamingZone>();
                zone.transform.SetParent(zones, worldPositionStays: false);
                zone.transform.position = new Vector3(i * ChunkLength, 0f, 0f);
                zone.m_sceneSet = chunks[i];
                zone.m_size = new Vector3(ChunkLength, 12f, 30f);
                zone.m_loadDistance = 12f;
                zone.m_unloadDistance = 24f;
                zone.m_proxySet = farChunks[i];
                zone.m_proxyDistance = 70f;
            }

            var overlay = new GameObject("Debug Overlay").AddComponent<AdderDebugOverlay>();
            overlay.m_panelSettings = screen.m_panelSettings;
        }

        private static void Block(string name, Vector3 position, Vector3 size, Color color, Transform parent = null)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent, worldPositionStays: true);
            block.transform.position = position;
            block.transform.localScale = size;
            block.AddComponent<DemoColor>().m_color = color;
            block.isStatic = true;
        }

        #endregion
    }
}
