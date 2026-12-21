using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace WaterWar.Tests.EditMode
{
    // Checks the look-dev HQ pistol model against the weapon contract (docs/assets.md).
    public class PistolHqModelTests
    {
        const string ModelPath = "Assets/_Project/Art/LookDev/WaterPistolHQ/WaterPistolHQ.fbx";

        static GameObject LoadModel()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            Assert.IsNotNull(model, "HQ pistol FBX missing: run convert_water_pistol_hq.py");
            return model;
        }

        [Test]
        public void Muzzle_IsAheadOfPivotAlongPositiveZ()
        {
            var muzzle = LoadModel().transform.Find("Muzzle");
            Assert.IsNotNull(muzzle);
            Assert.Greater(muzzle.localPosition.z, 0.2f, "muzzle must point along +Z (reversed export?)");
            Assert.Less(Mathf.Abs(muzzle.localPosition.x), 0.01f);
        }

        [Test]
        public void Model_HasMeterScaleAndExpectedParts()
        {
            var model = LoadModel();
            foreach (var name in new[] { "Body", "TeamColor", "Grip", "Trigger", "Tank", "Cap" })
                Assert.IsNotNull(model.transform.Find(name), name);

            var bounds = new Bounds();
            bool first = true;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                var b = filter.sharedMesh.bounds;
                if (first) { bounds = b; first = false; }
                else bounds.Encapsulate(b);
            }
            Assert.AreEqual(0.30f, bounds.size.z, 0.03f, "length along Z should be about 0.30 m");
        }

        [Test]
        public void Model_UsesHqMaterialNames()
        {
            foreach (var renderer in LoadModel().GetComponentsInChildren<Renderer>())
                foreach (var material in renderer.sharedMaterials)
                    StringAssert.StartsWith("M_HQ_", material.name);
        }
    }
}
