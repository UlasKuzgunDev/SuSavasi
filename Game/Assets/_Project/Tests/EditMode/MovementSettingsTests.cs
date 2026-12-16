using NUnit.Framework;
using UnityEngine;
using WaterWar.Gameplay.Movement;

namespace WaterWar.Tests.EditMode
{
    public class MovementSettingsTests
    {
        [Test]
        public void Default_HasSaneValues()
        {
            var s = MovementSettings.Default;

            Assert.Greater(s.WalkSpeed, 0f);
            Assert.Greater(s.SprintSpeed, s.WalkSpeed);
            Assert.Greater(s.AimSpeedMultiplier, 0f);
            Assert.Less(s.AimSpeedMultiplier, 1f);
            Assert.Greater(s.JumpHeight, 0f);
            Assert.Greater(s.Gravity, 0f);
            Assert.Greater(s.GroundedStickVelocity, 0f);
            Assert.GreaterOrEqual(s.AirControl, 0f);
            Assert.LessOrEqual(s.AirControl, 1f);
        }

        [Test]
        public void NewConfig_UsesDefaultSettings()
        {
            var config = ScriptableObject.CreateInstance<MovementConfig>();
            try
            {
                var d = MovementSettings.Default;
                var s = config.Settings;

                Assert.AreEqual(d.WalkSpeed, s.WalkSpeed);
                Assert.AreEqual(d.SprintSpeed, s.SprintSpeed);
                Assert.AreEqual(d.AimSpeedMultiplier, s.AimSpeedMultiplier);
                Assert.AreEqual(d.JumpHeight, s.JumpHeight);
                Assert.AreEqual(d.Gravity, s.Gravity);
                Assert.AreEqual(d.Acceleration, s.Acceleration);
                Assert.AreEqual(d.InstantAcceleration, s.InstantAcceleration);
                Assert.AreEqual(d.GroundedStickVelocity, s.GroundedStickVelocity);
                Assert.AreEqual(d.AirControl, s.AirControl);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }
    }
}
