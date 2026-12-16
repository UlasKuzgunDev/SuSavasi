#if !UNITY_SERVER
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WaterWar.Client.Hud;

namespace WaterWar.Art.Editor
{
    // Create the offline HUD test scene. Never overwrite an existing scene.
    public static class HudTestSceneCreator
    {
        public const string ScenePath = "Assets/_Project/Scenes/ArtHud.unity";

        [MenuItem("Tools/Art/Create HUD Test Scene")]
        public static void CreateTestScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                Debug.Log($"Create HUD Test Scene: {ScenePath} already exists, skipped.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            HudCreator.CreateHud();

            var hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudCreator.HudPrefabPath);
            if (hudPrefab == null)
            {
                Debug.LogError("Create HUD Test Scene: HUD prefab is missing. Scene was not created.");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var camera = Camera.main;
            if (camera != null)
            {
                camera.transform.position = new Vector3(0f, 2f, -6f);
                camera.transform.rotation = Quaternion.Euler(8f, 0f, 0f);
            }

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(4f, 1f, 4f);

            var hudInstance = (GameObject)PrefabUtility.InstantiatePrefab(hudPrefab);
            var hud = hudInstance.GetComponent<PlayerHud>();

            var previewGo = new GameObject("HudPreview");
            var preview = previewGo.AddComponent<HudPreview>();
            var so = new SerializedObject(preview);
            so.FindProperty("hud").objectReferenceValue = hud;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (EditorSceneManager.SaveScene(scene, ScenePath))
                Debug.Log($"Created: {ScenePath}");
            else
                Debug.LogError($"Failed to save {ScenePath}");
        }
    }
}
#endif
