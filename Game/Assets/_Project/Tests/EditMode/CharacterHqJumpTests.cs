using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace WaterWar.Tests.EditMode
{
    // Look-dev HQ jump takes and the AC_PlayerHQ jump template (not wired to game code).
    public class CharacterHqJumpTests
    {
        const string Folder = "Assets/_Project/Art/LookDev/CharacterHQ/Animations/";
        const string ControllerPath = Folder + "AC_PlayerHQ.controller";
        const string RealControllerPath = "Assets/_Project/Animations/Player/AC_Player.controller";

        static ModelImporter LoadImporter(string name)
        {
            var importer = AssetImporter.GetAtPath(Folder + name + ".fbx") as ModelImporter;
            if (importer == null)
                Assert.Ignore(name + ".fbx missing: run build_hq_jump.py");
            return importer;
        }

        [TestCase("HQ_JumpStart", false)]
        [TestCase("HQ_JumpAir", true)]
        [TestCase("HQ_Land", false)]
        [TestCase("HQ_JumpPreview", true)]
        public void JumpTake_IsHumanoidWithTheRightLoopFlags(string name, bool loop)
        {
            var importer = LoadImporter(name);
            Assert.AreEqual(ModelImporterAnimationType.Human, importer.animationType);
            Assert.IsNotNull(importer.sourceAvatar, "must reuse SplashKid's avatar");
            Assert.AreEqual(1, importer.clipAnimations.Length);
            var clip = importer.clipAnimations[0];
            Assert.AreEqual(name, clip.name);
            Assert.AreEqual(loop, clip.loopTime);
            Assert.AreEqual(loop, clip.loopPose);
            Assert.IsTrue(clip.keepOriginalPositionY, "Hips Y arc must be kept (Original)");
            Assert.IsFalse(clip.heightFromFeet);
        }

        [Test]
        public void ImportedJumpClips_AreLoopingOnlyForAirAndPreview()
        {
            foreach (var (name, loop) in new[] { ("HQ_JumpStart", false), ("HQ_JumpAir", true), ("HQ_Land", false), ("HQ_JumpPreview", true) })
            {
                LoadImporter(name);
                AnimationClip clip = null;
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(Folder + name + ".fbx"))
                {
                    if (asset is AnimationClip c && !c.name.StartsWith("__preview__"))
                        clip = c;
                }
                Assert.IsNotNull(clip, name);
                Assert.AreEqual(loop, clip.isLooping, name);
                Assert.IsTrue(clip.isHumanMotion, name);
            }
        }

        [Test]
        public void PlayerHq_HasJumpTriggerGroundedBoolAndTheThreeStates()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            Assert.IsNotNull(controller);
            var types = new System.Collections.Generic.Dictionary<string, AnimatorControllerParameterType>();
            foreach (var parameter in controller.parameters)
                types[parameter.name] = parameter.type;
            Assert.AreEqual(AnimatorControllerParameterType.Trigger, types["Jump"]);
            Assert.AreEqual(AnimatorControllerParameterType.Bool, types["IsGrounded"]);

            var machine = controller.layers[0].stateMachine;
            AnimatorState start = null, air = null, land = null, locomotion = null;
            foreach (var child in machine.states)
            {
                switch (child.state.name)
                {
                    case "JumpStart": start = child.state; break;
                    case "JumpAir": air = child.state; break;
                    case "Land": land = child.state; break;
                    case "Locomotion": locomotion = child.state; break;
                }
            }
            Assert.IsNotNull(start);
            Assert.IsNotNull(air);
            Assert.IsNotNull(land);
            Assert.IsNotNull(locomotion);
            Assert.IsNotNull(start.motion, "JumpStart motion");
            Assert.IsNotNull(air.motion, "JumpAir motion");
            Assert.IsNotNull(land.motion, "Land motion");

            bool anyToStart = false;
            foreach (var transition in machine.anyStateTransitions)
                anyToStart |= transition.destinationState == start && transition.conditions.Length == 1 && transition.conditions[0].parameter == "Jump";
            Assert.IsTrue(anyToStart, "Any State -> JumpStart on Jump");
            Assert.AreEqual(1, start.transitions.Length);
            Assert.AreEqual(air, start.transitions[0].destinationState);
            Assert.IsTrue(start.transitions[0].hasExitTime);
            Assert.AreEqual(1, air.transitions.Length);
            Assert.AreEqual(land, air.transitions[0].destinationState);
            Assert.AreEqual("IsGrounded", air.transitions[0].conditions[0].parameter);
            Assert.AreEqual(AnimatorConditionMode.If, air.transitions[0].conditions[0].mode);
            Assert.AreEqual(1, land.transitions.Length);
            Assert.AreEqual(locomotion, land.transitions[0].destinationState);
            Assert.IsTrue(land.transitions[0].hasExitTime);

            bool grip = false;
            foreach (var layer in controller.layers)
                grip |= layer.name == "Grip";
            Assert.IsTrue(grip, "Grip layer must survive");
        }

        // Remove or update this test when the jump moves to the real AC_Player.
        [Test]
        public void RealPlayerController_HasNoJumpStatesOrParameters()
        {
            var real = AssetDatabase.LoadAssetAtPath<AnimatorController>(RealControllerPath);
            Assert.IsNotNull(real);
            foreach (var parameter in real.parameters)
                CollectionAssert.DoesNotContain(new[] { "Jump", "IsGrounded" }, parameter.name);
            Assert.AreEqual(2, real.layers.Length);
            foreach (var child in real.layers[0].stateMachine.states)
                CollectionAssert.DoesNotContain(new[] { "JumpStart", "JumpAir", "Land" }, child.state.name);
            Assert.AreEqual(0, real.layers[0].stateMachine.anyStateTransitions.Length);
        }
    }
}
