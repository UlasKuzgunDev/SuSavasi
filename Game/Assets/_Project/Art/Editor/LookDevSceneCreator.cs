#if !UNITY_SERVER
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using WaterWar.Client.Effects;
using WaterWar.Client.LookDev;

namespace WaterWar.Art.Editor
{
    // Create the offline look-dev scene; keep an existing one.
    public static class LookDevSceneCreator
    {
        public const string ScenePath = "Assets/_Project/Scenes/ArtLookDev.unity";
        const string PlayerPath = ArtPaths.CharactersFolder + "/Player/Player.fbx";
        const string PlayerControllerPath = ArtPaths.CharactersFolder + "/Player/AC_PlayerArtTest.controller";
        const string PistolPath = ArtPaths.ArtRoot + "/Weapons/WaterPistol/WaterPistol.fbx";

        [MenuItem("Tools/Art/Create LookDev Scene")]
        public static void CreateScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                Debug.Log($"Create LookDev Scene: {ScenePath} already exists, skipped.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            if (AssetDatabase.LoadAssetAtPath<GameObject>(WaterFxCreator.MuzzlePrefabPath) == null)
            {
                Debug.LogError("Create LookDev Scene: water FX prefabs are missing. Run Tools/Art/Create Water FX first.");
                return;
            }
            if (!LookDevMaterialCreator.CreateMaterials())
                return;
            LookDevMoodCreator.CreateMoods();

            if (!LoadAssets().IsComplete)
            {
                Debug.LogError("Create LookDev Scene: a required asset is missing. Scene was not created.");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // NewScene unloads unused assets; reload so serialized references are not destroyed objects.
            var assets = LoadAssets();
            if (!assets.IsComplete)
            {
                Debug.LogError("Create LookDev Scene: an asset could not be reloaded after NewScene. Scene was not saved.");
                return;
            }
            var player = assets.Player;
            var pistol = assets.Pistol;
            var controller = assets.Controller;
            var muzzleFx = assets.MuzzleFx;
            var projectileFx = assets.ProjectileFx;
            var splashFx = assets.SplashFx;
            var dripsFx = assets.DripsFx;
            var sky = assets.Sky;
            var moods = assets.Moods;

            Light sun = FindSun();
            sun.gameObject.name = "Sun";

            var volumeGo = new GameObject("Global Volume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = moods[0].profile;

            var target = new GameObject("OrbitTarget");
            target.transform.position = new Vector3(0f, 1f, 0f);

            var camera = Camera.main;
            if (camera != null)
            {
                camera.transform.position = new Vector3(0f, 2.8f, -8f);
                camera.transform.LookAt(target.transform.position);
                camera.clearFlags = CameraClearFlags.Skybox;
                var cameraData = camera.GetUniversalAdditionalCameraData();
                cameraData.renderPostProcessing = true;
                cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            }
            else
            {
                Debug.LogWarning("Main camera not found; add post-processing manually on your camera.");
            }

            BuildGreybox();

            string[] teams = { "M_TeamPink", "M_TeamGreen", "M_TeamYellow" };
            float[] xs = { -3f, -1.5f, 0f };
            GameObject firstPlayer = null;
            for (int i = 0; i < teams.Length; i++)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(player);
                instance.name = "Player_" + teams[i].Substring(2);
                instance.transform.position = new Vector3(xs[i], 0f, 0f);
                instance.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                ApplyToonMaterials(instance, teams[i]);

                var animator = instance.GetComponentInChildren<Animator>();
                if (animator != null && controller != null)
                    animator.runtimeAnimatorController = controller;
                if (firstPlayer == null)
                    firstPlayer = instance;
            }

            var drips = (GameObject)PrefabUtility.InstantiatePrefab(dripsFx, firstPlayer.transform);
            drips.transform.localPosition = Vector3.zero;
            drips.transform.localRotation = Quaternion.identity;

            var pistolInstance = (GameObject)PrefabUtility.InstantiatePrefab(pistol);
            pistolInstance.transform.position = new Vector3(2.2f, 1.3f, 0f);
            ApplyToonMaterials(pistolInstance, "M_TeamPink");
            Transform muzzle = FindChild(pistolInstance.transform, "Muzzle");
            if (muzzle == null)
                Debug.LogWarning("Muzzle child not found on WaterPistol; assign it on WaterFxPreview manually.");

            BuildCrystal(new Vector3(4.5f, 0f, 1f));

            var fxGo = new GameObject("WaterFxPreview");
            var fx = fxGo.AddComponent<WaterFxPreview>();
            if (fx == null)
            {
                Debug.LogError("Create LookDev Scene: could not add WaterFxPreview. Scene was not saved.");
                return;
            }
            var fxSo = new SerializedObject(fx);
            fxSo.FindProperty("muzzle").objectReferenceValue = muzzle;
            fxSo.FindProperty("muzzlePrefab").objectReferenceValue = muzzleFx;
            fxSo.FindProperty("projectilePrefab").objectReferenceValue = projectileFx;
            fxSo.FindProperty("splashPrefab").objectReferenceValue = splashFx;
            fxSo.FindProperty("drips").objectReferenceValue = drips.GetComponent<WetnessDrips>();
            fxSo.FindProperty("wetness").floatValue = 0.8f;
            fxSo.ApplyModifiedPropertiesWithoutUndo();

            var previewGo = new GameObject("LookDevPreview");
            var preview = previewGo.AddComponent<LookDevPreview>();
            if (preview == null)
            {
                Debug.LogError("Create LookDev Scene: could not add LookDevPreview (check the asmdef settings). Scene was not saved.");
                return;
            }
            var so = new SerializedObject(preview);
            so.FindProperty("sun").objectReferenceValue = sun;
            so.FindProperty("volume").objectReferenceValue = volume;
            so.FindProperty("skyMaterial").objectReferenceValue = sky;
            so.FindProperty("orbitCamera").objectReferenceValue = camera;
            so.FindProperty("target").objectReferenceValue = target.transform;
            var moodsProp = so.FindProperty("moods");
            moodsProp.arraySize = moods.Length;
            for (int i = 0; i < moods.Length; i++)
                moodsProp.GetArrayElementAtIndex(i).objectReferenceValue = moods[i];

            var pairs = BuildPairs();
            var pairsProp = so.FindProperty("materialPairs");
            pairsProp.arraySize = pairs.Count;
            for (int i = 0; i < pairs.Count; i++)
            {
                var element = pairsProp.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("original").objectReferenceValue = pairs[i].original;
                element.FindPropertyRelative("toon").objectReferenceValue = pairs[i].toon;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            var verifyProp = new SerializedObject(preview).FindProperty("moods");
            for (int i = 0; i < moods.Length; i++)
            {
                if (verifyProp.arraySize != moods.Length || verifyProp.GetArrayElementAtIndex(i).objectReferenceValue == null)
                {
                    Debug.LogError($"Create LookDev Scene: moods[{i}] reference was not serialized. Scene was not saved.");
                    return;
                }
            }

            moods[0].Apply(sun, volume, null);
            RenderSettings.skybox = sky;

            if (EditorSceneManager.SaveScene(scene, ScenePath))
                Debug.Log($"Created: {ScenePath} (not added to build settings)");
            else
                Debug.LogError($"Failed to save {ScenePath}");
        }

        sealed class SceneAssets
        {
            public GameObject Player, Pistol, MuzzleFx, ProjectileFx, SplashFx, DripsFx;
            public RuntimeAnimatorController Controller;
            public Material Sky;
            public LookDevMood[] Moods;

            public bool IsComplete =>
                Player != null && Pistol != null && MuzzleFx != null && ProjectileFx != null && SplashFx != null
                && DripsFx != null && Sky != null && Moods[0] != null && Moods[1] != null && Moods[2] != null;
        }

        static SceneAssets LoadAssets() => new SceneAssets
        {
            Player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath),
            Pistol = AssetDatabase.LoadAssetAtPath<GameObject>(PistolPath),
            Controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PlayerControllerPath),
            MuzzleFx = AssetDatabase.LoadAssetAtPath<GameObject>(WaterFxCreator.MuzzlePrefabPath),
            ProjectileFx = AssetDatabase.LoadAssetAtPath<GameObject>(WaterFxCreator.ProjectilePrefabPath),
            SplashFx = AssetDatabase.LoadAssetAtPath<GameObject>(WaterFxCreator.SplashPrefabPath),
            DripsFx = AssetDatabase.LoadAssetAtPath<GameObject>(WaterFxCreator.WetDripsPrefabPath),
            Sky = AssetDatabase.LoadAssetAtPath<Material>(LookDevMaterialCreator.SkyMaterialPath),
            Moods = new[]
            {
                AssetDatabase.LoadAssetAtPath<LookDevMood>(LookDevMoodCreator.MoodPath(LookDevMoodCreator.NoonName)),
                AssetDatabase.LoadAssetAtPath<LookDevMood>(LookDevMoodCreator.MoodPath(LookDevMoodCreator.AfternoonName)),
                AssetDatabase.LoadAssetAtPath<LookDevMood>(LookDevMoodCreator.MoodPath(LookDevMoodCreator.OvercastName)),
            },
        };

