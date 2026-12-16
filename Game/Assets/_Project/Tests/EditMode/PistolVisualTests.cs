using NUnit.Framework;
using UnityEngine;
using WaterWar.Client;

namespace WaterWar.Tests.EditMode
{
    public class PistolVisualTests
    {
        static void AssertAligned(Vector3 aim, Vector3 barrel)
        {
            var result = PistolVisual.AlignBarrel(aim, barrel) * barrel.normalized;
            Assert.AreEqual(0f, Vector3.Angle(aim, result), 0.01f, $"aim {aim} barrel {barrel} -> {result}");
        }

        [Test]
        public void AlignBarrel_ForwardBarrel_PointsAtAim()
        {
            AssertAligned(new Vector3(0.3f, -0.2f, 1f), Vector3.forward);
            AssertAligned(Vector3.right, Vector3.forward);
        }

        [Test]
        public void AlignBarrel_ObliqueBarrel_PointsAtAim()
        {
            AssertAligned(new Vector3(-1f, 0.4f, 0.5f), new Vector3(0f, 0.3f, 1f));
        }

        [Test]
        public void AlignBarrel_SidewaysBarrel_PointsAtAim()
        {
            AssertAligned(new Vector3(0.2f, 0.1f, 1f), Vector3.right);
            AssertAligned(new Vector3(0.2f, 0.1f, 1f), new Vector3(-1f, 0.2f, 0f));
        }

        [Test]
        public void AlignBarrel_VerticalAim_NoNaN()
        {
            foreach (var aim in new[] { Vector3.up, Vector3.down, new Vector3(0f, 1f, 1e-5f) })
            {
                var rotation = PistolVisual.AlignBarrel(aim, Vector3.forward);
                Assert.IsFalse(float.IsNaN(rotation.x) || float.IsNaN(rotation.y) || float.IsNaN(rotation.z) || float.IsNaN(rotation.w));
                AssertAligned(aim, Vector3.forward);
            }
        }

        [Test]
        public void NeedsFallbackAlign_OnlyWhenEventMissedPreviousFrame()
        {
            Assert.IsFalse(PistolVisual.NeedsFallbackAlign(10, 10));
            Assert.IsFalse(PistolVisual.NeedsFallbackAlign(9, 10));
            Assert.IsTrue(PistolVisual.NeedsFallbackAlign(8, 10));
            Assert.IsTrue(PistolVisual.NeedsFallbackAlign(-1, 5));
        }

        [Test]
        public void AlignBarrel_InvalidInput_NoNaN()
        {
            var rotation = PistolVisual.AlignBarrel(Vector3.zero, new Vector3(float.NaN, 0f, 0f));
            Assert.IsFalse(float.IsNaN(rotation.x) || float.IsNaN(rotation.w));
        }
    }
}
