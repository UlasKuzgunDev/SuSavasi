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
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;
using WaterWar.Gameplay.Movement;
using WaterWar.Gameplay.Player;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Networking.Editor
{
    /// <summary>
    /// Generate the NetSpike player prefab and scene. Run from the menu or with -executeMethod in batchmode.
    /// </summary>
    public static class NetSpikeSetup
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Net/NetPlayer.prefab";
        public const string ScenePath = "Assets/_Project/Scenes/NetSpike.unity";
        // Same scene without the camera rig: the rig uses WaterWar.Client scripts, which the server build strips.
        public const string ServerScenePath = "Assets/_Project/Scenes/NetSpikeServer.unity";
        private const string ModelPath = "Assets/_Project/Art/Characters/Player/Player.fbx";
        private const string AnimatorControllerPath = "Assets/_Project/Animations/Player/AC_Player.controller";
        private const string TeamMaterialsFolder = "Assets/_Project/Art/Materials/Team";
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string CameraRigPath = "Assets/_Project/Prefabs/Player/PlayerCameraRig.prefab";
        private const string DefaultPrefabsPath = "Assets/DefaultPrefabObjects.asset";

        [MenuItem("WaterWar/Networking/Build NetSpike")]
        public static void Build()
        {
            try
            {
                NetworkObject prefab = BuildPrefab();
                RegisterPrefab(prefab);
                BuildScene(prefab, withCamera: true, ScenePath);
                BuildScene(prefab, withCamera: false, ServerScenePath);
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

            // The camera collision filter ignores the Player tag; untagged, the camera collides with its own character.
            GameObject root = new("NetPlayer") { tag = "Player" };
            try
            {
                NetworkObject nob = root.AddComponent<NetworkObject>();

                // Graphics is the object Fish-Net smooths and the camera follows (0.9 m above the feet, like the offline LocalPlayer's Visual).
                // The model sits 0.9 m below it so its feet-pivot lands on the root, as in LocalPlayer.prefab.
                GameObject graphics = new("Graphics");
                graphics.transform.SetParent(root.transform, false);
                graphics.transform.localPosition = new Vector3(0f, 0.9f, 0f);

                GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
                if (modelAsset == null)
                    throw new InvalidOperationException($"{ModelPath} not found.");
                GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, graphics.transform);
                model.name = "Model";
                model.transform.localPosition = new Vector3(0f, -0.9f, 0f);
                Animator animator = model.GetComponent<Animator>();
                if (animator == null)
                    throw new InvalidOperationException("Player.fbx has no Animator (expected Humanoid avatar).");
                animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimatorControllerPath);
                animator.applyRootMotion = false;
                model.AddComponent<PlayerAnimationDriver>();

                CharacterController controller = root.AddComponent<CharacterController>();
                controller.height = 1.8f;
                controller.radius = 0.4f;
                controller.center = new Vector3(0f, 0.9f, 0f);

                PlayerInputReader reader = root.AddComponent<PlayerInputReader>();
                reader.enabled = false;
                SerializedObject readerSo = new(reader);
                readerSo.FindProperty("actions").objectReferenceValue = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
                readerSo.ApplyModifiedPropertiesWithoutUndo();

                NetPlayerMotor motor = root.AddComponent<NetPlayerMotor>();
                SerializedObject motorSo = new(motor);
                string[] teamGuids = AssetDatabase.FindAssets("t:Material", new[] { TeamMaterialsFolder });
                Array.Sort(teamGuids, (a, b) => string.CompareOrdinal(AssetDatabase.GUIDToAssetPath(a), AssetDatabase.GUIDToAssetPath(b)));
                SerializedProperty teamMaterials = motorSo.FindProperty("_teamMaterials");
                teamMaterials.arraySize = teamGuids.Length;
                for (int i = 0; i < teamGuids.Length; i++)
                    teamMaterials.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(teamGuids[i]));
                if (teamGuids.Length == 0)
                    Debug.LogWarning("NetSpikeSetup: no team materials found; players keep the model's default color.");
                string[] configGuids = AssetDatabase.FindAssets("t:MovementConfig");
                if (configGuids.Length != 1)
                    Debug.LogWarning($"NetSpikeSetup: found {configGuids.Length} MovementConfig assets (expected 1); NetPlayer will use MovementSettings.Default.");
                if (configGuids.Length == 1)
                    motorSo.FindProperty("_movementConfig").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MovementConfig>(AssetDatabase.GUIDToAssetPath(configGuids[0]));
                string[] weaponGuids = AssetDatabase.FindAssets("t:WeaponConfig");
                if (weaponGuids.Length != 1)
                    Debug.LogWarning($"NetSpikeSetup: found {weaponGuids.Length} WeaponConfig assets (expected 1); NetPlayer will use WeaponSettings.Default.");
                if (weaponGuids.Length == 1)
                    motorSo.FindProperty("_weaponConfig").objectReferenceValue = AssetDatabase.LoadAssetAtPath<WeaponConfig>(AssetDatabase.GUIDToAssetPath(weaponGuids[0]));
                string[] geometryGuids = AssetDatabase.FindAssets("t:CameraGeometryConfig");
                if (geometryGuids.Length != 1)
                    Debug.LogWarning($"NetSpikeSetup: found {geometryGuids.Length} CameraGeometryConfig assets (expected 1); NetPlayer will use CameraGeometrySettings.Default.");
                if (geometryGuids.Length == 1)
                    motorSo.FindProperty("_geometryConfig").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CameraGeometryConfig>(AssetDatabase.GUIDToAssetPath(geometryGuids[0]));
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

        // Temporary (spike): the server scene must not contain client-only objects.
        // Replace the two scenes with one scene plus build-time stripping before the first real map scene.
        private static void BuildScene(NetworkObject playerPrefab, bool withCamera, string path)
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

            Transform spawnA = CreateSpawn("SpawnA", new Vector3(-4f, 0.1f, 0f));
            Transform spawnB = CreateSpawn("SpawnB", new Vector3(4f, 0.1f, 0f));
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

            if (withCamera)
            {
                // Camera: a brain on the Main Camera plus the shared rig prefab. The rig is a scene object only, never on the network prefab.
                GameObject camGo = new("Main Camera") { tag = "MainCamera" };
                camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
                camGo.AddComponent<CinemachineBrain>();
                GameObject rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CameraRigPath);
                if (rigPrefab == null)
                    throw new InvalidOperationException($"{CameraRigPath} not found.");
                PrefabUtility.InstantiatePrefab(rigPrefab);
            }

            GameObject lightGo = new("Directional Light");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            EditorSceneManager.SaveScene(scene, path);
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
