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
    // Create the stylized look-dev scene; keep an existing one.
    public static class LookDevStylizedSceneCreator
    {
        public const string ScenePath = "Assets/_Project/Scenes/ArtLookDevStylized.unity";
        const string PlayerPath = ArtPaths.CharactersFolder + "/Player/Player.fbx";
        const string PlayerControllerPath = ArtPaths.CharactersFolder + "/Player/AC_PlayerArtTest.controller";
        const string PistolPath = ArtPaths.ArtRoot + "/Weapons/WaterPistol/WaterPistol.fbx";
        const string WeaponSocketName = "WeaponSocket";
        const int StylizedMode = 2;

        [MenuItem("Tools/Art/Create Stylized LookDev Scene")]
        public static void CreateScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                Debug.Log($"Create Stylized LookDev Scene: {ScenePath} already exists, skipped.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            if (AssetDatabase.LoadAssetAtPath<GameObject>(WaterFxCreator.MuzzlePrefabPath) == null)
            {
                Debug.LogError("Create Stylized LookDev Scene: water FX prefabs are missing. Run Tools/Art/Create Water FX first.");
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(HoseCreator.PrefabPath) == null)
            {
                Debug.LogError("Create Stylized LookDev Scene: FX_WaterHose is missing. Run Tools/Art/Create Water Hose first.");
                return;
            }
            if (!LookDevMaterialCreator.CreateMaterials())
                return;
            LookDevMoodCreator.CreateMoods();
            if (!LookDevStylizedCreator.CreateAll())
                return;

            if (!LoadAssets().IsComplete)
            {
                Debug.LogError("Create Stylized LookDev Scene: a required asset is missing. Scene was not created.");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // NewScene unloads unused assets; reload so serialized references are not destroyed objects.
            var assets = LoadAssets();
            if (!assets.IsComplete)
            {
                Debug.LogError("Create Stylized LookDev Scene: an asset could not be reloaded after NewScene. Scene was not saved.");
                return;
            }
            var moods = assets.Moods;

            Light sun = LookDevSceneCreator.FindSun();
            sun.gameObject.name = "Sun";

            var volumeGo = new GameObject("Global Volume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = moods[0].profile;

            var target = new GameObject("OrbitTarget");
            target.transform.position = new Vector3(1.5f, 1f, 0f);

            var camera = Camera.main;
            if (camera != null)
            {
                camera.transform.position = new Vector3(1.5f, 2.8f, -8f);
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
            BuildProps();

            string[] teams = { "M_TeamPink", "M_TeamGreen", "M_TeamYellow" };
            float[] xs = { -3f, -1.5f, 0f };
            float[] yaws = { 150f, 180f, 215f };
            var hosePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HoseCreator.PrefabPath).GetComponent<WaterHose>();
            GameObject firstPlayer = null;
            for (int i = 0; i < teams.Length; i++)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(assets.Player);
                instance.name = "Player_" + teams[i].Substring(2);
                instance.transform.SetPositionAndRotation(new Vector3(xs[i], 0f, 0f), Quaternion.Euler(0f, yaws[i], 0f));

                var animator = instance.GetComponentInChildren<Animator>();
                if (animator != null && assets.Controller != null)
                    animator.runtimeAnimatorController = assets.Controller;

                var socket = LookDevSceneCreator.FindChild(instance.transform, WeaponSocketName);
                if (socket != null)
                {
                    var held = (GameObject)PrefabUtility.InstantiatePrefab(assets.Pistol, socket);
                    held.transform.localPosition = Vector3.zero;
                    held.transform.localRotation = Quaternion.identity;
                }
                else
                {
                    Debug.LogWarning($"{WeaponSocketName} not found on {instance.name}; pistol was not attached.");
                }

                if (WaterHose.Attach(hosePrefab, instance.transform) == null)
                    Debug.LogWarning($"Hose could not be attached to {instance.name}.");

                ApplyStylizedMaterials(instance, teams[i]);
                if (firstPlayer == null)
                    firstPlayer = instance;
            }

            var drips = (GameObject)PrefabUtility.InstantiatePrefab(assets.DripsFx, firstPlayer.transform);
            drips.transform.localPosition = Vector3.zero;
            drips.transform.localRotation = Quaternion.identity;

            var pistolInstance = (GameObject)PrefabUtility.InstantiatePrefab(assets.Pistol);
            pistolInstance.name = "Pistol (current)";
            pistolInstance.transform.position = new Vector3(3.4f, 1.2f, 0f);
            pistolInstance.transform.rotation = Quaternion.Euler(0f, 160f, 0f);
            ApplyStylizedMaterials(pistolInstance, "M_TeamPink");
            Transform muzzle = LookDevSceneCreator.FindChild(pistolInstance.transform, "Muzzle");
            if (muzzle == null)
                Debug.LogWarning("Muzzle child not found on WaterPistol; assign it on WaterFxPreview manually.");

            BuildPedestal("Pedestal (current pistol)", new Vector3(3.4f, 0f, 0f));
            BuildPedestal("Pedestal (HQ pistol)", new Vector3(5.2f, 0f, 0f));
            var slot = new GameObject("HQ Pistol Slot");
            slot.transform.position = new Vector3(5.2f, 1.2f, 0f);
            slot.transform.rotation = Quaternion.Euler(0f, 160f, 0f);

            BuildCrystal(new Vector3(-5.5f, 0f, 3f));

            var fxGo = new GameObject("WaterFxPreview");
            var fx = fxGo.AddComponent<WaterFxPreview>();
            var fxSo = new SerializedObject(fx);
            fxSo.FindProperty("muzzle").objectReferenceValue = muzzle;
            fxSo.FindProperty("muzzlePrefab").objectReferenceValue = assets.MuzzleFx;
            fxSo.FindProperty("projectilePrefab").objectReferenceValue = assets.ProjectileFx;
            fxSo.FindProperty("splashPrefab").objectReferenceValue = assets.SplashFx;
            fxSo.FindProperty("drips").objectReferenceValue = drips.GetComponent<WetnessDrips>();
            fxSo.FindProperty("wetness").floatValue = 0.8f;
            fxSo.ApplyModifiedPropertiesWithoutUndo();

            var previewGo = new GameObject("LookDevPreview");
            var preview = previewGo.AddComponent<LookDevPreview>();
            if (preview == null)
            {
                Debug.LogError("Create Stylized LookDev Scene: could not add LookDevPreview (check the asmdef settings). Scene was not saved.");
                return;
            }
            var so = new SerializedObject(preview);
            so.FindProperty("sun").objectReferenceValue = sun;
            so.FindProperty("volume").objectReferenceValue = volume;
            so.FindProperty("skyMaterial").objectReferenceValue = assets.Sky;
            so.FindProperty("orbitCamera").objectReferenceValue = camera;
            so.FindProperty("target").objectReferenceValue = target.transform;
            so.FindProperty("startMode").intValue = StylizedMode;
            so.FindProperty("distanceRange").vector2Value = new Vector2(2f, 45f);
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
                element.FindPropertyRelative("stylized").objectReferenceValue = pairs[i].stylized;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            var verifyProp = new SerializedObject(preview).FindProperty("moods");
            for (int i = 0; i < moods.Length; i++)
            {
                if (verifyProp.arraySize != moods.Length || verifyProp.GetArrayElementAtIndex(i).objectReferenceValue == null)
                {
                    Debug.LogError($"Create Stylized LookDev Scene: moods[{i}] reference was not serialized. Scene was not saved.");
                    return;
                }
            }

            moods[0].Apply(sun, volume, assets.Sky);
            EditorUtility.SetDirty(assets.Sky);
            AssetDatabase.SaveAssets();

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

            public bool IsComplete
            {
                get
                {
                    if (Player == null || Pistol == null || MuzzleFx == null || ProjectileFx == null || SplashFx == null || DripsFx == null || Sky == null)
                        return false;
                    foreach (var mood in Moods)
                    {
                        if (mood == null)
                            return false;
                    }
                    return true;
                }
            }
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
            Sky = AssetDatabase.LoadAssetAtPath<Material>(LookDevStylizedCreator.SkyMaterialPath),
            Moods = new[]
            {
                AssetDatabase.LoadAssetAtPath<LookDevMood>(LookDevMoodCreator.MoodPath(LookDevMoodCreator.StylizedName)),
                AssetDatabase.LoadAssetAtPath<LookDevMood>(LookDevMoodCreator.MoodPath(LookDevMoodCreator.NoonName)),
                AssetDatabase.LoadAssetAtPath<LookDevMood>(LookDevMoodCreator.MoodPath(LookDevMoodCreator.AfternoonName)),
                AssetDatabase.LoadAssetAtPath<LookDevMood>(LookDevMoodCreator.MoodPath(LookDevMoodCreator.OvercastName)),
            },
        };

        static List<LookDevPreview.MaterialPair> BuildPairs()
        {
            var pairs = new List<LookDevPreview.MaterialPair>();
            foreach (var original in LookDevMaterialCreator.FindOriginalMaterials())
            {
                var stylized = Stylized(original.name);
                if (stylized == null)
                    continue;
                pairs.Add(new LookDevPreview.MaterialPair
                {
                    original = original,
                    toon = AssetDatabase.LoadAssetAtPath<Material>(LookDevMaterialCreator.ToonPath(original.name)),
                    stylized = stylized,
                });
            }

            foreach (var spec in LookDevMaterialCreator.Greybox)
            {
                var lit = AssetDatabase.LoadAssetAtPath<Material>(LookDevMaterialCreator.LitPath(spec.Name));
                var stylized = Stylized(spec.Name);
                if (lit != null && stylized != null)
                {
                    pairs.Add(new LookDevPreview.MaterialPair
                    {
                        original = lit,
                        toon = AssetDatabase.LoadAssetAtPath<Material>(LookDevMaterialCreator.ToonPath(spec.Name)),
                        stylized = stylized,
                    });
                }
            }
            return pairs;
        }

        // Swap each slot to its stylized copy; use the given team color for the team slot.
        static void ApplyStylizedMaterials(GameObject root, string teamMaterialName)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null)
                        continue;

                    string baseName = materials[i].name == ArtPaths.TeamColorSlot ? teamMaterialName : materials[i].name;
                    var stylized = Stylized(baseName);
                    if (stylized != null)
                        materials[i] = stylized;
                }
                renderer.sharedMaterials = materials;
            }
        }

        static Material Stylized(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>(LookDevStylizedCreator.StylizedPath(name));

        static GameObject Prim(PrimitiveType type, string name, Vector3 position, Vector3 scale, string material, Vector3? euler = null, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(euler ?? Vector3.zero);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = Stylized(material);
            return go;
        }

        static void BuildGreybox()
        {
            var root = new GameObject("Greybox").transform;
            Prim(PrimitiveType.Plane, "Ground", Vector3.zero, new Vector3(6f, 1f, 6f), "M_LookDev_Grass", null, root);
            // Hide the horizon edge; fog fades it into the sky.
            Prim(PrimitiveType.Plane, "FarGround", new Vector3(0f, -0.05f, 0f), new Vector3(60f, 1f, 60f), "M_LookDev_Grass", null, root);
            Prim(PrimitiveType.Cube, "SandPatch", new Vector3(0f, 0.02f, 3f), new Vector3(7f, 0.04f, 3f), "M_LookDev_Sand", null, root);
            Prim(PrimitiveType.Cube, "Wall", new Vector3(0f, 2f, 14f), new Vector3(20f, 4f, 0.5f), "M_LookDev_Stone", null, root);
            Prim(PrimitiveType.Cube, "Crate", new Vector3(2.2f, 0.75f, 7f), new Vector3(1.5f, 1.5f, 1.5f), "M_LookDev_Wood", new Vector3(0f, 20f, 0f), root);
            Prim(PrimitiveType.Cube, "Crate2", new Vector3(3.8f, 0.5f, 7.5f), new Vector3(1f, 1f, 1f), "M_LookDev_Wood", new Vector3(0f, -15f, 0f), root);
            Prim(PrimitiveType.Cube, "Ramp", new Vector3(-6f, 0.6f, 6f), new Vector3(4f, 0.3f, 6f), "M_LookDev_Wood", new Vector3(-15f, 0f, 0f), root);
            Prim(PrimitiveType.Cylinder, "Tower", new Vector3(8f, 1.5f, 5f), new Vector3(1.8f, 1.5f, 1.8f), "M_LookDev_Blue", null, root);
            Prim(PrimitiveType.Cube, "Platform", new Vector3(-8f, 0.5f, -1f), new Vector3(3f, 1f, 3f), "M_LookDev_Stone", null, root);
        }

        // Add rocks and simple trees for scale and shadow reading.
        static void BuildProps()
        {
            var root = new GameObject("Props").transform;
            var rocks = new[]
            {
                (new Vector3(-10f, 0.4f, 9f), new Vector3(1.8f, 1.0f, 1.4f), 20f),
                (new Vector3(10.5f, 0.5f, -4f), new Vector3(2.0f, 1.2f, 1.6f), -35f),
                (new Vector3(-12f, 0.3f, -8f), new Vector3(1.4f, 0.8f, 1.2f), 70f),
                (new Vector3(5f, 0.35f, 10f), new Vector3(1.5f, 0.9f, 1.3f), 5f),
                (new Vector3(-3.5f, 0.2f, -5f), new Vector3(0.9f, 0.5f, 0.8f), 50f),
            };
            for (int i = 0; i < rocks.Length; i++)
                Prim(PrimitiveType.Sphere, "Rock" + (i + 1), rocks[i].Item1, rocks[i].Item2, "M_LookDev_Stone", new Vector3(0f, rocks[i].Item3, 0f), root);

            var trees = new[]
            {
                new Vector3(-14f, 0f, 10f),
                new Vector3(12f, 0f, 12f),
                new Vector3(-18f, 0f, -6f),
                new Vector3(16f, 0f, -8f),
            };
            for (int i = 0; i < trees.Length; i++)
            {
                var tree = new GameObject("Tree" + (i + 1)).transform;
                tree.SetParent(root, false);
                tree.position = trees[i];
                Prim(PrimitiveType.Cylinder, "Trunk", trees[i] + new Vector3(0f, 1.5f, 0f), new Vector3(0.45f, 1.5f, 0.45f), "M_LookDev_Wood", null, tree);
                Prim(PrimitiveType.Sphere, "Canopy", trees[i] + new Vector3(0f, 4.2f, 0f), new Vector3(3.4f, 3.0f, 3.4f), "M_LookDev_Grass", null, tree);
            }
        }

        static void BuildPedestal(string name, Vector3 position)
        {
            Prim(PrimitiveType.Cylinder, name, position + new Vector3(0f, 0.5f, 0f), new Vector3(1.0f, 0.5f, 1.0f), "M_LookDev_Stone");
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
    }
}
#endif
