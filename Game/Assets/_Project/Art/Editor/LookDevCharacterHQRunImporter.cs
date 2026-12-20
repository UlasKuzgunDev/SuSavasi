#if !UNITY_SERVER
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace WaterWar.Art.Editor
{
    // Look-dev experiment: imports the stylized HQ run cycle (ArtSource/LookDev/CharacterHQ/build_hq_run.py) as a looping
    // Humanoid clip that reuses SplashKid's avatar (Copy From Other; the take is exported with the same node tree as SplashKid.fbx), and makes
    // AC_PlayerHQ's Run blend-tree entry use it. AC_Player is never modified. Re-runnable: settings are re-applied, the controller is only touched when it differs.
    public static class LookDevCharacterHQRunImporter
    {
        public const string ClipFbxPath = LookDevCharacterHQGripCreator.AnimationsFolder + "/HQ_Run.fbx";
        public const string ClipName = "HQ_Run";
        const string RunBlendParameter = "RunBlend";

        [MenuItem("Tools/Art/Import HQ Run Cycle (LookDev)")]
        public static void ImportRun()
        {
            if (!ConfigureImporter(ClipFbxPath, ClipName, true))
                return;
            var clip = LoadClip();
            if (clip == null)
            {
                Debug.LogError($"Import HQ Run: no clip named {ClipName} in {ClipFbxPath}.");
                return;
            }
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(LookDevCharacterHQGripCreator.ControllerPath);
            if (controller == null)
            {
                Debug.LogError("Import HQ Run: AC_PlayerHQ is missing. Run Tools/Art/Create HQ Character Grip (LookDev) first.");
                return;
            }
            if (!AssignRun(controller, clip))
                Debug.LogError("Import HQ Run: no Run entry found in the AC_PlayerHQ blend tree.");
            AssetDatabase.SaveAssets();
            Debug.Log($"Import HQ Run: done. length={clip.length:F4}s loop={clip.isLooping}");
        }

        public static AnimationClip LoadClip()
        {
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(ClipFbxPath))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                    return clip;
            }
            return null;
        }

        // Shared with LookDevCharacterHQJumpImporter: every HQ take is imported the same way, only the loop flags differ.
        public static bool ConfigureImporter(string fbxPath, string clipName, bool loop)
        {
            Avatar source = null;
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(LookDevCharacterHQCreator.ModelPath))
            {
                if (asset is Avatar avatar)
                    source = avatar;
            }
            if (source == null)
            {
                Debug.LogError("Import HQ Run: SplashKid has no avatar. Run Tools/Art/Create HQ Character first.");
                return false;
            }
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"Import HQ Run: {fbxPath} not found. Run its Blender build script first.");
                return false;
            }
            importer.importAnimation = true;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = source;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;  // the FBX carries the character only so the node tree matches SplashKid.fbx
            importer.SaveAndReimport();  // clip defaults are only known after the rig settings are applied

            var defaults = importer.defaultClipAnimations;
            if (defaults.Length == 0)
            {
                Debug.LogError("Import HQ Run: the FBX has no take.");
                return false;
            }
            var clip = defaults[0];
            clip.name = clipName;
            clip.loopTime = loop;
            clip.loopPose = loop;
            // Bake root rotation and height into the pose: the cycle runs in place, root motion stays off.
            clip.lockRootRotation = true;
            clip.keepOriginalOrientation = true;  // based upon Original: keep the authored forward lean
            clip.lockRootHeightY = true;
            clip.keepOriginalPositionY = true;  // based upon Original: keep the authored pelvis height and bob
            clip.heightFromFeet = false;
            clip.lockRootPositionXZ = true;
            clip.keepOriginalPositionXZ = false;
            importer.clipAnimations = new[] { clip };
            importer.SaveAndReimport();
            return true;
        }

        static bool AssignRun(AnimatorController controller, AnimationClip clip)
        {
            bool found = false;
            foreach (var layer in controller.layers)
            {
                foreach (var child in layer.stateMachine.states)
                    found |= AssignInTree(child.state.motion as BlendTree, controller, clip);
            }
            if (found)
                EditorUtility.SetDirty(controller);
            return found;
        }

        // The Run entry is the blend-tree child at threshold 1 of the RunBlend tree (Idle sits at 0).
        static bool AssignInTree(BlendTree tree, AnimatorController controller, AnimationClip clip)
        {
            if (tree == null)
                return false;
            bool found = false;
            var children = tree.children;
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i].motion is BlendTree nested)
                {
                    found |= AssignInTree(nested, controller, clip);
                    continue;
                }
                if (tree.blendParameter == RunBlendParameter && Mathf.Approximately(children[i].threshold, 1f))
                {
                    if (children[i].motion != clip)
                    {
                        children[i].motion = clip;
                        tree.children = children;
                    }
                    found = true;
                }
            }
            return found;
        }
    }
}
#endif