        internal static Light FindSun()
        {
            var existing = GameObject.Find("Directional Light");
            if (existing != null && existing.TryGetComponent(out Light found))
                return found;

            var go = new GameObject("Sun");
            var created = go.AddComponent<Light>();
            created.type = LightType.Directional;
            return created;
        }

        static List<LookDevPreview.MaterialPair> BuildPairs()
        {
            var pairs = new List<LookDevPreview.MaterialPair>();
            foreach (var original in LookDevMaterialCreator.FindOriginalMaterials())
            {
                var toon = AssetDatabase.LoadAssetAtPath<Material>(LookDevMaterialCreator.ToonPath(original.name));
                if (toon != null)
                    pairs.Add(new LookDevPreview.MaterialPair { original = original, toon = toon });
            }

            foreach (var spec in LookDevMaterialCreator.Greybox)
            {
                var lit = AssetDatabase.LoadAssetAtPath<Material>(LookDevMaterialCreator.LitPath(spec.Name));
                var toon = AssetDatabase.LoadAssetAtPath<Material>(LookDevMaterialCreator.ToonPath(spec.Name));
                if (lit != null && toon != null)
                    pairs.Add(new LookDevPreview.MaterialPair { original = lit, toon = toon });
            }
            return pairs;
        }

        // Swap each slot to its toon copy; use the given team color for the team slot.
        static void ApplyToonMaterials(GameObject root, string teamMaterialName)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null)
                        continue;

