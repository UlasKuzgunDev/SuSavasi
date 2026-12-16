using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using WaterWar.Client;
using WaterWar.Gameplay.Player;

namespace WaterWar.Tests.EditMode
{
    /// <summary>LocalPlayer prefab'ı: Aim katmanı ve soketteki tabanca. Namlu uyumu EditMode'da güvenilir ölçülemez (animasyon culling); PlayMode smoke ile ölçüldü.</summary>
    public class LocalPlayerAimPoseTests
    {
        const string PrefabPath = "Assets/_Project/Prefabs/Player/LocalPlayer.prefab";
        const string NetPrefabPath = "Assets/_Project/Prefabs/Net/NetPlayer.prefab";

        GameObject player;

        [SetUp]
        public void SetUp() => player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(player);

        [Test]
        public void Pistol_IsChildOfWeaponSocket_WithZeroLocalTransform()
        {
            var pistol = player.GetComponentInChildren<PistolVisual>(true);
            Assert.IsNotNull(pistol);
            Assert.AreEqual("WeaponSocket", pistol.transform.parent.name);
            Assert.AreEqual(Vector3.zero, pistol.transform.localPosition);
            Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, pistol.transform.localRotation), 1e-3f);
        }

        [Test]
        public void Controller_HasMaskedAimLayer_DefaultWeightZero()
        {
            foreach (var path in new[] { PrefabPath, NetPrefabPath })
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var animator = go.GetComponentInChildren<Animator>(true);
                var controller = (UnityEditor.Animations.AnimatorController)animator.runtimeAnimatorController;
                int index = System.Array.FindIndex(controller.layers, l => l.name == PlayerAnimationDriver.AimLayerName);
                Assert.GreaterOrEqual(index, 1, path);
                Assert.IsNotNull(controller.layers[index].avatarMask, path);
                Assert.AreEqual(0f, controller.layers[index].defaultWeight, path);
            }
        }
    }
}
