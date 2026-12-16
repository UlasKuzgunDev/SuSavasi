#if !UNITY_SERVER
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WaterWar.Client.Effects;
using WaterWar.Gameplay.Player;

namespace WaterWar.Art.Editor
{
    // Create the hose material and prefab, and the offline hose test scene. Never overwrite existing assets.
    public static class HoseCreator
    {
        public const string MaterialPath = ArtPaths.ArtRoot + "/Materials/M_Hose.mat";
        public const string PrefabPath = ArtPaths.ArtRoot + "/Effects/Prefabs/FX_WaterHose.prefab";
        public const string ScenePath = "Assets/_Project/Scenes/ArtHose.unity";
        public const string PlayerPath = ArtPaths.CharactersFolder + "/Player/Player.fbx";
        public const string PistolPath = ArtPaths.ArtRoot + "/Weapons/WaterPistol/WaterPistol.fbx";
        public const string ControllerPath = "Assets/_Project/Animations/Player/AC_Player.controller";

        static readonly Color HoseColor = new Color(0.16f, 0.32f, 0.36f);

        [MenuItem("Tools/Art/Create Water Hose")]
        public static void CreateWaterHose()
        {
            var material = EnsureMaterial();
            if (material == null)
                return;

            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
            {
                Debug.Log($"Create Water Hose: {PrefabPath} already exists, skipped.");
                return;
            }

            EnsureFolder(ArtPaths.ArtRoot, "Effects");
            EnsureFolder(ArtPaths.ArtRoot + "/Effects", "Prefabs");

            var root = new GameObject("FX_WaterHose", typeof(MeshFilter), typeof(MeshRenderer), typeof(WaterHose));
            var renderer = root.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log(saved != null ? $"Created: {PrefabPath}" : $"Failed to create {PrefabPath}");
        }

        [MenuItem("Tools/Art/Create Hose Test Scene")]
        public static void CreateTestScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                Debug.Log($"Create Hose Test Scene: {ScenePath} already exists, skipped.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            CreateWaterHose();

            // Single mode unloads loaded assets, so load them after NewScene.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
            var pistol = AssetDatabase.LoadAssetAtPath<GameObject>(PistolPath);
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            var hosePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (player == null || pistol == null || controller == null || hosePrefab == null)
            {
                Debug.LogError("Create Hose Test Scene: a required asset is missing. Scene was not saved.");
                return;
            }

            var camera = Camera.main;
            if (camera != null)
            {
                camera.transform.position = new Vector3(2.2f, 1.5f, 3.2f);
                camera.transform.rotation = Quaternion.LookRotation(new Vector3(-1.4f, -0.1f, -2.6f));
            }

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(2f, 1f, 2f);

            var poses = new[] { HosePosePreview.Pose.Idle, HosePosePreview.Pose.Run, HosePosePreview.Pose.Aim };
            string[] teams = { "M_TeamPink", "M_TeamGreen", "M_TeamYellow" };
            for (int i = 0; i < poses.Length; i++)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(player);
                instance.name = "Player_" + poses[i];
                // Face -Z so the camera sees the right side and the back.
                instance.transform.SetPositionAndRotation(new Vector3(-1.2f + 1.2f * i, 0f, 0f), Quaternion.Euler(0f, 90f, 0f));
                ApplyTeamMaterials(instance, teams[i]);

                var animator = instance.GetComponentInChildren<Animator>();
                animator.runtimeAnimatorController = controller;
                var preview = instance.AddComponent<HosePosePreview>();
                var so = new SerializedObject(preview);
                so.FindProperty("pose").enumValueIndex = (int)poses[i];
                so.FindProperty("animator").objectReferenceValue = animator;
                so.ApplyModifiedPropertiesWithoutUndo();

                var socket = FindChild(instance.transform, "WeaponSocket");
                if (socket == null)
                {
                    Debug.LogError("Create Hose Test Scene: WeaponSocket bone not found on the player. Scene was not saved.");
                    return;
                }

                var pistolInstance = (GameObject)PrefabUtility.InstantiatePrefab(pistol, socket);
                pistolInstance.transform.localPosition = Vector3.zero;
                pistolInstance.transform.localRotation = Quaternion.identity;
                ApplyTeamMaterials(pistolInstance, teams[i]);

                WaterHose.Attach(hosePrefab.GetComponent<WaterHose>(), instance.transform);
            }

            if (EditorSceneManager.SaveScene(scene, ScenePath))
                Debug.Log($"Created: {ScenePath}");
            else
                Debug.LogError($"Failed to save {ScenePath}");
        }

        static Material EnsureMaterial()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (existing != null)
                return existing;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("Create Water Hose: URP Lit shader not found.");
                return null;
            }

            var material = new Material(shader);
            material.SetColor("_BaseColor", HoseColor);
            material.SetFloat("_Smoothness", 0.1f);
            material.SetFloat("_Metallic", 0f);
            AssetDatabase.CreateAsset(material, MaterialPath);
            Debug.Log($"Created: {MaterialPath}");
            return material;
        }

        static void ApplyTeamMaterials(GameObject root, string teamMaterialName)
        {
            var team = AssetDatabase.LoadAssetAtPath<Material>(ArtPaths.TeamMaterialsFolder + "/" + teamMaterialName + ".mat");
            if (team == null)
                return;

            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] != null && materials[i].name == ArtPaths.TeamColorSlot)
                        materials[i] = team;
                renderer.sharedMaterials = materials;
            }
        }

        static Transform FindChild(Transform root, string name)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name)
                    return child;
            return null;
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
                AssetDatabase.CreateFolder(parent, name);
        }
    }
}
#endif
