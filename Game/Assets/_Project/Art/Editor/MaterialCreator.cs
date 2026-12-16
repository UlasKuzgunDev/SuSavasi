using UnityEditor;
using UnityEngine;

namespace WaterWar.Art.Editor
{
    public static class MaterialCreator
    {
        const float Smoothness = 0.1f;

        enum Result { Created, Skipped, Failed }

        [MenuItem("Tools/Art/Create Materials")]
        static void CreateMaterials()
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
            void Make(string folder, string name, Color color, bool transparent = false)
            {
                switch (CreateIfMissing(shader, folder, name, color, transparent))
                {
                    case Result.Created: created++; break;
                    case Result.Skipped: skipped++; break;
                    default: failed++; break;
                }
            }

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

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
                AssetDatabase.CreateFolder(parent, name);
        }
    }
}
