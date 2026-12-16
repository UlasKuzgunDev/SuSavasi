using NUnit.Framework;
using UnityEngine;
using WaterWar.Client;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Tests.EditMode
{
    public class LookAnglesTests
    {
        static CameraSettings Settings()
        {
            var s = CameraSettings.Default;
            s.LookSensitivity = 0.1f;
            s.AimSensitivityMultiplier = 0.5f;
            return s;
        }

        static CameraGeometrySettings Geometry()
        {
            var g = CameraGeometrySettings.Default;
            g.MinPitch = -40f;
            g.MaxPitch = 70f;
            return g;
        }

        [Test]
        public void Apply_ScalesDeltaBySensitivity()
        {
            var result = LookAngles.Apply(new LookAngles(10f, 0f), new Vector2(100f, -50f), Settings(), Geometry(), false);

            Assert.AreEqual(20f, result.Yaw, 1e-4f);
            Assert.AreEqual(5f, result.Pitch, 1e-4f);
        }

        [Test]
        public void Apply_MouseUp_LooksUp()
        {
            var result = LookAngles.Apply(new LookAngles(0f, 0f), new Vector2(0f, 100f), Settings(), Geometry(), false);

            Assert.AreEqual(-10f, result.Pitch, 1e-4f);
        }

        [Test]
        public void Apply_Aiming_UsesAimMultiplier()
        {
            var result = LookAngles.Apply(new LookAngles(0f, 0f), new Vector2(100f, -100f), Settings(), Geometry(), true);

            Assert.AreEqual(5f, result.Yaw, 1e-4f);
            Assert.AreEqual(5f, result.Pitch, 1e-4f);
        }

        [Test]
        public void Apply_ClampsPitchAtBothEnds()
        {
            var down = LookAngles.Apply(new LookAngles(0f, 65f), new Vector2(0f, -1000f), Settings(), Geometry(), false);
            var up = LookAngles.Apply(new LookAngles(0f, -35f), new Vector2(0f, 1000f), Settings(), Geometry(), false);

            Assert.AreEqual(70f, down.Pitch, 1e-4f);
            Assert.AreEqual(-40f, up.Pitch, 1e-4f);
        }

        [Test]
        public void Apply_WrapsYawForward()
        {
            var result = LookAngles.Apply(new LookAngles(355f, 0f), new Vector2(100f, 0f), Settings(), Geometry(), false);

            Assert.AreEqual(5f, result.Yaw, 1e-3f);
        }

        [Test]
        public void Apply_WrapsYawBackward()
        {
            var result = LookAngles.Apply(new LookAngles(5f, 0f), new Vector2(-100f, 0f), Settings(), Geometry(), false);

            Assert.AreEqual(355f, result.Yaw, 1e-3f);
        }

        [Test]
        public void Apply_YawStaysInRange()
        {
            var result = LookAngles.Apply(new LookAngles(0f, 0f), new Vector2(-1e-9f, 0f), Settings(), Geometry(), false);

            Assert.GreaterOrEqual(result.Yaw, 0f);
            Assert.Less(result.Yaw, 360f);
        }

        [Test]
        public void Apply_NonFiniteDelta_IsIgnored()
        {
            var start = new LookAngles(30f, 10f);

            foreach (var bad in new[]
            {
                new Vector2(float.NaN, 5f), new Vector2(5f, float.NaN),
                new Vector2(float.PositiveInfinity, 0f), new Vector2(0f, float.NegativeInfinity),
            })
            {
                var result = LookAngles.Apply(start, bad, Settings(), Geometry(), false);
                Assert.AreEqual(30f, result.Yaw);
                Assert.AreEqual(10f, result.Pitch);
            }
        }

        [Test]
        public void Apply_NegativeSensitivity_TreatedAsZero()
        {
            var s = Settings();
            s.LookSensitivity = -0.1f;

            var result = LookAngles.Apply(new LookAngles(10f, 5f), new Vector2(100f, 100f), s, Geometry(), false);

            Assert.AreEqual(10f, result.Yaw, 1e-4f);
            Assert.AreEqual(5f, result.Pitch, 1e-4f);
        }

        [Test]
        public void Apply_MinGreaterThanMax_SwapsLimits()
        {
            var g = Geometry();
            g.MinPitch = 70f;
            g.MaxPitch = -40f;

            var down = LookAngles.Apply(new LookAngles(0f, 0f), new Vector2(0f, -10000f), Settings(), g, false);
            var up = LookAngles.Apply(new LookAngles(0f, 0f), new Vector2(0f, 10000f), Settings(), g, false);

            Assert.AreEqual(70f, down.Pitch, 1e-4f);
            Assert.AreEqual(-40f, up.Pitch, 1e-4f);
        }
    }
}
