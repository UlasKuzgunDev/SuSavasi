using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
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
            Assert.IsNotNull(model, "HQ character FBX missing: run build_character_hq.py");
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
    }
}
