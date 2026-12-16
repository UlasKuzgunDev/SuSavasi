using NUnit.Framework;
using UnityEngine;
using WaterWar.Gameplay.Player;

namespace WaterWar.Tests.EditMode
{
    public class PlayerAnimationMathTests
    {
        [Test]
        public void PlanarSpeed_IgnoresVerticalMovement()
        {
            float speed = PlayerAnimationMath.PlanarSpeed(Vector3.zero, new Vector3(3f, 100f, 4f), 1f);

            Assert.AreEqual(5f, speed, 1e-4f);
        }

        [Test]
        public void PlanarSpeed_DividesByDeltaTime()
        {
            float speed = PlayerAnimationMath.PlanarSpeed(Vector3.zero, new Vector3(0f, 0f, 0.15f), 0.1f);

            Assert.AreEqual(1.5f, speed, 1e-4f);
        }

        [TestCase(0f)]
        [TestCase(-0.01f)]
        public void PlanarSpeed_NonPositiveDeltaTime_ReturnsZero(float deltaTime)
        {
            Assert.AreEqual(0f, PlayerAnimationMath.PlanarSpeed(Vector3.zero, Vector3.right, deltaTime));
        }

        [Test]
        public void IsTeleport_DetectsAbsurdSpeedAndNonFinite()
        {
            Assert.IsTrue(PlayerAnimationMath.IsTeleport(500f, 30f));
            Assert.IsTrue(PlayerAnimationMath.IsTeleport(float.NaN, 30f));
            Assert.IsTrue(PlayerAnimationMath.IsTeleport(float.PositiveInfinity, 30f));
            Assert.IsFalse(PlayerAnimationMath.IsTeleport(7f, 30f));
        }

        [Test]
        public void Smooth_ZeroTimeConstant_JumpsToTarget()
        {
            Assert.AreEqual(5f, PlayerAnimationMath.Smooth(0f, 5f, 0.016f, 0f), 1e-5f);
        }

        [Test]
        public void Smooth_ZeroDeltaTime_KeepsCurrent()
        {
            Assert.AreEqual(2f, PlayerAnimationMath.Smooth(2f, 5f, 0f, 0.1f), 1e-5f);
        }

        [Test]
        public void Smooth_MovesTowardTargetWithoutOvershoot()
        {
            float value = PlayerAnimationMath.Smooth(0f, 5f, 0.05f, 0.1f);

            Assert.Greater(value, 0f);
            Assert.Less(value, 5f);
        }

        [Test]
        public void Smooth_IsFrameRateIndependent()
        {
            float oneStep = PlayerAnimationMath.Smooth(0f, 5f, 0.1f, 0.1f);
            float twoSteps = PlayerAnimationMath.Smooth(PlayerAnimationMath.Smooth(0f, 5f, 0.05f, 0.1f), 5f, 0.05f, 0.1f);

            Assert.AreEqual(oneStep, twoSteps, 1e-4f);
        }

        [Test]
        public void RunBlend_IsClampedToZeroOne()
        {
            Assert.AreEqual(0f, PlayerAnimationMath.RunBlend(0f, 1f), 1e-5f);
            Assert.AreEqual(0.5f, PlayerAnimationMath.RunBlend(0.5f, 1f), 1e-5f);
            Assert.AreEqual(1f, PlayerAnimationMath.RunBlend(7f, 1f), 1e-5f);
        }

        [Test]
        public void PlaybackMultiplier_Standing_IsOne()
        {
            Assert.AreEqual(1f, PlayerAnimationMath.PlaybackMultiplier(0f, 6f, 1f, 0.5f, 1.5f), 1e-5f);
        }

        [Test]
        public void PlaybackMultiplier_WalkSlowerAndSprintFasterThanReference()
        {
            float walk = PlayerAnimationMath.PlaybackMultiplier(4.5f, 6f, 1f, 0.5f, 1.5f);
            float sprint = PlayerAnimationMath.PlaybackMultiplier(7f, 6f, 1f, 0.5f, 1.5f);

            Assert.AreEqual(0.75f, walk, 1e-4f);
            Assert.AreEqual(7f / 6f, sprint, 1e-4f);
        }

        [Test]
        public void PlaybackMultiplier_IsClamped()
        {
            Assert.AreEqual(1.5f, PlayerAnimationMath.PlaybackMultiplier(60f, 6f, 1f, 0.5f, 1.5f), 1e-5f);
            Assert.AreEqual(0.5f, PlayerAnimationMath.PlaybackMultiplier(1f, 6f, 0.5f, 0.5f, 1.5f), 1e-5f);
        }

        [Test]
        public void PlaybackMultiplier_InvalidReference_ReturnsOne()
        {
            Assert.AreEqual(1f, PlayerAnimationMath.PlaybackMultiplier(5f, 0f, 1f, 0.5f, 1.5f));
        }

        [Test]
        public void AimWeightStep_Aiming_RisesLinearlyAndClampsAtOne()
        {
            float w = PlayerAnimationMath.AimWeightStep(0f, true, 0.05f, 0.1f);
            Assert.AreEqual(0.5f, w, 1e-5f);
            w = PlayerAnimationMath.AimWeightStep(w, true, 0.2f, 0.1f);
            Assert.AreEqual(1f, w, 1e-5f);
        }

        [Test]
        public void AimWeightStep_NotAiming_FallsToZero()
        {
            Assert.AreEqual(0.5f, PlayerAnimationMath.AimWeightStep(1f, false, 0.05f, 0.1f), 1e-5f);
            Assert.AreEqual(0f, PlayerAnimationMath.AimWeightStep(0.05f, false, 0.1f, 0.1f), 1e-5f);
        }

        [Test]
        public void AimWeightStep_ZeroBlendTime_JumpsToTarget()
        {
            Assert.AreEqual(1f, PlayerAnimationMath.AimWeightStep(0f, true, 0.01f, 0f));
            Assert.AreEqual(0f, PlayerAnimationMath.AimWeightStep(1f, false, 0.01f, -1f));
        }

        [TestCase(0f)]
        [TestCase(-0.1f)]
        [TestCase(float.NaN)]
        public void AimWeightStep_BadDeltaTime_KeepsCurrent(float deltaTime)
        {
            Assert.AreEqual(0.3f, PlayerAnimationMath.AimWeightStep(0.3f, true, deltaTime, 0.1f), 1e-5f);
        }

        [Test]
        public void AimWeightStep_BadCurrent_IsSanitized()
        {
            Assert.AreEqual(0.5f, PlayerAnimationMath.AimWeightStep(float.NaN, true, 0.05f, 0.1f), 1e-5f);
            Assert.AreEqual(1f, PlayerAnimationMath.AimWeightStep(7f, true, 0.05f, 0.1f), 1e-5f);
        }
    }
}
