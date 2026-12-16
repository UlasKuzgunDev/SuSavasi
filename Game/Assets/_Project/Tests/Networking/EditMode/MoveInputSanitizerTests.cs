using NUnit.Framework;
using UnityEngine;

namespace WaterWar.Tests.Networking.EditMode
{
    public class MoveInputSanitizerTests
    {
        [TestCase(float.NaN, 0f)]
        [TestCase(0f, float.NaN)]
        [TestCase(float.PositiveInfinity, 0f)]
        [TestCase(0f, float.NegativeInfinity)]
        [TestCase(float.NaN, float.PositiveInfinity)]
        public void Sanitize_NonFiniteInput_ReturnsZero(float x, float y)
        {
            Assert.AreEqual(Vector2.zero, WaterWar.Networking.MoveInputSanitizer.Sanitize(new Vector2(x, y)));
        }

        [Test]
        public void Sanitize_LargeVector_ClampsToUnitLengthKeepingDirection()
        {
            Vector2 result = WaterWar.Networking.MoveInputSanitizer.Sanitize(new Vector2(3f, 4f));
            Assert.AreEqual(1f, result.magnitude, 1e-5f);
            Assert.AreEqual(0.6f, result.x, 1e-5f);
            Assert.AreEqual(0.8f, result.y, 1e-5f);
        }

        [Test]
        public void Sanitize_DiagonalOnes_ClampsToUnitLength()
        {
            Assert.AreEqual(1f, WaterWar.Networking.MoveInputSanitizer.Sanitize(new Vector2(1f, 1f)).magnitude, 1e-5f);
        }

        [Test]
        public void Sanitize_SmallVector_IsUnchanged()
        {
            Assert.AreEqual(new Vector2(0.3f, 0.4f), WaterWar.Networking.MoveInputSanitizer.Sanitize(new Vector2(0.3f, 0.4f)));
        }

        [Test]
        public void Sanitize_Zero_ReturnsZero()
        {
            Assert.AreEqual(Vector2.zero, WaterWar.Networking.MoveInputSanitizer.Sanitize(Vector2.zero));
        }
    }
}
