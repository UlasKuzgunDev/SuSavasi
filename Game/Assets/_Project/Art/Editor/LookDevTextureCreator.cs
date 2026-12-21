#if !UNITY_SERVER
using System.IO;
using UnityEditor;
using UnityEngine;
using WaterWar.Client.LookDev;

namespace WaterWar.Art.Editor
{
    // Generate tileable stylized textures for the look-dev scene; keep existing files.
    public static class LookDevTextureCreator
    {
        public const int TextureSize = 512;
        public const string GrassName = "T_LookDev_Grass";
        public const string StoneName = "T_LookDev_Stone";
        public const string WoodName = "T_LookDev_Wood";

        public static string TexturePath(string name) => ArtPaths.LookDevTexturesFolder + "/" + name + ".png";

        [MenuItem("Tools/Art/Create LookDev Textures")]
        static void CreateMenu()
        {
            CreateTextures();
        }

        public static void CreateTextures()
        {
            if (!AssetDatabase.IsValidFolder(ArtPaths.LookDevTexturesFolder))
                AssetDatabase.CreateFolder(ArtPaths.LookDevRoot, "Textures");

            CreateTexture(GrassName, StylizedTextureGenerator.Kind.Grass);
            CreateTexture(StoneName, StylizedTextureGenerator.Kind.Stone);
            CreateTexture(WoodName, StylizedTextureGenerator.Kind.Wood);
            AssetDatabase.SaveAssets();
        }

        static void CreateTexture(string name, StylizedTextureGenerator.Kind kind)
        {
            string assetPath = TexturePath(name);
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath) != null)
            {
                Debug.Log($"Create LookDev Textures: {assetPath} already exists, skipped.");
                return;
            }

            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false, false);
            texture.SetPixels32(StylizedTextureGenerator.Generate(kind, TextureSize));
            byte[] png = texture.EncodeToPNG();
            Object.DestroyImmediate(texture);

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            File.WriteAllBytes(Path.Combine(projectRoot, assetPath), png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

            // Color data: sRGB on, mipmaps for distance, repeat for tiling.
            var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.maxTextureSize = 1024;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.SaveAndReimport();
            Debug.Log($"Created: {assetPath}");
        }
    }
}
#endif
