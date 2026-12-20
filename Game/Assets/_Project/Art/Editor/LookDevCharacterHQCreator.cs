#if !UNITY_SERVER
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using WaterWar.Client.Effects;

namespace WaterWar.Art.Editor
{
    // Look-dev experiment: materials, prefab and scene placement for the high-quality character
    // (ArtSource/LookDev/CharacterHQ, built by build_character_hq.py). Never overwrites existing assets; not used by the game.
    public static class LookDevCharacterHQCreator
    {
        public const string Root = ArtPaths.LookDevRoot + "/CharacterHQ";
        public const string ModelPath = Root + "/SplashKid.fbx";
        public const string TexturesFolder = Root + "/Textures";
        public const string MaterialsFolder = Root + "/Materials";
        public const string PrefabPath = Root + "/SplashKid.prefab";
        public const string BaseColorPath = TexturesFolder + "/HQChar_BaseColor.png";
        public const string NormalPath = TexturesFolder + "/HQChar_Normal.png";
        public const string MetallicSmoothnessPath = TexturesFolder + "/HQChar_MetallicSmoothness.png";
        public const string TeamMaskPath = TexturesFolder + "/HQChar_TeamMask_Roughness_Metallic.png";  // R = team mask.
        public const string OutfitSlot = "M_HQChar_Outfit";
        public const string AquaSlot = "M_HQChar_Aqua";
        // The pose lock needs the RunBlend parameter and the Aim layer of the gameplay controller.
        public const string ControllerPath = "Assets/_Project/Animations/Player/AC_Player.controller";
        public const string ScenesRootName = "HQ Characters";
        public const string WeaponSocketName = "WeaponSocket";

        // Uniform scale applied to the HQ pistol instance held by the HQ characters (the prefab itself stays unscaled).
        public const float HeldPistolScale = 1.3f;
        // Held pistol transform in WeaponSocket space (meters), derived by LookDevCharacterHQGripMeasure (sampled identical in Idle, Run and Aim):
        // - pistol handle axis (prefab space, bottom to top, between the bottom cap and the body): (0, 0.941, 0.339), handle centre (0, -0.0625, -0.002);
        // - fist: the Middle/Ring/Little curl-plane normal is (-0.200, 0.973, 0.118) in socket space, the finger loops centre on (-0.004, -0.029, 0.016);
        // - rotation stays identity (barrel along the hand forward +Z; mapping the handle axis onto the curl-plane axis pitched the barrel up); position = handle centre onto loop centre (-0.004, 0.052, 0.019) shifted 0.4 cm toward -X (1.5 cm put the handle outside the fist in the Run up frame).
        public static readonly Vector3 HeldPistolOffset = new Vector3(-0.008f, 0.052f, 0.019f);
        public static readonly Quaternion HeldPistolRotation = Quaternion.identity;

        static readonly string[] Teams = { "Pink", "Green", "Yellow" };
        static readonly Color[] TeamFallbacks = { new Color(0.9f, 0.5f, 0.68f), new Color(0.3f, 0.65f, 0.4f), new Color(0.9f, 0.77f, 0.28f) };
        static readonly HosePosePreview.Pose[] TeamPoses = { HosePosePreview.Pose.Idle, HosePosePreview.Pose.Run, HosePosePreview.Pose.Aim };
        static readonly Vector3[] Positions = { new Vector3(7.5f, 0f, 0f), new Vector3(9.7f, 0f, 0f), new Vector3(11.9f, 0f, 0f) };
        static readonly float[] Yaws = { 165f, 180f, 195f };

        public static string OutfitMaterialPath(string team) => MaterialsFolder + "/" + OutfitSlot + (team == null ? "" : "_" + team) + ".mat";

