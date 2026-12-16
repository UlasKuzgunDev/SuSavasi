#if !UNITY_SERVER
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WaterWar.Client.Audio;

namespace WaterWar.Art.Editor
{
    // Create the offline SFX test scene. Never overwrite an existing scene.
    public static class SfxTestSceneCreator
    {
        public const string ScenePath = "Assets/_Project/Scenes/ArtSfx.unity";
        const string PistolPath = ArtPaths.ArtRoot + "/Weapons/WaterPistol/WaterPistol.fbx";

        [MenuItem("Tools/Art/Create SFX Test Scene")]
        public static void CreateTestScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                Debug.Log($"Create SFX Test Scene: {ScenePath} already exists, skipped.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            WaterFxCreator.CreateWaterFx();
            SfxCreator.CreateSfx();

            var pistol = AssetDatabase.LoadAssetAtPath<GameObject>(PistolPath);
            var muzzleFx = AssetDatabase.LoadAssetAtPath<GameObject>(WaterFxCreator.MuzzlePrefabPath);
            var splashFx = AssetDatabase.LoadAssetAtPath<GameObject>(WaterFxCreator.SplashPrefabPath);
            var stoneFx = AssetDatabase.LoadAssetAtPath<GameObject>(SfxCreator.StoneBreakPrefabPath);
            if (pistol == null || muzzleFx == null || splashFx == null || stoneFx == null)
            {
                Debug.LogError("Create SFX Test Scene: a required asset is missing. Scene was not created.");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Splashes spawn along +Z at 3/15/30 m from the listener (camera) position.
            var camera = Camera.main;
            if (camera != null)
            {
                camera.transform.position = new Vector3(0f, 1.6f, -1f);
                camera.transform.rotation = Quaternion.identity;
            }

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(4f, 1f, 8f);

            var pistolInstance = (GameObject)PrefabUtility.InstantiatePrefab(pistol);
            pistolInstance.transform.position = new Vector3(0.4f, 1.3f, 0f);
            Transform muzzle = null;
            foreach (var child in pistolInstance.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == "Muzzle")
                    muzzle = child;
            }

            var previewGo = new GameObject("SfxPreview");
            var preview = previewGo.AddComponent<SfxPreview>();
            var so = new SerializedObject(preview);
            so.FindProperty("muzzle").objectReferenceValue = muzzle;
            so.FindProperty("muzzlePrefab").objectReferenceValue = muzzleFx;
            so.FindProperty("splashPrefab").objectReferenceValue = splashFx;
            so.FindProperty("stoneBreakPrefab").objectReferenceValue = stoneFx;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (EditorSceneManager.SaveScene(scene, ScenePath))
                Debug.Log($"Created: {ScenePath}");
            else
                Debug.LogError($"Failed to save {ScenePath}");
        }
    }
}
#endif
