using UnityEditor;
using UnityEngine;

namespace WaterWar.Art.Editor
{
    public static class MaterialCreator
    {
        const float Smoothness = 0.1f;

        enum Result { Created, Skipped, Failed }

        public const string StarShaderName = "WaterWar/StoneStar";

        [MenuItem("Tools/Art/Create Materials")]
        public static void CreateMaterials()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("URP Lit shader not found. No materials were created.");
                return;
            }

            EnsureFolder(ArtPaths.ArtRoot, "Materials");
            EnsureFolder(ArtPaths.MaterialsFolder, "Team");

            int created = 0, skipped = 0, failed = 0;
            void Count(Result result)
            {
                switch (result)
                {
                    case Result.Created: created++; break;
                    case Result.Skipped: skipped++; break;
                    default: failed++; break;
                }
            }
            void Make(string folder, string name, Color color, bool transparent = false) =>
                Count(CreateIfMissing(shader, folder, name, color, transparent));
            bool newTank = AssetDatabase.LoadAssetAtPath<Material>(ArtPaths.MaterialPath("M_DepotTank")) == null;

            Make(ArtPaths.MaterialsFolder, ArtPaths.TeamColorSlot, new Color(0.80f, 0.80f, 0.80f));
            Make(ArtPaths.MaterialsFolder, "M_Skin", new Color(0.78f, 0.66f, 0.56f));
            Make(ArtPaths.MaterialsFolder, "M_Clothing", new Color(0.21f, 0.22f, 0.24f));
            Make(ArtPaths.MaterialsFolder, "M_Eyes", Color.black);
            Make(ArtPaths.MaterialsFolder, "M_BackpackTank", new Color(0.70f, 0.92f, 0.95f, 0.5f), true);
            Make(ArtPaths.MaterialsFolder, "M_PistolTank", new Color(0.70f, 0.92f, 0.95f, 0.5f), true);
            Make(ArtPaths.MaterialsFolder, "M_PistolCap", new Color(0.85f, 0.85f, 0.85f));
            Make(ArtPaths.MaterialsFolder, "M_PistolDetail", new Color(0.25f, 0.25f, 0.27f));

            Make(ArtPaths.TeamMaterialsFolder, "M_TeamWhite", new Color(0.93f, 0.93f, 0.90f));
            Make(ArtPaths.TeamMaterialsFolder, "M_TeamPink", new Color(0.90f, 0.50f, 0.68f));
            Make(ArtPaths.TeamMaterialsFolder, "M_TeamGreen", new Color(0.30f, 0.65f, 0.40f));
            Make(ArtPaths.TeamMaterialsFolder, "M_TeamRed", new Color(0.72f, 0.20f, 0.18f));
            Make(ArtPaths.TeamMaterialsFolder, "M_TeamYellow", new Color(0.90f, 0.77f, 0.28f));

            // Stone and depot (A6).
            Make(ArtPaths.MaterialsFolder, "M_StoneRock", new Color(0.17f, 0.12f, 0.32f));
            Make(ArtPaths.MaterialsFolder, "M_StoneRing", new Color(0.29f, 0.21f, 0.47f));
            Make(ArtPaths.MaterialsFolder, "M_StoneCrack", new Color(0.09f, 0.08f, 0.13f));
            Make(ArtPaths.MaterialsFolder, "M_DepotFrame", new Color(0.50f, 0.53f, 0.58f));
            Make(ArtPaths.MaterialsFolder, "M_DepotTank", new Color(0.80f, 0.93f, 0.96f, 0.16f), true);
            Make(ArtPaths.MaterialsFolder, "M_DepotWater", new Color(0.08f, 0.66f, 0.86f, 0.90f), true);
            // Draw the glass after the water inside it.
            if (newTank && AssetDatabase.LoadAssetAtPath<Material>(ArtPaths.MaterialPath("M_DepotTank")) is Material tank)
            {
                tank.SetFloat("_QueueOffset", 10f);
                tank.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 10;
                EditorUtility.SetDirty(tank);
            }

            var star = Shader.Find(StarShaderName);
            if (star == null)
            {
                Debug.LogError($"Shader '{StarShaderName}' not found. The stone glow materials were not created.");
                failed++;
            }
            else
            {
                Count(CreateGlowIfMissing(star, "M_StoneStar", 1f, 2.4f, 0.5f, 0.7f, 1f));
                Count(CreateGlowIfMissing(star, "M_StoneGlow", 0f, 0f, 0.25f, 0.35f, 0f));
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"Create Materials: {created} created, {skipped} skipped, {failed} failed.");
        }

        static Result CreateIfMissing(Shader shader, string folder, string name, Color color, bool transparent)
        {
            string path = folder + "/" + name + ".mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
                return Result.Skipped;

            var material = new Material(shader);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", Smoothness);
            material.SetFloat("_Metallic", 0f);
            if (transparent)
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                BaseShaderGUI.SetupMaterialBlendMode(material);
            }

            try
            {
                AssetDatabase.CreateAsset(material, path);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Failed to create {path}: {e.Message}");
                return Result.Failed;
            }

            Debug.Log($"Created: {path}");
            return Result.Created;
        }

        static Result CreateGlowIfMissing(Shader shader, string name, float swirl, float specks, float fresnel, float contrast, float core)
        {
            string path = ArtPaths.MaterialPath(name);
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
                return Result.Skipped;

            var material = new Material(shader);
            material.SetFloat("_SwirlStrength", swirl);
            material.SetFloat("_SpeckStrength", specks);
            material.SetFloat("_Fresnel", fresnel);
            material.SetFloat("_ShadeContrast", contrast);
            material.SetFloat("_CoreStrength", core);
            try
            {
                AssetDatabase.CreateAsset(material, path);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Failed to create {path}: {e.Message}");
                return Result.Failed;
            }

            Debug.Log($"Created: {path}");
            return Result.Created;
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
                AssetDatabase.CreateFolder(parent, name);
        }
    }
}
