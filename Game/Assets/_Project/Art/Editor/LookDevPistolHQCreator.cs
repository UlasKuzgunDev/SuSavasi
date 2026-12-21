#if !UNITY_SERVER
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace WaterWar.Art.Editor
{
    // Look-dev experiment: build URP Lit materials, team variants and the prefab for the high-quality pistol
    // (ArtSource/LookDev/WaterPistolHQ). Never overwrites existing assets; not used by the game.
    public static class LookDevPistolHQCreator
    {
        public const string Root = ArtPaths.LookDevRoot + "/WaterPistolHQ";
        public const string ModelPath = Root + "/WaterPistolHQ.fbx";
        public const string MaterialsFolder = Root + "/Materials";
        public const string TexturesFolder = Root + "/Textures";
        public const string PrefabPath = Root + "/WaterPistolHQ.prefab";
        public const string BaseColorPath = TexturesFolder + "/HQ_BaseColor.png";
        public const string NormalPath = TexturesFolder + "/HQ_Normal.png";
        public const string MetallicSmoothnessPath = TexturesFolder + "/HQ_MetallicSmoothness.png";
        public const string SlotName = "HQ Pistol Slot";
        public const string PlayerWithHqPistol = "Player_TeamYellow";
        public const string TeamColorSlot = "M_HQ_TeamColor";
        public const string TankSlot = "M_HQ_Lagoon";

        const string MaterialPrefix = "M_HQ_";
        const float TankAlpha = 0.63f;  // Alpha factor from the source glTF (Lagoon material).

        // Team name -> source team material in Art/Materials/Team (colour read from it; fallback used if missing).
        static readonly (string Team, Color Fallback)[] Teams =
        {
            ("Pink", new Color(0.9f, 0.5f, 0.68f)),
            ("Green", new Color(0.3f, 0.65f, 0.4f)),
            ("Yellow", new Color(0.9f, 0.77f, 0.28f)),
        };

        public static string TeamMaterialPath(string team) => MaterialsFolder + "/" + TeamColorSlot + "_" + team + ".mat";

        [MenuItem("Tools/Art/Create HQ Pistol (LookDev)")]
        public static void CreateHqPistol()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null)
            {
                Debug.LogError($"Create HQ Pistol: {ModelPath} not found. Run ArtSource/LookDev/WaterPistolHQ/convert_water_pistol_hq.py first.");
                return;
            }

            if (!ConfigureTextures())
                return;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("Create HQ Pistol: URP Lit shader not found.");
                return;
            }

            if (!AssetDatabase.IsValidFolder(MaterialsFolder))
                AssetDatabase.CreateFolder(Root, "Materials");

            var baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(BaseColorPath);
            var normalMap = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath);
            var metalSmoothMap = AssetDatabase.LoadAssetAtPath<Texture2D>(MetallicSmoothnessPath);

            // One material per slot found in the model, so a renamed source slot is picked up automatically.
            var slotNames = new List<string>();
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(ModelPath))
            {
                if (asset is Material m && m.name.StartsWith(MaterialPrefix))
                    slotNames.Add(m.name);
            }
            if (slotNames.Count == 0)
            {
                Debug.LogError($"Create HQ Pistol: no {MaterialPrefix}* materials found in {ModelPath}. Reimport the model.");
                return;
            }

            int created = 0;
            var remap = new Dictionary<string, Material>();
            foreach (string slot in slotNames)
            {
                string path = MaterialsFolder + "/" + slot + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(shader) { name = slot };
                    ConfigureLit(material, baseMap, normalMap, metalSmoothMap, slot == TankSlot);
                    AssetDatabase.CreateAsset(material, path);
                    created++;
                }
                remap[slot] = material;
            }

            foreach (var (team, fallback) in Teams)
            {
                string path = TeamMaterialPath(team);
                if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
                    continue;
                var variant = new Material(shader) { name = TeamColorSlot + "_" + team };
                ConfigureLit(variant, baseMap, normalMap, metalSmoothMap, false);
                variant.SetColor("_BaseColor", ReadTeamColor(team, fallback));
                AssetDatabase.CreateAsset(variant, path);
                created++;
            }
            AssetDatabase.SaveAssets();

            RemapModelMaterials(remap);
            CreatePrefab(model);
            Debug.Log($"Create HQ Pistol: done ({created} new materials). Prefab: {PrefabPath}");
        }

        [MenuItem("Tools/Art/Place HQ Pistol In Stylized Scene")]
        public static void PlaceInStylizedScene()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                Debug.LogError($"Place HQ Pistol: {PrefabPath} not found. Run Tools/Art/Create HQ Pistol (LookDev) first.");
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(LookDevStylizedSceneCreator.ScenePath) == null)
            {
                Debug.LogWarning($"Place HQ Pistol: {LookDevStylizedSceneCreator.ScenePath} does not exist. Create the stylized look-dev scene first.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var scene = EditorSceneManager.OpenScene(LookDevStylizedSceneCreator.ScenePath, OpenSceneMode.Single);
            var slot = FindInScene(scene, SlotName);
            if (slot == null)
            {
                Debug.LogWarning($"Place HQ Pistol: no object named '{SlotName}' in {LookDevStylizedSceneCreator.ScenePath}. Rebuild the stylized scene (Tools/Art menu) so it creates the slot.");
                return;
            }

            bool changed = false;
            if (slot.Find(prefab.name) == null)
            {
                var onSlot = (GameObject)PrefabUtility.InstantiatePrefab(prefab, slot);
                onSlot.transform.localPosition = Vector3.zero;
                onSlot.transform.localRotation = Quaternion.identity;
                ApplyTeam(onSlot, "Pink");
                changed = true;
            }

            var player = FindInScene(scene, PlayerWithHqPistol);
            var socket = player != null ? FindChild(player, "WeaponSocket") : null;
            if (socket == null)
            {
                Debug.LogWarning($"Place HQ Pistol: '{PlayerWithHqPistol}' or its WeaponSocket not found; only the pedestal pistol was placed.");
            }
            else if (socket.Find(prefab.name) == null)
            {
                // Hide the current pistol on this player so the two do not overlap.
                foreach (Transform child in socket)
                {
                    if (child.name.StartsWith("WaterPistol") && child.gameObject.activeSelf)
                        child.gameObject.SetActive(false);
                }
                var held = (GameObject)PrefabUtility.InstantiatePrefab(prefab, socket);
                held.transform.localPosition = Vector3.zero;
                held.transform.localRotation = Quaternion.identity;
                ApplyTeam(held, "Yellow");
                changed = true;
            }

            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"Place HQ Pistol: placed in {LookDevStylizedSceneCreator.ScenePath}.");
            }
            else
            {
                Debug.Log("Place HQ Pistol: already placed, nothing to do.");
            }
        }

        // Swap every M_HQ_TeamColor slot on the instance for the team variant (Pink, Green, Yellow).
        public static void ApplyTeam(GameObject instance, string team)
        {
            var variant = AssetDatabase.LoadAssetAtPath<Material>(TeamMaterialPath(team));
            if (variant == null)
            {
                Debug.LogWarning($"Team material for '{team}' not found at {TeamMaterialPath(team)}.");
                return;
            }
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                var mats = renderer.sharedMaterials;
                bool swapped = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && mats[i].name == TeamColorSlot)
                    {
                        mats[i] = variant;
                        swapped = true;
                    }
                }
                if (swapped)
                    renderer.sharedMaterials = mats;
            }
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
            return ok;
        }

        static bool ConfigureTexture(string path, TextureImporterType type, bool srgb)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError($"Create HQ Pistol: texture {path} not found. Run convert_water_pistol_hq.py first.");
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

        static void ConfigureLit(Material material, Texture2D baseMap, Texture2D normalMap, Texture2D metalSmoothMap, bool transparent)
        {
            material.SetTexture("_BaseMap", baseMap);
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BumpMap", normalMap);
            material.SetFloat("_BumpScale", 1f);
            material.EnableKeyword("_NORMALMAP");
            material.SetTexture("_MetallicGlossMap", metalSmoothMap);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetFloat("_SmoothnessTextureChannel", 0f);  // Smoothness from the metallic map's alpha.
            material.SetFloat("_Smoothness", 1f);
            material.SetFloat("_Metallic", 1f);
            if (!transparent)
                return;

            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetShaderPassEnabled("ShadowCaster", false);
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetColor("_BaseColor", new Color(1f, 1f, 1f, TankAlpha));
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

        static void CreatePrefab(GameObject model)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
                return;
            // Reload so the prefab sees the remapped materials.
            model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                if (FindChild(instance.transform, "Muzzle") == null)
                {
                    Debug.LogError("Create HQ Pistol: Muzzle child missing in the model; prefab was not created.");
                    return;
                }
                PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        static Transform FindInScene(UnityEngine.SceneManagement.Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == name)
                    return root.transform;
                var found = FindChild(root.transform, name);
                if (found != null)
                    return found;
            }
            return null;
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
