#if !UNITY_SERVER
using UnityEditor;
using UnityEngine;

namespace WaterWar.Art.Editor
{
    // Create stylized look-dev textures, materials and the sky material; never overwrite existing assets.
    public static class LookDevStylizedCreator
    {
        public const string StylizedSuffix = "_Stylized";
        public const string SkyMaterialPath = ArtPaths.LookDevMaterialsFolder + "/M_LookDevSkyStylized.mat";

        struct Look
        {
            public float Smoothness, SpecIntensity, RimIntensity;
            public string Texture;
            public float WorldScale, Macro;
        }

        public static string StylizedPath(string baseName) => ArtPaths.LookDevMaterialsFolder + "/" + baseName + StylizedSuffix + ".mat";

        [MenuItem("Tools/Art/Create LookDev Stylized Assets")]
        static void CreateMenu()
        {
            CreateAll();
        }

        public static bool CreateAll()
        {
            LookDevTextureCreator.CreateTextures();
            return CreateMaterials();
        }

        public static bool CreateMaterials()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ArtPaths.LookDevStylizedShaderPath);
            var skyShader = AssetDatabase.LoadAssetAtPath<Shader>(ArtPaths.LookDevSkyShaderPath);
            if (shader == null || skyShader == null)
            {
                Debug.LogError("Create LookDev Stylized Assets: stylized or sky shader not found. Check the console for shader compile errors.");
                return false;
            }

            if (!AssetDatabase.IsValidFolder(ArtPaths.LookDevMaterialsFolder))
                AssetDatabase.CreateFolder(ArtPaths.LookDevRoot, "Materials");

            int created = 0, skipped = 0;
            foreach (var original in LookDevMaterialCreator.FindOriginalMaterials())
            {
                string path = StylizedPath(original.name);
                if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
                {
                    skipped++;
                    continue;
                }

                var material = new Material(shader);
                if (original.HasProperty("_BaseColor"))
                {
                    Color color = original.GetColor("_BaseColor");
                    color.a = 1f;
                    material.SetColor("_BaseColor", color);
                }
                if (original.HasProperty("_BaseMap"))
                    material.SetTexture("_BaseMap", original.GetTexture("_BaseMap"));
                if (original.IsKeywordEnabled("_EMISSION") && original.HasProperty("_EmissionColor"))
                    material.SetColor("_EmissionColor", original.GetColor("_EmissionColor"));

                ApplyLook(material, CharacterLook(original.name));
                AssetDatabase.CreateAsset(material, path);
                created++;
            }

            foreach (var spec in LookDevMaterialCreator.Greybox)
            {
                string path = StylizedPath(spec.Name);
                if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
                {
                    skipped++;
                    continue;
                }

                var material = new Material(shader);
                material.SetColor("_BaseColor", spec.Color);
                if (spec.Emission.maxColorComponent > 0f)
                    material.SetColor("_EmissionColor", spec.Emission);

                Look look = GreyboxLook(spec.Name);
                if (look.Texture != null)
                {
                    var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(LookDevTextureCreator.TexturePath(look.Texture));
                    if (texture != null)
                    {
                        material.SetTexture("_BaseMap", texture);
                        material.SetColor("_BaseColor", Color.white);
                        material.SetFloat("_WorldUV", 1f);
                        material.SetFloat("_WorldUVScale", look.WorldScale);
                        material.SetFloat("_MacroVariation", look.Macro);
                        material.EnableKeyword("_WORLDUV");
                    }
                    else
                    {
                        Debug.LogWarning($"Texture {look.Texture} not found; {spec.Name} uses a flat color.");
                    }
                }

                ApplyLook(material, look);
                AssetDatabase.CreateAsset(material, path);
                created++;
            }

            if (AssetDatabase.LoadAssetAtPath<Material>(SkyMaterialPath) == null)
            {
                AssetDatabase.CreateAsset(new Material(skyShader), SkyMaterialPath);
                created++;
            }
            else
            {
                skipped++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"Create LookDev Stylized Assets: {created} created, {skipped} skipped.");
            return true;
        }

        static void ApplyLook(Material material, Look look)
        {
            material.SetFloat("_Smoothness", look.Smoothness);
            material.SetFloat("_SpecIntensity", look.SpecIntensity);
            material.SetFloat("_RimIntensity", look.RimIntensity);
        }

        static Look CharacterLook(string name)
        {
            if (name.StartsWith("M_Team"))
                return new Look { Smoothness = 0.45f, SpecIntensity = 0.6f, RimIntensity = 0.3f };

            switch (name)
            {
                case "M_Eyes":
                    return new Look { Smoothness = 0.9f, SpecIntensity = 1.0f, RimIntensity = 0.1f };
                case "M_Skin":
                    return new Look { Smoothness = 0.25f, SpecIntensity = 0.3f, RimIntensity = 0.3f };
                case "M_Hose":
                    return new Look { Smoothness = 0.4f, SpecIntensity = 0.5f, RimIntensity = 0.2f };
                case "M_PistolTank":
                case "M_PistolCap":
                case "M_PistolDetail":
                case "M_BackpackTank":
                    return new Look { Smoothness = 0.6f, SpecIntensity = 0.8f, RimIntensity = 0.3f };
                default:
                    return new Look { Smoothness = 0.2f, SpecIntensity = 0.3f, RimIntensity = 0.25f };
            }
        }

        static Look GreyboxLook(string name)
        {
            switch (name)
            {
                case "M_LookDev_Grass":
                    return new Look { Smoothness = 0.1f, SpecIntensity = 0.1f, RimIntensity = 0.05f, Texture = LookDevTextureCreator.GrassName, WorldScale = 0.16f, Macro = 0.8f };
                case "M_LookDev_Stone":
                    return new Look { Smoothness = 0.25f, SpecIntensity = 0.3f, RimIntensity = 0.2f, Texture = LookDevTextureCreator.StoneName, WorldScale = 0.4f, Macro = 0.35f };
                case "M_LookDev_Wood":
                    return new Look { Smoothness = 0.3f, SpecIntensity = 0.3f, RimIntensity = 0.2f, Texture = LookDevTextureCreator.WoodName, WorldScale = 0.5f, Macro = 0.4f };
                case "M_LookDev_Crystal":
                    return new Look { Smoothness = 0.9f, SpecIntensity = 1.2f, RimIntensity = 0.8f };
                case "M_LookDev_Blue":
                    return new Look { Smoothness = 0.5f, SpecIntensity = 0.6f, RimIntensity = 0.3f };
                default:
                    return new Look { Smoothness = 0.15f, SpecIntensity = 0.15f, RimIntensity = 0.15f };
            }
        }
    }
}
#endif