                    string baseName = materials[i].name == ArtPaths.TeamColorSlot ? teamMaterialName : materials[i].name;
                    var toon = AssetDatabase.LoadAssetAtPath<Material>(LookDevMaterialCreator.ToonPath(baseName));
                    if (toon != null)
                        materials[i] = toon;
                }
                renderer.sharedMaterials = materials;
            }
        }

        static Material Toon(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>(LookDevMaterialCreator.ToonPath(name));

        static GameObject Prim(PrimitiveType type, string name, Vector3 position, Vector3 scale, string material, Vector3? euler = null, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(euler ?? Vector3.zero);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = Toon(material);
            return go;
        }

        static void BuildGreybox()
        {
            var root = new GameObject("Greybox").transform;
            Prim(PrimitiveType.Plane, "Ground", Vector3.zero, new Vector3(5f, 1f, 5f), "M_LookDev_Grass", null, root);
            Prim(PrimitiveType.Cube, "SandPatch", new Vector3(0f, 0.02f, 3f), new Vector3(7f, 0.04f, 3f), "M_LookDev_Sand", null, root);
            Prim(PrimitiveType.Cube, "Wall", new Vector3(0f, 2f, 14f), new Vector3(20f, 4f, 0.5f), "M_LookDev_Stone", null, root);
            Prim(PrimitiveType.Cube, "Crate", new Vector3(2.2f, 0.75f, 7f), new Vector3(1.5f, 1.5f, 1.5f), "M_LookDev_Wood", new Vector3(0f, 20f, 0f), root);
            Prim(PrimitiveType.Cube, "Crate2", new Vector3(3.8f, 0.5f, 7.5f), new Vector3(1f, 1f, 1f), "M_LookDev_Wood", new Vector3(0f, -15f, 0f), root);
            Prim(PrimitiveType.Cube, "Ramp", new Vector3(-6f, 0.6f, 6f), new Vector3(4f, 0.3f, 6f), "M_LookDev_Wood", new Vector3(-15f, 0f, 0f), root);
            Prim(PrimitiveType.Cylinder, "Tower", new Vector3(8f, 1.5f, 5f), new Vector3(1.8f, 1.5f, 1.8f), "M_LookDev_Blue", null, root);
            Prim(PrimitiveType.Cube, "Platform", new Vector3(-8f, 0.5f, -1f), new Vector3(3f, 1f, 3f), "M_LookDev_Stone", null, root);
        }

        // Build a faceted crystal from rotated cubes on a rock.
        static void BuildCrystal(Vector3 position)
        {
            var root = new GameObject("StonePlaceholder").transform;
            root.position = position;

            Prim(PrimitiveType.Cube, "RockBase", position + new Vector3(0f, 0.25f, 0f), new Vector3(1.6f, 0.5f, 1.6f), "M_LookDev_Stone", new Vector3(0f, 25f, 0f), root);

            Prim(PrimitiveType.Cube, "CrystalMain", position + new Vector3(0f, 1.3f, 0f), new Vector3(0.6f, 1.6f, 0.6f), "M_LookDev_Crystal", new Vector3(8f, 45f, 6f), root);
            Prim(PrimitiveType.Cube, "CrystalSide1", position + new Vector3(0.4f, 0.95f, 0.1f), new Vector3(0.4f, 1.0f, 0.4f), "M_LookDev_Crystal", new Vector3(10f, 20f, -28f), root);
            Prim(PrimitiveType.Cube, "CrystalSide2", position + new Vector3(-0.4f, 0.9f, -0.1f), new Vector3(0.4f, 0.9f, 0.4f), "M_LookDev_Crystal", new Vector3(-12f, 70f, 25f), root);

            foreach (var collider in root.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(collider);

            var lightGo = new GameObject("CrystalGlow");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.position = position + new Vector3(0f, 1.4f, 0f);
            var glow = lightGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(0.3f, 0.9f, 1f);
            glow.intensity = 4f;
            glow.range = 6f;
            glow.shadows = LightShadows.None;
        }

        internal static Transform FindChild(Transform root, string name)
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
