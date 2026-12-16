using System;
using FishNet.Component.Spawning;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Managing.Server;
using FishNet.Managing.Transporting;
using FishNet.Object;
using FishNet.Transporting.Tugboat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WaterWar.Networking.Editor
{
    /// <summary>
    /// Generate the NetSpike player prefab and scene. Run from the menu or with -executeMethod in batchmode.
    /// </summary>
    public static class NetSpikeSetup
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Net/NetPlayer.prefab";
        private const string ScenePath = "Assets/_Project/Scenes/NetSpike.unity";
        private const string DefaultPrefabsPath = "Assets/DefaultPrefabObjects.asset";

        [MenuItem("WaterWar/Networking/Build NetSpike")]
        public static void Build()
        {
            try
            {
                NetworkObject prefab = BuildPrefab();
                RegisterPrefab(prefab);
                BuildScene(prefab);
                AssetDatabase.SaveAssets();
                Debug.Log("NetSpikeSetup: done.");
                if (Application.isBatchMode)
                    EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError($"NetSpikeSetup failed: {e}");
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
            }
        }

        private static NetworkObject BuildPrefab()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Prefabs/Net"))
                AssetDatabase.CreateFolder("Assets/_Project/Prefabs", "Net");

            GameObject root = new("NetPlayer");
            try
            {
                NetworkObject nob = root.AddComponent<NetworkObject>();

                GameObject graphics = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                graphics.name = "Graphics";
                UnityEngine.Object.DestroyImmediate(graphics.GetComponent<Collider>());
                graphics.transform.SetParent(root.transform, false);

                CharacterController controller = root.AddComponent<CharacterController>();
                controller.height = 2f;
                controller.radius = 0.5f;
                controller.center = Vector3.zero;

                NetPlayerMotor motor = root.AddComponent<NetPlayerMotor>();
                SerializedObject motorSo = new(motor);
                motorSo.FindProperty("_tintRenderer").objectReferenceValue = graphics.GetComponent<Renderer>();
                motorSo.ApplyModifiedPropertiesWithoutUndo();

                SerializedObject nobSo = new(nob);
                nobSo.FindProperty("_enablePrediction").boolValue = true;
                nobSo.FindProperty("_graphicalObject").objectReferenceValue = graphics.transform;
                nobSo.FindProperty("_ownerInterpolation").intValue = 1;
                nobSo.FindProperty("_spectatorInterpolation").intValue = 2;
                nobSo.ApplyModifiedPropertiesWithoutUndo();

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                return saved.GetComponent<NetworkObject>();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// Register the prefab in DefaultPrefabObjects, dropping null entries and stale references to the same prefab.
        /// </summary>
        private static void RegisterPrefab(NetworkObject prefab)
        {
            DefaultPrefabObjects collection = AssetDatabase.LoadAssetAtPath<DefaultPrefabObjects>(DefaultPrefabsPath);
            if (collection == null)
                throw new InvalidOperationException($"{DefaultPrefabsPath} not found.");

            collection.RemoveNull();
            string prefabPath = AssetDatabase.GetAssetPath(prefab);
            SerializedObject so = new(collection);
            SerializedProperty list = so.FindProperty("_prefabs");
            for (int i = list.arraySize - 1; i >= 0; i--)
            {
                UnityEngine.Object entry = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (entry != null && entry != prefab && AssetDatabase.GetAssetPath(entry) == prefabPath)
                    list.DeleteArrayElementAtIndex(i);
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            collection.AddObject(prefab, true, false);
            EditorUtility.SetDirty(collection);
            AssetDatabase.SaveAssets();
        }

        private static void BuildScene(NetworkObject playerPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject managerGo = new("NetworkManager");
            NetworkManager manager = managerGo.AddComponent<NetworkManager>();
            TransportManager transportManager = managerGo.AddComponent<TransportManager>();
            Tugboat tugboat = managerGo.AddComponent<Tugboat>();
            transportManager.Transport = tugboat;
            manager.SpawnablePrefabs = AssetDatabase.LoadAssetAtPath<DefaultPrefabObjects>(DefaultPrefabsPath);

            ServerManager serverManager = managerGo.AddComponent<ServerManager>();
            SerializedObject serverSo = new(serverManager);
            serverSo.FindProperty("_startOnHeadless").boolValue = false;
            serverSo.ApplyModifiedPropertiesWithoutUndo();

            Transform spawnA = CreateSpawn("SpawnA", new Vector3(-4f, 1.1f, 0f));
            Transform spawnB = CreateSpawn("SpawnB", new Vector3(4f, 1.1f, 0f));
            PlayerSpawner spawner = managerGo.AddComponent<PlayerSpawner>();
            spawner.SetPlayerPrefab(playerPrefab);
            spawner.Spawns = new[] { spawnA, spawnB };

            NetSpikeBootstrap bootstrap = managerGo.AddComponent<NetSpikeBootstrap>();
            SerializedObject bootstrapSo = new(bootstrap);
            bootstrapSo.FindProperty("_networkManager").objectReferenceValue = manager;
            bootstrapSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(3f, 1f, 3f);
            if (ground.GetComponent<Collider>() == null)
                ground.AddComponent<MeshCollider>();

            CreateBoundaryWalls(ground.transform);

            GameObject camGo = new("Main Camera") { tag = "MainCamera" };
            camGo.AddComponent<Camera>();
            camGo.transform.SetPositionAndRotation(new Vector3(0f, 12f, -10f), Quaternion.Euler(50f, 0f, 0f));

            GameObject lightGo = new("Directional Light");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        /// <summary>
        /// Surround the ground with invisible walls so players cannot walk off the edge and fall forever.
        /// </summary>
        private static void CreateBoundaryWalls(Transform ground)
        {
            const float half = 15f;
            const float thickness = 1f;
            const float height = 10f;
            Vector3[] centers =
            {
                new(half + thickness / 2f, height / 2f, 0f), new(-half - thickness / 2f, height / 2f, 0f),
                new(0f, height / 2f, half + thickness / 2f), new(0f, height / 2f, -half - thickness / 2f),
            };
            for (int i = 0; i < centers.Length; i++)
            {
                GameObject wall = new($"BoundaryWall{i}");
                wall.transform.position = centers[i];
                BoxCollider box = wall.AddComponent<BoxCollider>();
                bool alongX = i < 2;
                box.size = alongX ? new Vector3(thickness, height, 2f * half + 2f * thickness) : new Vector3(2f * half + 2f * thickness, height, thickness);
            }
        }

        private static Transform CreateSpawn(string name, Vector3 position)
        {
            GameObject go = new(name);
            go.transform.position = position;
            return go.transform;
        }
    }
}
