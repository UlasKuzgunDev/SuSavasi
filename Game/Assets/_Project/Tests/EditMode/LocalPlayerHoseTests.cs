using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using WaterWar.Client;
using WaterWar.Client.Effects;

namespace WaterWar.Tests.EditMode
{
    /// <summary>LocalPlayer prefab'ı hortum bağlantısını taşır; Attach sonrası hortum modelin altındadır, namlu ofsetleri değişmez.</summary>
    public class LocalPlayerHoseTests
    {
        const string PrefabPath = "Assets/_Project/Prefabs/Player/LocalPlayer.prefab";

        GameObject player;

        [SetUp]
        public void SetUp() => player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(player);

        [Test]
        public void Prefab_HasHoseHookup_WithPrefabReference()
        {
            var hookup = player.GetComponent<LocalPlayerHose>();
            Assert.IsNotNull(hookup);
            Assert.IsNotNull(hookup.HosePrefab);
        }

        [Test]
        public void Attach_ToPlayerModel_CreatesHoseWithAllAnchors()
        {
            var hookup = player.GetComponent<LocalPlayerHose>();
            var model = player.GetComponentInChildren<Animator>(true).transform;

            var hose = WaterHose.Attach(hookup.HosePrefab, model);

            Assert.IsNotNull(hose);
            Assert.IsTrue(hose.transform.IsChildOf(model));
            Assert.AreEqual(hookup.HosePrefab.AnchorSpecs.Length, hose.Anchors.Length);
            foreach (var anchor in hose.Anchors)
                Assert.IsNotNull(anchor);
        }
    }
}
