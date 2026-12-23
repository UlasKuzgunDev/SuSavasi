#if !UNITY_SERVER
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using WaterWar.Client.Effects;
using WaterWar.Client.Hud;

namespace WaterWar.Art.Editor
{
    // Create the offline stone and depot test scene. Never overwrite an existing scene.
    public static class StoneDepotTestSceneCreator
    {
        public const string ScenePath = "Assets/_Project/Scenes/ArtStoneDepot.unity";

        const string BloomOnPath = "Assets/_Project/Scenes/ArtStoneDepot_BloomOn.asset";
        const string BloomOffPath = "Assets/_Project/Scenes/ArtStoneDepot_BloomOff.asset";
        const string GroundPath = "Assets/_Project/Scenes/ArtStoneDepot_Ground.mat";
        const string PlayerPath = ArtPaths.CharactersFolder + "/Player/Player.fbx";

        static readonly string[] TeamAssets = { "White", "Pink", "Green", "Red", "Yellow" };
        static readonly string[] TeamNames = { "Beyaz", "Pembe", "Yeşil", "Kırmızı", "Sarı" };

        // The models face +Z; the camera looks along +Z.
        static readonly Quaternion FaceCamera = Quaternion.Euler(0f, 180f, 0f);

        [MenuItem("Tools/Art/Create Stone Depot Test Scene")]
        public static void CreateTestScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                Debug.Log($"Create Stone Depot Test Scene: {ScenePath} already exists, skipped.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            StoneDepotCreator.Create();
            HudCreator.CreateHud();

            var stoneColliders = Load<GameObject>(StoneDepotCreator.StoneCollidersPath);
            var depotColliders = Load<GameObject>(StoneDepotCreator.DepotCollidersPath);
            var stoneVisual = Load<GameObject>(StoneDepotCreator.StoneVisualPath);
            var depotVisual = Load<GameObject>(StoneDepotCreator.DepotVisualPath);
            var player = Load<GameObject>(PlayerPath);
            var hudPrefab = Load<GameObject>(HudCreator.HudPrefabPath);
            var breakSound = Load<GameObject>(SfxCreator.StoneBreakPrefabPath);
            if (stoneColliders == null || depotColliders == null || stoneVisual == null || depotVisual == null
                || player == null || hudPrefab == null)
            {
                Debug.LogError("Create Stone Depot Test Scene: a required asset is missing. Scene was not created.");
                return;
            }
            if (breakSound == null)
                Debug.LogWarning("Create Stone Depot Test Scene: run Tools/Art/Create SFX to hear the stone break sound.");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            SetUpLighting();

            var camera = Camera.main;
            camera.transform.position = new Vector3(0.6f, 3.3f, -11.5f);
            camera.transform.rotation = Quaternion.LookRotation(new Vector3(0.6f, 1f, 0f) - camera.transform.position);
            camera.fieldOfView = 45f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.58f, 0.67f, 0.80f);
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(12f, 1f, 12f);
            ground.GetComponent<Renderer>().sharedMaterial = EnsureGroundMaterial();

            var anchors = new Transform[TeamAssets.Length];
            var colors = new Color[TeamAssets.Length];
            for (int i = 0; i < TeamAssets.Length; i++)
            {
                var stone = (GameObject)PrefabUtility.InstantiatePrefab(stoneColliders);
                stone.name = "Stone_" + TeamAssets[i];
                stone.transform.position = new Vector3((i - 2) * 2.1f, 0f, 0f);
                stone.transform.rotation = FaceCamera;
                anchors[i] = stone.transform;
                var team = Load<Material>($"{ArtPaths.TeamMaterialsFolder}/M_Team{TeamAssets[i]}.mat");
                colors[i] = team != null ? team.color : Color.white;
            }

            var depot = (GameObject)PrefabUtility.InstantiatePrefab(depotColliders);
            depot.name = "Depot";
            depot.transform.position = new Vector3(6.2f, 0f, -0.3f);
            depot.transform.rotation = FaceCamera;

            var human = (GameObject)PrefabUtility.InstantiatePrefab(player);
            human.name = "Player_Scale";
            human.transform.position = new Vector3(-5.6f, 0f, -0.3f);
            human.transform.rotation = FaceCamera;

            var hud = (GameObject)PrefabUtility.InstantiatePrefab(hudPrefab);

            var bloomOn = AddVolume("Volume_BloomOn", BloomOnPath, 0.8f);
            var bloomOff = AddVolume("Volume_BloomOff", BloomOffPath, 0f);
            bloomOff.SetActive(false);

            var preview = new GameObject("StoneDepotPreview").AddComponent<StoneDepotPreview>();
            var so = new SerializedObject(preview);
            so.FindProperty("stonePrefab").objectReferenceValue = stoneVisual.GetComponent<StoneVisual>();
            so.FindProperty("depotPrefab").objectReferenceValue = depotVisual.GetComponent<DepotVisual>();
            so.FindProperty("depotAnchor").objectReferenceValue = depot.transform;
            so.FindProperty("hud").objectReferenceValue = hud.GetComponent<PlayerHud>();
            so.FindProperty("stoneBreakSound").objectReferenceValue = breakSound;
            so.FindProperty("viewCamera").objectReferenceValue = camera;
            so.FindProperty("bloomOn").objectReferenceValue = bloomOn;
            so.FindProperty("bloomOff").objectReferenceValue = bloomOff;
            var anchorList = so.FindProperty("stoneAnchors");
            var colorList = so.FindProperty("teamColors");
            var nameList = so.FindProperty("teamNames");
            anchorList.arraySize = colorList.arraySize = nameList.arraySize = TeamAssets.Length;
            for (int i = 0; i < TeamAssets.Length; i++)
            {
                anchorList.GetArrayElementAtIndex(i).objectReferenceValue = anchors[i];
                colorList.GetArrayElementAtIndex(i).colorValue = colors[i];
                nameList.GetArrayElementAtIndex(i).stringValue = TeamNames[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            if (EditorSceneManager.SaveScene(scene, ScenePath))
                Debug.Log($"Created: {ScenePath}");
            else
                Debug.LogError($"Failed to save {ScenePath}");
        }

        static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);

        static void SetUpLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.60f, 0.64f, 0.76f);
            foreach (var light in Object.FindObjectsByType<Light>())
            {
                light.transform.rotation = Quaternion.LookRotation(new Vector3(0.45f, -0.75f, 0.7f));
                light.color = new Color(1f, 0.95f, 0.88f);
                light.intensity = 1.1f;
                light.shadows = LightShadows.Soft;
            }
        }

        static Material EnsureGroundMaterial()
        {
            var material = Load<Material>(GroundPath);
            if (material != null)
                return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", new Color(0.62f, 0.58f, 0.49f));
            material.SetFloat("_Smoothness", 0.05f);
            AssetDatabase.CreateAsset(material, GroundPath);
            return material;
        }

        // Bloom belongs to this scene only; do not touch the project's shared volume profiles.
        static GameObject AddVolume(string name, string profilePath, float intensity)
        {
            var profile = Load<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
                var bloom = profile.Add<Bloom>();
                bloom.threshold.Override(0.85f);
                bloom.intensity.Override(intensity);
                bloom.scatter.Override(0.65f);
                var vignette = profile.Add<Vignette>();
                vignette.intensity.Override(0f);
                AssetDatabase.AddObjectToAsset(bloom, profile);
                AssetDatabase.AddObjectToAsset(vignette, profile);
                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssets();
            }

            var go = new GameObject(name);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
            return go;
        }
    }
}
#endif
