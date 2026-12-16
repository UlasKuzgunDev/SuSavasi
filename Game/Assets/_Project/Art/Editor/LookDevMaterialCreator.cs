#if !UNITY_SERVER
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace WaterWar.Art.Editor
{
    // Create toon copies of project materials and greybox materials.
    // Never overwrite an existing asset; originals are only read.
    public static class LookDevMaterialCreator
    {
        public const string ToonSuffix = "_Toon";
        public const string LitSuffix = "_Lit";
        public const string SkyMaterialPath = ArtPaths.LookDevMaterialsFolder + "/M_LookDevSky.mat";

        public struct GreyboxSpec
        {
            public string Name;
            public Color Color;
            public Color Emission;
        }

        public static readonly GreyboxSpec[] Greybox =
        {
            new GreyboxSpec { Name = "M_LookDev_Grass", Color = new Color(0.45f, 0.78f, 0.30f) },
            new GreyboxSpec { Name = "M_LookDev_Wood", Color = new Color(0.80f, 0.55f, 0.32f) },
            new GreyboxSpec { Name = "M_LookDev_Stone", Color = new Color(0.62f, 0.64f, 0.70f) },
            new GreyboxSpec { Name = "M_LookDev_Sand", Color = new Color(0.95f, 0.85f, 0.55f) },
            new GreyboxSpec { Name = "M_LookDev_Blue", Color = new Color(0.35f, 0.55f, 0.95f) },
            new GreyboxSpec { Name = "M_LookDev_Crystal", Color = new Color(0.35f, 0.90f, 1.00f), Emission = new Color(0.10f, 0.90f, 1.20f) },
        };

        public static string ToonPath(string baseName) => ArtPaths.LookDevMaterialsFolder + "/" + baseName + ToonSuffix + ".mat";
        public static string LitPath(string baseName) => ArtPaths.LookDevMaterialsFolder + "/" + baseName + LitSuffix + ".mat";

        [MenuItem("Tools/Art/Create LookDev Materials")]
        static void CreateMenu()
        {
            CreateMaterials();
        }

        public static bool CreateMaterials()
        {
            var toonShader = AssetDatabase.LoadAssetAtPath<Shader>(ArtPaths.LookDevShaderPath);
            var litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (toonShader == null || litShader == null)
            {
                Debug.LogError("Create LookDev Materials: toon shader or URP Lit shader not found. Check the console for shader compile errors.");
                return false;
            }

            EnsureFolder(ArtPaths.LookDevRoot, "Materials");

            int created = 0, skipped = 0;
            foreach (var original in FindOriginalMaterials())
            {
                string path = ToonPath(original.name);
                if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
                {
                    skipped++;
                    continue;
                }

                var toon = new Material(toonShader);
                if (original.HasProperty("_BaseColor"))
                {
                    Color color = original.GetColor("_BaseColor");
                    color.a = 1f;
                    toon.SetColor("_BaseColor", color);
                }
                if (original.HasProperty("_BaseMap"))
                    toon.SetTexture("_BaseMap", original.GetTexture("_BaseMap"));

                AssetDatabase.CreateAsset(toon, path);
                created++;
            }

            foreach (var spec in Greybox)
            {
                if (AssetDatabase.LoadAssetAtPath<Material>(ToonPath(spec.Name)) == null)
                {
                    var toon = new Material(toonShader);
                    toon.SetColor("_BaseColor", spec.Color);
                    if (spec.Emission.maxColorComponent > 0f)
                        toon.SetColor("_EmissionColor", spec.Emission);
                    AssetDatabase.CreateAsset(toon, ToonPath(spec.Name));
                    created++;
                }
                else
                {
                    skipped++;
                }

                if (AssetDatabase.LoadAssetAtPath<Material>(LitPath(spec.Name)) == null)
                {
                    var lit = new Material(litShader);
                    lit.SetColor("_BaseColor", spec.Color);
                    lit.SetFloat("_Smoothness", 0.1f);
                    lit.SetFloat("_Metallic", 0f);
                    if (spec.Emission.maxColorComponent > 0f)
                    {
                        lit.EnableKeyword("_EMISSION");
                        lit.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
                        lit.SetColor("_EmissionColor", spec.Emission);
                    }
                    AssetDatabase.CreateAsset(lit, LitPath(spec.Name));
                    created++;
                }
                else
                {
                    skipped++;
                }
            }

            if (AssetDatabase.LoadAssetAtPath<Material>(SkyMaterialPath) == null)
            {
                var skyShader = Shader.Find("Skybox/Procedural");
                if (skyShader != null)
                {
                    AssetDatabase.CreateAsset(new Material(skyShader), SkyMaterialPath);
                    created++;
                }
                else
                {
                    Debug.LogWarning("Skybox/Procedural shader not found; sky material was not created.");
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"Create LookDev Materials: {created} created, {skipped} skipped.");
            return true;
        }

        public static List<Material> FindOriginalMaterials()
        {
            var result = new List<Material>();
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { ArtPaths.MaterialsFolder }))
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (material != null && material.name.StartsWith("M_"))
                    result.Add(material);
            }
            return result;
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
                AssetDatabase.CreateFolder(parent, name);
        }
    }
}
#endif
