using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace WaterWar.Tests.EditMode
{
    // Checks the look-dev HQ character (ArtSource/LookDev/CharacterHQ) against the rig contract in docs/assets.md.
    public class CharacterHqModelTests
    {
        const string ModelPath = "Assets/_Project/Art/LookDev/CharacterHQ/SplashKid.fbx";
        const string MaterialsFolder = "Assets/_Project/Art/LookDev/CharacterHQ/Materials";
        static readonly string[] SocketChain =
        {
            "Hips", "Spine", "Chest", "RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand", "WeaponSocket",
        };

        static GameObject LoadModel()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null)
                Assert.Ignore("HQ character FBX missing: run build_character_hq.py");
            return model;
        }

        static Transform Find(Transform root, string name)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                    return child;
            }
            return null;
        }

        [Test]
        public void Avatar_IsValidHumanoid()
        {
            Avatar avatar = null;
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(ModelPath))
            {
                if (asset is Avatar a)
                    avatar = a;
            }
            Assert.IsNotNull(avatar, "no Avatar in the model: is it imported as Humanoid?");
            Assert.IsTrue(avatar.isValid, "avatar is not valid");
            Assert.IsTrue(avatar.isHuman, "avatar is not Humanoid");
        }

        [Test]
        public void WeaponSocket_IsUnderRightHandOnTheContractChain()
        {
            var node = Find(LoadModel().transform, "WeaponSocket");
            Assert.IsNotNull(node, "WeaponSocket missing");
            var chain = new List<string>();
            for (var t = node; t != null && t.name != "Armature"; t = t.parent)
                chain.Insert(0, t.name);
            CollectionAssert.AreEqual(SocketChain, chain);
        }

        [Test]
        public void Body_IsAboutOnePointEightMetersTall()
        {
            var body = Find(LoadModel().transform, "Body");
            Assert.IsNotNull(body);
            var renderer = body.GetComponent<SkinnedMeshRenderer>();
            Assert.IsNotNull(renderer, "Body must be a skinned mesh");
            Assert.AreEqual(1.8f, renderer.sharedMesh.bounds.size.y, 0.05f);
        }

        [Test]
        public void Model_UsesExactlyTheTwoOutfitAndAquaMaterials()
        {
            var names = new HashSet<string>();
            foreach (var renderer in LoadModel().GetComponentsInChildren<Renderer>())
            {
                foreach (var material in renderer.sharedMaterials)
                {
                    Assert.IsNotNull(material);
                    names.Add(material.name);
                }
            }
            CollectionAssert.AreEquivalent(new[] { "M_HQChar_Outfit", "M_HQChar_Aqua" }, names);
        }

        [Test]
        public void Tank_IsRigidlyWeightedToChest()
        {
            var tank = Find(LoadModel().transform, "Tank");
            Assert.IsNotNull(tank);
            var renderer = tank.GetComponent<SkinnedMeshRenderer>();
            Assert.IsNotNull(renderer, "Tank must be skinned to Chest");
            var weights = renderer.sharedMesh.boneWeights;
            Assert.Greater(weights.Length, 0);
            var bones = renderer.bones;
            foreach (var weight in weights)
            {
                Assert.AreEqual(1f, weight.weight0, 1e-3f);
                Assert.AreEqual("Chest", bones[weight.boneIndex0].name);
            }
        }

        [Test]
        public void Body_HasAtMostFourInfluencesAndNoSocketWeight()
        {
            var body = Find(LoadModel().transform, "Body").GetComponent<SkinnedMeshRenderer>();
            var bones = body.bones;
            foreach (var weight in body.sharedMesh.boneWeights)
            {
                Assert.AreEqual(1f, weight.weight0 + weight.weight1 + weight.weight2 + weight.weight3, 1e-3f);
                foreach (var (index, w) in new[] { (weight.boneIndex0, weight.weight0), (weight.boneIndex1, weight.weight1), (weight.boneIndex2, weight.weight2), (weight.boneIndex3, weight.weight3) })
                {
                    if (w > 0f)
                        Assert.AreNotEqual("WeaponSocket", bones[index].name);
                }
            }
        }

        [Test]
        public void TeamMaterials_ExistAndUseTheTeamMask()
        {
            foreach (var team in new[] { "Pink", "Green", "Yellow" })
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/M_HQChar_Outfit_{team}.mat");
                Assert.IsNotNull(material, team);
                Assert.IsTrue(material.IsKeywordEnabled("_TEAMMASK"), team);
                Assert.IsNotNull(material.GetTexture("_TeamMaskMap"), team);
            }
        }

        [Test]
        public void Avatar_MapsAllThirtyFingerBones()
        {
            LoadModel();
            Avatar avatar = null;
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(ModelPath))
            {
                if (asset is Avatar a)
                    avatar = a;
            }
            Assert.IsNotNull(avatar);
            var mapped = new HashSet<string>();
            foreach (var bone in avatar.humanDescription.human)
                mapped.Add(bone.humanName);
            int fingers = 0;
            foreach (var side in new[] { "Left", "Right" })
            {
                foreach (var finger in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
                {
                    foreach (var segment in new[] { "Proximal", "Intermediate", "Distal" })
                    {
                        Assert.IsTrue(mapped.Contains($"{side} {finger} {segment}"), $"{side}{finger}{segment} is not mapped");
                        fingers++;
                    }
                }
            }
            Assert.AreEqual(30, fingers);
        }

        [Test]
        public void ControllerHq_HasFingerOnlyGripLayerAndRealControllerIsUnchanged()
        {
            LoadModel();
            var hq = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/_Project/Art/LookDev/CharacterHQ/Animations/AC_PlayerHQ.controller");
            Assert.IsNotNull(hq, "AC_PlayerHQ missing: run Tools/Art/Create HQ Character Grip (LookDev)");
            AnimatorControllerLayer grip = null;
            foreach (var layer in hq.layers)
            {
                if (layer.name == "Grip")
                    grip = layer;
            }
            Assert.IsNotNull(grip, "Grip layer missing");
            Assert.IsNotNull(grip.avatarMask);
            Assert.AreEqual(1f, grip.defaultWeight);
            Assert.IsTrue(grip.avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers));
            Assert.IsTrue(grip.avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers));
            Assert.IsFalse(grip.avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Body));
            Assert.IsFalse(grip.avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm));

            var real = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/_Project/Animations/Player/AC_Player.controller");
            Assert.IsNotNull(real);
            foreach (var layer in real.layers)
                Assert.AreNotEqual("Grip", layer.name, "AC_Player must not get the look-dev grip layer");
            Assert.AreEqual(2, real.layers.Length);
        }

        [Test]
        public void HandGripClip_CurlsTheRightFingersAroundTheGrip()
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Project/Art/LookDev/CharacterHQ/Animations/HQ_HandGrip.anim");
            Assert.IsNotNull(clip, "HQ_HandGrip missing");
            var names = new HashSet<string>();
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                names.Add(binding.propertyName);
            Assert.IsTrue(names.Contains("RightHand.Index.1 Stretched"));
            Assert.IsTrue(names.Contains("RightHand.Little.3 Stretched"));
            Assert.IsTrue(names.Contains("LeftHand.Thumb.1 Stretched"));
        }

        const string RunFbxPath = "Assets/_Project/Art/LookDev/CharacterHQ/Animations/HQ_Run.fbx";

        static AnimationClip FindRunClip(AnimatorController controller)
        {
            foreach (var layer in controller.layers)
            {
                foreach (var child in layer.stateMachine.states)
                {
                    if (child.state.motion is BlendTree tree && tree.blendParameter == "RunBlend")
                    {
                        foreach (var entry in tree.children)
                        {
                            if (Mathf.Approximately(entry.threshold, 1f))
                                return entry.motion as AnimationClip;
                        }
                    }
                }
            }
            return null;
        }

        [Test]
        public void HqRun_IsHumanoidAndLooping()
        {
            var importer = AssetImporter.GetAtPath(RunFbxPath) as ModelImporter;
            if (importer == null)
                Assert.Ignore("HQ_Run.fbx missing: run build_hq_run.py");
            Assert.AreEqual(ModelImporterAnimationType.Human, importer.animationType);
            Assert.AreEqual(1, importer.clipAnimations.Length);
            var settings = importer.clipAnimations[0];
            Assert.AreEqual("HQ_Run", settings.name);
            Assert.IsTrue(settings.loopTime);
            Assert.IsTrue(settings.loopPose);
            AnimationClip clip = null;
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(RunFbxPath))
            {
                if (asset is AnimationClip c && c.name == "HQ_Run")
                    clip = c;
            }
            Assert.IsNotNull(clip, "no HQ_Run clip in the FBX");
            Assert.IsTrue(clip.isHumanMotion);
            Assert.AreEqual(14f / 30f, clip.length, 0.01f);
        }

        [Test]
        public void ControllerHq_RunUsesHqRun_AndRealControllerKeepsItsRun()
        {
            var hq = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/_Project/Art/LookDev/CharacterHQ/Animations/AC_PlayerHQ.controller");
            var real = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/_Project/Animations/Player/AC_Player.controller");
            Assert.IsNotNull(hq);
            Assert.IsNotNull(real);
            var hqRun = FindRunClip(hq);
            Assert.IsNotNull(hqRun, "AC_PlayerHQ has no Run entry");
            Assert.AreEqual("HQ_Run", hqRun.name);
            Assert.AreEqual(RunFbxPath, AssetDatabase.GetAssetPath(hqRun));
            var realRun = FindRunClip(real);
            Assert.IsNotNull(realRun, "AC_Player has no Run entry");
            Assert.AreNotEqual("HQ_Run", realRun.name);
            Assert.AreEqual("Assets/_Project/Art/Characters/Player/Player.fbx", AssetDatabase.GetAssetPath(realRun));
        }
    }
}
