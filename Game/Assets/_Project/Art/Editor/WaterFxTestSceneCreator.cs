#if !UNITY_SERVER
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WaterWar.Client.Effects;

namespace WaterWar.Art.Editor
{
    // Create the offline water FX test scene. Never overwrite an existing scene.
    public static class WaterFxTestSceneCreator
    {
        public const string ScenePath = "Assets/_Project/Scenes/ArtWaterFx.unity";
        const string PlayerPath = ArtPaths.CharactersFolder + "/Player/Player.fbx";
        const string PistolPath = ArtPaths.ArtRoot + "/Weapons/WaterPistol/WaterPistol.fbx";

        [MenuItem("Tools/Art/Create Water FX Test Scene")]
        public static void CreateTestScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                Debug.Log($"Create Water FX Test Scene: {ScenePath} already exists, skipped.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            WaterFxCreator.CreateWaterFx();

            var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
            var pistol = AssetDatabase.LoadAssetAtPath<GameObject>(PistolPath);
            var muzzleFx = AssetDatabase.LoadAssetAtPath<GameObject>(WaterFxCreator.MuzzlePrefabPath);
            var projectileFx = AssetDatabase.LoadAssetAtPath<GameObject>(WaterFxCreator.ProjectilePrefabPath);
            var splashFx = AssetDatabase.LoadAssetAtPath<GameObject>(WaterFxCreator.SplashPrefabPath);
            var dripsFx = AssetDatabase.LoadAssetAtPath<GameObject>(WaterFxCreator.WetDripsPrefabPath);
            if (player == null || pistol == null || muzzleFx == null || projectileFx == null || splashFx == null || dripsFx == null)
            {
                Debug.LogError("Create Water FX Test Scene: a required asset is missing. Scene was not created.");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var camera = Camera.main;
            if (camera != null)
            {
                camera.transform.position = new Vector3(0f, 2f, -5f);
                camera.transform.rotation = Quaternion.Euler(8f, 0f, 0f);
            }

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(4f, 1f, 4f);

            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Wall";
            wall.transform.position = new Vector3(0f, 2f, 14f);
            wall.transform.localScale = new Vector3(14f, 4f, 0.4f);

            var playerInstance = (GameObject)PrefabUtility.InstantiatePrefab(player);
            playerInstance.transform.position = new Vector3(-1.5f, 0f, 0f);
            var drips = (GameObject)PrefabUtility.InstantiatePrefab(dripsFx, playerInstance.transform);
            drips.transform.localPosition = Vector3.zero;
            drips.transform.localRotation = Quaternion.identity;

            var pistolInstance = (GameObject)PrefabUtility.InstantiatePrefab(pistol);
            pistolInstance.transform.position = new Vector3(1.5f, 1.3f, 0f);
            Transform muzzle = FindChild(pistolInstance.transform, "Muzzle");
            if (muzzle == null)
                Debug.LogWarning("Muzzle child not found on WaterPistol; assign it on WaterFxPreview manually.");

            var previewGo = new GameObject("WaterFxPreview");
            var preview = previewGo.AddComponent<WaterFxPreview>();
            var so = new SerializedObject(preview);
            so.FindProperty("muzzle").objectReferenceValue = muzzle;
            so.FindProperty("muzzlePrefab").objectReferenceValue = muzzleFx;
            so.FindProperty("projectilePrefab").objectReferenceValue = projectileFx;
            so.FindProperty("splashPrefab").objectReferenceValue = splashFx;
            so.FindProperty("drips").objectReferenceValue = drips.GetComponent<WetnessDrips>();
            so.ApplyModifiedPropertiesWithoutUndo();

            if (EditorSceneManager.SaveScene(scene, ScenePath))
                Debug.Log($"Created: {ScenePath}");
            else
                Debug.LogError($"Failed to save {ScenePath}");
        }

        static Transform FindChild(Transform root, string name)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                    return child;
            }
            return null;
        }
    }
}
#endif