        [MenuItem("Tools/Art/Create HQ Character (LookDev)")]
        public static void CreateHqCharacter()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) == null)
            {
                Debug.LogError($"Create HQ Character: {ModelPath} not found. Run ArtSource/LookDev/CharacterHQ/build_character_hq.py first.");
                return;
            }
            if (!ConfigureTextures())
                return;
            EnsureHumanoid();

            var stylized = Shader.Find("WaterWar/LookDevStylized");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (stylized == null || lit == null)
            {
                Debug.LogError("Create HQ Character: LookDevStylized or URP Lit shader not found.");
                return;
            }
            if (!AssetDatabase.IsValidFolder(MaterialsFolder))
                AssetDatabase.CreateFolder(Root, "Materials");

            var baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(BaseColorPath);
            var normalMap = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath);
            var smoothMap = AssetDatabase.LoadAssetAtPath<Texture2D>(MetallicSmoothnessPath);
            var maskMap = AssetDatabase.LoadAssetAtPath<Texture2D>(TeamMaskPath);

            int created = 0;
            // Base outfit material (white team color) is what the model maps to; scene instances swap in a team variant.
            created += EnsureOutfit(stylized, null, Color.white, baseMap, normalMap, smoothMap, maskMap);
            for (int i = 0; i < Teams.Length; i++)
                created += EnsureOutfit(stylized, Teams[i], ReadTeamColor(Teams[i], TeamFallbacks[i]), baseMap, normalMap, smoothMap, maskMap);

            string aquaPath = MaterialsFolder + "/" + AquaSlot + ".mat";
            var aqua = AssetDatabase.LoadAssetAtPath<Material>(aquaPath);
            if (aqua == null)
            {
                aqua = new Material(lit) { name = AquaSlot };
                ConfigureAqua(aqua, baseMap, normalMap);
                AssetDatabase.CreateAsset(aqua, aquaPath);
                created++;
            }
            AssetDatabase.SaveAssets();

            RemapModelMaterials(new Dictionary<string, Material>
            {
                { OutfitSlot, AssetDatabase.LoadAssetAtPath<Material>(OutfitMaterialPath(null)) },
                { AquaSlot, aqua },
            });
            CreatePrefab();
            Debug.Log($"Create HQ Character: done ({created} new materials). {DescribeAvatar()}");
        }

        [MenuItem("Tools/Art/Place HQ Characters In Stylized Scene")]
        public static void PlaceInStylizedScene()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var pistol = AssetDatabase.LoadAssetAtPath<GameObject>(LookDevPistolHQCreator.PrefabPath);
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(LookDevCharacterHQGripCreator.ControllerPath)
                ?? AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            if (prefab == null || pistol == null || controller == null)
            {
                Debug.LogError("Place HQ Characters: needs SplashKid.prefab (Tools/Art/Create HQ Character), the HQ pistol prefab (Tools/Art/Create HQ Pistol) and AC_PlayerArtTest.");
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(LookDevStylizedSceneCreator.ScenePath) == null)
            {
                Debug.LogWarning($"Place HQ Characters: {LookDevStylizedSceneCreator.ScenePath} does not exist. Create the stylized look-dev scene first.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var scene = EditorSceneManager.OpenScene(LookDevStylizedSceneCreator.ScenePath, OpenSceneMode.Single);
            var root = FindRoot(scene, ScenesRootName);
            bool changed = false;
            if (root == null)
            {
                root = new GameObject(ScenesRootName);
                changed = true;
            }

            for (int i = 0; i < Teams.Length; i++)
            {
                string name = "SplashKid_" + Teams[i];
                var existing = root.transform.Find(name);
                if (existing != null)
                {
                    // Already placed: only keep the controller current (AC_PlayerHQ adds the finger grip layer).
                    var existingSocket = FindChild(existing, WeaponSocketName);
                    if (existingSocket != null && existingSocket.childCount > 0 && (existingSocket.GetChild(0).localPosition != HeldPistolOffset || existingSocket.GetChild(0).localRotation != HeldPistolRotation))
                    {
                        existingSocket.GetChild(0).localPosition = HeldPistolOffset;
                        existingSocket.GetChild(0).localRotation = HeldPistolRotation;
                        changed = true;
                    }
                    var existingAnimator = existing.GetComponentInChildren<Animator>();
                    if (existingAnimator != null && existingAnimator.runtimeAnimatorController != controller)
                    {
                        existingAnimator.runtimeAnimatorController = controller;
                        changed = true;
                    }
                    continue;
                }

                var instance = InstantiateKid(root.transform, name, Teams[i], Positions[i], Yaws[i], prefab, pistol, controller);
                if (instance == null)
                    return;
                var animator = instance.GetComponentInChildren<Animator>();
                var preview = instance.AddComponent<HosePosePreview>();
                var so = new SerializedObject(preview);
                so.FindProperty("pose").enumValueIndex = (int)TeamPoses[i];
                so.FindProperty("animator").objectReferenceValue = animator;
                so.ApplyModifiedPropertiesWithoutUndo();
                changed = true;
            }

            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"Place HQ Characters: placed in {LookDevStylizedSceneCreator.ScenePath}.");
            }
            else
            {
                Debug.Log("Place HQ Characters: already placed, nothing to do.");
            }
        }

        // Shared by every placed kid: prefab instance, team outfit, controller, and the HQ pistol held in the WeaponSocket. Returns null (and logs) on failure.
        public static GameObject InstantiateKid(Transform parent, string name, string team, Vector3 position, float yaw, GameObject prefab, GameObject pistol, RuntimeAnimatorController controller)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = name;
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            ApplyTeam(instance, team);

            var animator = instance.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;  // Edit-mode capture does not update culled animators.
            animator.applyRootMotion = false;

            var socket = FindChild(instance.transform, WeaponSocketName);
            if (socket == null)
            {
                Debug.LogError($"Place HQ Characters: {WeaponSocketName} not found on {name}. Scene was not saved.");
                Object.DestroyImmediate(instance);
                return null;
            }
            var held = (GameObject)PrefabUtility.InstantiatePrefab(pistol, socket);
            held.transform.localPosition = HeldPistolOffset;
            held.transform.localRotation = HeldPistolRotation;
            held.transform.localScale = Vector3.one * HeldPistolScale;
            LookDevPistolHQCreator.ApplyTeam(held, team);
            return instance;
        }

        // Swap the base outfit slot on the instance for the team variant (Pink, Green, Yellow).
        public static void ApplyTeam(GameObject instance, string team)
        {
            var variant = AssetDatabase.LoadAssetAtPath<Material>(OutfitMaterialPath(team));
            if (variant == null)
            {
                Debug.LogWarning($"Team material for '{team}' not found at {OutfitMaterialPath(team)}.");
                return;
            }
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                var mats = renderer.sharedMaterials;
                bool swapped = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && mats[i].name == OutfitSlot)
                    {
                        mats[i] = variant;
                        swapped = true;
                    }
                }
                if (swapped)
                    renderer.sharedMaterials = mats;
            }
        }

        // Describe the imported avatar: human flag, validity and the mapped human bones.
        public static string DescribeAvatar()
        {
            var sb = new StringBuilder();
            Avatar avatar = LoadAvatar();
            if (avatar == null)
                return "Avatar: none (model is not Humanoid).";
            sb.Append($"Avatar: isValid={avatar.isValid} isHuman={avatar.isHuman}");
            if (avatar.isHuman)
            {
                var bones = avatar.humanDescription.human;
                sb.Append($" mapped={bones.Length}:");
                foreach (var bone in bones)
                    sb.Append($" {bone.humanName}={bone.boneName}");
            }
            return sb.ToString();
        }

        public static Avatar LoadAvatar()
        {
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(ModelPath))
            {
                if (asset is Avatar avatar)
                    return avatar;
            }
            return null;
        }

        [MenuItem("Tools/Art/Report HQ Character Avatar")]
        public static void ReportAvatar() => Debug.Log("HQ Character: " + DescribeAvatar());

        static int EnsureOutfit(Shader shader, string team, Color teamColor, Texture2D baseMap, Texture2D normalMap, Texture2D smoothMap, Texture2D maskMap)
        {
            string path = OutfitMaterialPath(team);
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
                return 0;
            var material = new Material(shader) { name = OutfitSlot + (team == null ? "" : "_" + team) };
            material.SetTexture("_BaseMap", baseMap);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_UseNormalMap", 1f);
            material.EnableKeyword("_NORMALMAP");
            material.SetTexture("_BumpMap", normalMap);
            material.SetFloat("_UseSmoothnessMap", 1f);
            material.EnableKeyword("_SMOOTHNESSMAP");
            material.SetTexture("_SmoothnessMap", smoothMap);
            material.SetFloat("_SmoothnessFromAlpha", 1f);
            material.SetFloat("_Smoothness", 0.7f);
            material.SetFloat("_SpecIntensity", 0.45f);
            material.SetFloat("_RimIntensity", 0.3f);
            material.SetFloat("_UseTeamMask", 1f);
            material.EnableKeyword("_TEAMMASK");
            material.SetTexture("_TeamMaskMap", maskMap);
            material.SetColor("_TeamColor", teamColor);
            AssetDatabase.CreateAsset(material, path);
            return 1;
        }

        static void ConfigureAqua(Material material, Texture2D baseMap, Texture2D normalMap)
        {
            material.SetTexture("_BaseMap", baseMap);   // Water alpha lives in the base color texture.
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BumpMap", normalMap);
            material.EnableKeyword("_NORMALMAP");
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.85f);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetShaderPassEnabled("ShadowCaster", false);
            material.renderQueue = (int)RenderQueue.Transparent;
        }

        static Color ReadTeamColor(string team, Color fallback)
        {
            var source = AssetDatabase.LoadAssetAtPath<Material>(ArtPaths.TeamMaterialsFolder + "/M_Team" + team + ".mat");
            if (source != null && source.HasProperty("_BaseColor"))
            {
                Color color = source.GetColor("_BaseColor");
                color.a = 1f;
                return color;
            }
            return fallback;
        }

        static bool ConfigureTextures()
        {
            bool ok = true;
            ok &= ConfigureTexture(BaseColorPath, TextureImporterType.Default, true);
            ok &= ConfigureTexture(NormalPath, TextureImporterType.NormalMap, false);
            ok &= ConfigureTexture(MetallicSmoothnessPath, TextureImporterType.Default, false);
            ok &= ConfigureTexture(TeamMaskPath, TextureImporterType.Default, false);
            return ok;
        }

        static bool ConfigureTexture(string path, TextureImporterType type, bool srgb)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError($"Create HQ Character: texture {path} not found. Run build_character_hq.py first.");
                return false;
            }
            if (importer.textureType == type && importer.sRGBTexture == srgb
                && importer.alphaSource == TextureImporterAlphaSource.FromInput && importer.mipmapEnabled)
                return true;
            importer.textureType = type;
            importer.sRGBTexture = srgb;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();
            return true;
        }

        // The postprocessor sets Humanoid on first import; repair a model that was imported before it existed.
        public static void EnsureHumanoid()
        {
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null)
                return;
            if (importer.animationType != ModelImporterAnimationType.Human
                || importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.SaveAndReimport();
            }
            EnsureFingerMapping(importer);
        }

        // Unity's automatic mapping can skip the finger bones; map the 30 finger bones by name (e.g. "LeftThumbProximal").
        public static void EnsureFingerMapping(ModelImporter importer)
        {
            var avatar = LoadAvatar();
            var description = avatar != null ? avatar.humanDescription : importer.humanDescription;
            var human = new List<HumanBone>(description.human);
            var mapped = new HashSet<string>();
            foreach (var bone in human)
                mapped.Add(bone.humanName);

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var skeleton = new List<SkeletonBone>(description.skeleton);
            var skeletonNames = new HashSet<string>();
            foreach (var bone in skeleton)
                skeletonNames.Add(bone.name);

            bool added = false;
            foreach (string humanName in HumanTrait.BoneName)
            {
                if (!humanName.Contains("Thumb") && !humanName.Contains("Index") && !humanName.Contains("Middle")
                    && !humanName.Contains("Ring") && !humanName.Contains("Little"))
                    continue;
                if (mapped.Contains(humanName))
                    continue;
                string boneName = humanName.Replace(" ", "");  // "Left Thumb Proximal" -> "LeftThumbProximal".
                var transform = model != null ? FindChild(model.transform, boneName) : null;
                if (transform == null)
                    continue;
                // The automatic avatar skeleton omits unmapped bones; add the finger transforms by hand.
                if (skeletonNames.Add(boneName))
                {
                    skeleton.Add(new SkeletonBone
                    {
                        name = boneName,
                        position = transform.localPosition,
                        rotation = transform.localRotation,
                        scale = transform.localScale,
                    });
                }
                var humanBone = new HumanBone { humanName = humanName, boneName = boneName };
                humanBone.limit.useDefaultValues = true;
                human.Add(humanBone);
                added = true;
            }
            if (!added)
                return;
            description.human = human.ToArray();
            description.skeleton = skeleton.ToArray();
            importer.humanDescription = description;
            importer.SaveAndReimport();
        }

        static void RemapModelMaterials(Dictionary<string, Material> remap)
        {
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null)
                return;
            var existing = importer.GetExternalObjectMap();
            bool changed = false;
            foreach (var pair in remap)
            {
                bool already = false;
                foreach (var entry in existing)
                {
                    if (entry.Key.type == typeof(Material) && entry.Key.name == pair.Key && entry.Value == pair.Value)
                    {
                        already = true;
                        break;
                    }
                }
                if (already)
                    continue;
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key), pair.Value);
                changed = true;
            }
            if (changed)
                importer.SaveAndReimport();
        }

        static void CreatePrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
                return;
            // Reload so the prefab sees the remapped materials.
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                if (FindChild(instance.transform, WeaponSocketName) == null)
                {
                    Debug.LogError($"Create HQ Character: {WeaponSocketName} missing in the model; prefab was not created.");
                    return;
                }
                var animator = instance.GetComponent<Animator>();
                var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
                if (animator != null && controller != null)
                    animator.runtimeAnimatorController = controller;
                PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        public static GameObject FindRoot(UnityEngine.SceneManagement.Scene scene, string name)
        {
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name == name)
                    return go;
            }
            return null;
        }

        public static Transform FindChild(Transform root, string name)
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
