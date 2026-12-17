using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace WaterWar.Art.Editor
{
    // Replace imported model materials with Art/Materials/<SlotName>.mat in memory.
    // Do not write to the .meta file, so re-imports cannot loop.
    public class ModelMaterialPostprocessor : AssetPostprocessor
    {
        const uint Version = 3;
        static readonly HashSet<string> warnedSlots = new HashSet<string>();

        public override uint GetVersion() => Version;

        void OnPreprocessModel()
        {
            warnedSlots.Clear();
        }

        Material OnAssignMaterialModel(Material material, Renderer renderer)
        {
            if (material == null)
                return null;
            if (!assetPath.StartsWith(ArtPaths.ArtRoot + "/") || assetPath.StartsWith(ArtPaths.MaterialsFolder + "/"))
                return null;
            if (assetPath.StartsWith(ArtPaths.LookDevRoot + "/WaterPistolHQ/") || assetPath.StartsWith(ArtPaths.LookDevRoot + "/CharacterHQ/"))
                return null;  // HQ experiments map their own M_HQ* materials (LookDevPistolHQCreator, LookDevCharacterHQCreator).

            string path = ArtPaths.MaterialPath(material.name);
            // Reimport this model when the .mat is created or changed later.
            context.DependsOnSourceAsset(path);

            var mapped = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mapped != null)
                return mapped;

            if (warnedSlots.Add(material.name))
                Debug.LogWarning($"Material '{material.name}' not found at {path} (model: {assetPath}). Run Tools/Art/Create Materials.");
            return null;
        }
    }
}
