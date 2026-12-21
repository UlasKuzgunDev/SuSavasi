using UnityEditor;
using UnityEngine;

namespace WaterWar.Art.Editor
{
    // Configure character models as Humanoid and loop the Idle and Run clips.
    // Change clip settings here, not in the Inspector: Inspector clip edits are overwritten on reimport.
    public class CharacterImportPostprocessor : AssetPostprocessor
    {
        const uint Version = 5;

        public override uint GetVersion() => Version;

        // The look-dev HQ character shares the rig contract (same bone names), so it gets the same Humanoid setup.
        // CharacterHQ/Animations holds armature-only clips set up by LookDevCharacterHQRunImporter, not character models.
        static bool IsCharacterModel(string path) =>
            path.StartsWith(ArtPaths.CharactersFolder + "/")
            || (path.StartsWith(ArtPaths.LookDevRoot + "/CharacterHQ/") && !path.StartsWith(ArtPaths.LookDevRoot + "/CharacterHQ/Animations/"));

        void OnPreprocessModel()
        {
            if (!IsCharacterModel(assetPath))
                return;

            var importer = (ModelImporter)assetImporter;
            if (importer.animationType != ModelImporterAnimationType.Human)
                importer.animationType = ModelImporterAnimationType.Human;
            if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            if (!importer.importAnimation)
                importer.importAnimation = true;
        }

        void OnPreprocessAnimation()
        {
            if (!IsCharacterModel(assetPath))
                return;

            var importer = (ModelImporter)assetImporter;
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
                clip.loopTime = IsLoopingClip(clip.name);
            importer.clipAnimations = clips;
        }

        // Match "Run" and "Armature|Run" style take names.
        static bool IsLoopingClip(string clipName)
        {
            string name = clipName.Substring(clipName.LastIndexOf('|') + 1);
            return name == "Idle" || name == "Run" || name == "Aim";
        }
    }
}
