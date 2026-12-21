#if !UNITY_SERVER
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace WaterWar.Art.Editor
{
    // Look-dev experiment: finger grip for the HQ character. Builds a Humanoid hand-pose clip, a finger-only AvatarMask
    // and AC_PlayerHQ (a copy of AC_Player plus a "Grip" override layer). The real AC_Player is never modified.
    // Re-runnable: the clip and mask are rewritten in place, the controller layer is rebuilt when missing.
    public static class LookDevCharacterHQGripCreator
    {
        public const string AnimationsFolder = LookDevCharacterHQCreator.Root + "/Animations";
        public const string ClipPath = AnimationsFolder + "/HQ_HandGrip.anim";
        public const string MaskPath = AnimationsFolder + "/AM_HQ_Fingers.mask";
        public const string ControllerPath = AnimationsFolder + "/AC_PlayerHQ.controller";
        public const string SourceControllerPath = LookDevCharacterHQCreator.ControllerPath;
        public const string GripLayerName = "Grip";

        // Muscle values, -1 = fully curled, 0 = straight, +1 = hyperextended. Order: 1 (proximal), 2 (intermediate), 3 (distal).
        // Right hand: grips the pistol, the index finger rests on the trigger.
        static readonly (string Finger, float Spread, float[] Stretch)[] RightGrip =
        {
            ("Thumb", 0.3f, new[] { 0.2f, -0.2f, -0.4f }),
            ("Index", -0.6f, new[] { 0.15f, -0.2f, -0.25f }),
            ("Middle", -0.1f, new[] { -0.7f, -0.7f, -0.6f }),
            ("Ring", -0.1f, new[] { -0.75f, -0.7f, -0.6f }),
            ("Little", -0.1f, new[] { -0.75f, -0.7f, -0.6f }),
        };

        // Left hand: relaxed, slight curl.
        static readonly (string Finger, float Spread, float[] Stretch)[] LeftRelaxed =
        {
            ("Thumb", 0f, new[] { 0f, -0.1f, -0.1f }),
            ("Index", 0f, new[] { -0.25f, -0.25f, -0.2f }),
            ("Middle", 0f, new[] { -0.3f, -0.3f, -0.25f }),
            ("Ring", 0f, new[] { -0.35f, -0.3f, -0.25f }),
            ("Little", 0f, new[] { -0.4f, -0.3f, -0.25f }),
        };

        [MenuItem("Tools/Art/Create HQ Character Grip (LookDev)")]
        public static void CreateGrip()
        {
            if (!AssetDatabase.IsValidFolder(AnimationsFolder))
                AssetDatabase.CreateFolder(LookDevCharacterHQCreator.Root, "Animations");
            var sourceController = AssetDatabase.LoadAssetAtPath<AnimatorController>(SourceControllerPath);
            if (sourceController == null)
            {
                Debug.LogError($"Create HQ Grip: {SourceControllerPath} not found.");
                return;
            }

            var clip = WriteClip();
            var mask = WriteMask();
            var controller = EnsureController();
            EnsureGripLayer(controller, clip, mask);
            AssetDatabase.SaveAssets();
            Debug.Log($"Create HQ Grip: done. {ClipPath}, {MaskPath}, {ControllerPath}");
        }

        // Batch entry: check the avatar, build the grip assets, then point the scene kids at AC_PlayerHQ.
        public static void BuildAll()
        {
            LookDevCharacterHQCreator.EnsureHumanoid();
            Debug.Log("HQ Character: " + LookDevCharacterHQCreator.DescribeAvatar());
            CreateGrip();
            LookDevCharacterHQRunImporter.ImportRun();
            LookDevCharacterHQCreator.PlaceInStylizedScene();
        }

        public static AnimationClip WriteClip()
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
            bool isNew = clip == null;
            if (isNew)
                clip = new AnimationClip { name = "HQ_HandGrip" };
            clip.ClearCurves();
            clip.frameRate = 30f;
            clip.wrapMode = WrapMode.Loop;

            var values = new Dictionary<string, float>();
            AddHand(values, "RightHand", RightGrip);
            AddHand(values, "LeftHand", LeftRelaxed);
            foreach (var pair in values)
            {
                var curve = new AnimationCurve(new Keyframe(0f, pair.Value), new Keyframe(1f / 30f, pair.Value));
                clip.SetCurve("", typeof(Animator), pair.Key, curve);
            }
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            if (isNew)
                AssetDatabase.CreateAsset(clip, ClipPath);
            else
                EditorUtility.SetDirty(clip);
            return clip;
        }

        static void AddHand(Dictionary<string, float> values, string hand, (string Finger, float Spread, float[] Stretch)[] pose)
        {
            foreach (var (finger, spread, stretch) in pose)
            {
                values[$"{hand}.{finger}.Spread"] = spread;
                for (int i = 0; i < 3; i++)
                    values[$"{hand}.{finger}.{i + 1} Stretched"] = stretch[i];
            }
        }

        public static AvatarMask WriteMask()
        {
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(MaskPath);
            bool isNew = mask == null;
            if (isNew)
                mask = new AvatarMask { name = "AM_HQ_Fingers" };
            for (var part = (AvatarMaskBodyPart)0; part < AvatarMaskBodyPart.LastBodyPart; part++)
                mask.SetHumanoidBodyPartActive(part, part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers);
            if (isNew)
                AssetDatabase.CreateAsset(mask, MaskPath);
            else
                EditorUtility.SetDirty(mask);
            return mask;
        }

        static AnimatorController EnsureController()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller != null)
                return controller;
            AssetDatabase.CopyAsset(SourceControllerPath, ControllerPath);
            return AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        }

        public static void EnsureGripLayer(AnimatorController controller, AnimationClip clip, AvatarMask mask)
        {
            var layers = controller.layers;
            int index = -1;
            for (int i = 0; i < layers.Length; i++)
            {
                if (layers[i].name == GripLayerName)
                    index = i;
            }
            if (index < 0)
            {
                var stateMachine = new AnimatorStateMachine { name = GripLayerName, hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(stateMachine, controller);
                var state = stateMachine.AddState("HandGrip");
                state.writeDefaultValues = false;
                stateMachine.defaultState = state;
                var layer = new AnimatorControllerLayer { name = GripLayerName, stateMachine = stateMachine };
                controller.AddLayer(layer);
                layers = controller.layers;
                index = layers.Length - 1;
            }
            var current = layers[index];
            current.avatarMask = mask;
            current.blendingMode = AnimatorLayerBlendingMode.Override;
            current.defaultWeight = 1f;
            foreach (var child in current.stateMachine.states)
                child.state.motion = clip;
            layers[index] = current;
            controller.layers = layers;
            EditorUtility.SetDirty(controller);
        }
    }
}
#endif
