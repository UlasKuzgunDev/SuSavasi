using NUnit.Framework;
using UnityEngine;
using WaterWar.Gameplay.Movement;

namespace WaterWar.Tests.EditMode
{
    public class PlayerMovementTests
    {
        const float Dt = 1f / 30f;
        const float Tol = 1e-4f;

        static MovementState Grounded(float yaw = 0f) =>
            new MovementState { IsGrounded = true, Yaw = yaw };

        static MovementState Airborne(Vector3 velocity = default) =>
            new MovementState { IsGrounded = false, Velocity = velocity };

        static MovementInput Forward() => new MovementInput { Move = new Vector2(0f, 1f) };

        static float HorizontalSpeed(MovementState s) => new Vector2(s.Velocity.x, s.Velocity.z).magnitude;

        static void AssertFinite(MovementState s)
        {
            Assert.IsTrue(float.IsFinite(s.Velocity.x) && float.IsFinite(s.Velocity.y) && float.IsFinite(s.Velocity.z), "Velocity");
            Assert.IsTrue(float.IsFinite(s.Yaw), "Yaw");
        }

        [Test]
        public void Walk_ForwardSpeedIsWalkSpeed()
        {
            var cfg = MovementSettings.Default;
            var r = PlayerMovement.Step(Grounded(), Forward(), cfg, Dt);
            Assert.AreEqual(cfg.WalkSpeed, HorizontalSpeed(r), Tol);
            Assert.AreEqual(cfg.WalkSpeed, r.Velocity.z, Tol);
        }

        [Test]
        public void Sprint_AnyDirectionIsSprintSpeed()
        {
            var cfg = MovementSettings.Default;
            foreach (var dir in new[] { new Vector2(0, 1), new Vector2(0, -1), new Vector2(1, 0), new Vector2(-1, 0) })
            {
                var input = new MovementInput { Move = dir, Sprint = true };
                var r = PlayerMovement.Step(Grounded(), input, cfg, Dt);
                Assert.AreEqual(cfg.SprintSpeed, HorizontalSpeed(r), Tol, dir.ToString());
            }
        }

        [Test]
        public void Aim_UsesAimSpeed()
        {
            var cfg = MovementSettings.Default;
            var input = Forward();
            input.Aim = true;
            var r = PlayerMovement.Step(Grounded(), input, cfg, Dt);
            Assert.AreEqual(cfg.WalkSpeed * cfg.AimSpeedMultiplier, HorizontalSpeed(r), Tol);
        }

        [Test]
        public void SprintAndAim_AppliesAimSpeedNotSprint()
        {
            var cfg = MovementSettings.Default;
            var input = Forward();
            input.Aim = true;
            input.Sprint = true;
            var r = PlayerMovement.Step(Grounded(), input, cfg, Dt);
            Assert.AreEqual(cfg.WalkSpeed * cfg.AimSpeedMultiplier, HorizontalSpeed(r), Tol);
        }

        [Test]
        public void Move_DiagonalIsClampedToUnitLength()
        {
            var cfg = MovementSettings.Default;
            var r = PlayerMovement.Step(Grounded(), new MovementInput { Move = new Vector2(1, 1) }, cfg, Dt);
            Assert.AreEqual(cfg.WalkSpeed, HorizontalSpeed(r), Tol);
        }

        [Test]
        public void Move_OversizedVectorKeepsDirection()
        {
            var cfg = MovementSettings.Default;
            var r = PlayerMovement.Step(Grounded(), new MovementInput { Move = new Vector2(3, 4) }, cfg, Dt);
            Assert.AreEqual(cfg.WalkSpeed, HorizontalSpeed(r), Tol);
            Assert.AreEqual(0.6f * cfg.WalkSpeed, r.Velocity.x, Tol);
            Assert.AreEqual(0.8f * cfg.WalkSpeed, r.Velocity.z, Tol);
        }

        [Test]
        public void Move_SmallVectorGivesProportionalSpeed()
        {
            var cfg = MovementSettings.Default;
            var r = PlayerMovement.Step(Grounded(), new MovementInput { Move = new Vector2(0.5f, 0) }, cfg, Dt);
            Assert.AreEqual(cfg.WalkSpeed * 0.5f, HorizontalSpeed(r), Tol);
        }

        [Test]
        public void Move_NonFiniteComponentsGiveNoMovement()
        {
            var cfg = MovementSettings.Default;
            foreach (var move in new[]
            {
                new Vector2(float.NaN, 0), new Vector2(float.PositiveInfinity, 0), new Vector2(0, float.NegativeInfinity),
                new Vector2(1, float.NaN),
            })
            {
                var r = PlayerMovement.Step(Grounded(), new MovementInput { Move = move }, cfg, Dt);
                Assert.AreEqual(0f, r.Velocity.x, Tol, move.ToString());
                Assert.AreEqual(0f, r.Velocity.z, Tol, move.ToString());
                AssertFinite(r);
            }
        }

        [Test]
        public void Yaw_90RotatesForwardToPlusX()
        {
            var cfg = MovementSettings.Default;
            var input = Forward();
            input.Yaw = 90f;
            var r = PlayerMovement.Step(Grounded(), input, cfg, Dt);
            Assert.AreEqual(cfg.WalkSpeed, r.Velocity.x, Tol);
            Assert.AreEqual(0f, r.Velocity.z, Tol);
            Assert.AreEqual(90f, r.Yaw, Tol);
        }

        [Test]
        public void Yaw_RightMoveAtYawZeroIsPlusX()
        {
            var cfg = MovementSettings.Default;
            var r = PlayerMovement.Step(Grounded(), new MovementInput { Move = new Vector2(1, 0) }, cfg, Dt);
            Assert.AreEqual(cfg.WalkSpeed, r.Velocity.x, Tol);
            Assert.AreEqual(0f, r.Velocity.z, Tol);
        }

        [Test]
        public void Yaw_IsNormalized()
        {
            var cfg = MovementSettings.Default;
            Assert.AreEqual(270f, PlayerMovement.Step(Grounded(), new MovementInput { Yaw = -90f }, cfg, Dt).Yaw, Tol);
            Assert.AreEqual(0f, PlayerMovement.Step(Grounded(), new MovementInput { Yaw = 720f }, cfg, Dt).Yaw, Tol);
            Assert.AreEqual(0f, PlayerMovement.Step(Grounded(), new MovementInput { Yaw = 360f }, cfg, Dt).Yaw, Tol);
            var tiny = PlayerMovement.Step(Grounded(), new MovementInput { Yaw = -1e-8f }, cfg, Dt).Yaw;
            Assert.GreaterOrEqual(tiny, 0f);
            Assert.Less(tiny, 360f);
        }

        [Test]
        public void Yaw_NonFiniteFallsBackToStateYaw()
        {
            var cfg = MovementSettings.Default;
            foreach (var bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                var input = Forward();
                input.Yaw = bad;
                var r = PlayerMovement.Step(Grounded(45f), input, cfg, Dt);
                Assert.AreEqual(45f, r.Yaw, Tol);
                AssertFinite(r);
            }
        }

        [Test]
        public void Yaw_NonFiniteWithNonFiniteStateYawFallsBackToZero()
        {
            var state = Grounded(float.NaN);
            var input = Forward();
            input.Yaw = float.NaN;
            var r = PlayerMovement.Step(state, input, MovementSettings.Default, Dt);
            Assert.AreEqual(0f, r.Yaw, Tol);
            AssertFinite(r);
        }

        [Test]
        public void Jump_GroundedSetsJumpVelocity()
        {
            var cfg = MovementSettings.Default;
            var r = PlayerMovement.Step(Grounded(), new MovementInput { Jump = true }, cfg, Dt);
            Assert.AreEqual(Mathf.Sqrt(2f * cfg.Gravity * cfg.JumpHeight), r.Velocity.y, Tol);
        }

        [Test]
        public void Jump_AirborneIsIgnoredAndGravityApplies()
        {
            var cfg = MovementSettings.Default;
            var r = PlayerMovement.Step(Airborne(new Vector3(0, 3f, 0)), new MovementInput { Jump = true }, cfg, Dt);
            Assert.AreEqual(3f - cfg.Gravity * Dt, r.Velocity.y, Tol);
        }

        [Test]
        public void Grounded_WithoutJumpSticksToGround()
        {
            var cfg = MovementSettings.Default;
            var r = PlayerMovement.Step(Grounded(), default, cfg, Dt);
            Assert.AreEqual(-cfg.GroundedStickVelocity, r.Velocity.y, Tol);
        }

        [Test]
        public void AirControlZero_KeepsHorizontalVelocity()
        {
            var cfg = MovementSettings.Default;
            cfg.AirControl = 0f;
            cfg.InstantAcceleration = true;
            var state = Airborne(new Vector3(2f, 0f, 1f));
            var r = PlayerMovement.Step(state, new MovementInput { Move = new Vector2(-1, -1), Sprint = true }, cfg, Dt);
            Assert.AreEqual(2f, r.Velocity.x, Tol);
            Assert.AreEqual(1f, r.Velocity.z, Tol);
        }

        [Test]
        public void GradualAcceleration_FromRestAddsAccelerationTimesDt()
        {
            var cfg = MovementSettings.Default;
            cfg.InstantAcceleration = false;
            var r = PlayerMovement.Step(Grounded(), Forward(), cfg, Dt);
            Assert.AreEqual(cfg.Acceleration * Dt, HorizontalSpeed(r), Tol);
        }

        [Test]
        public void GradualAcceleration_DeceleratesWithSameRate()
        {
            var cfg = MovementSettings.Default;
            cfg.InstantAcceleration = false;
            var state = Grounded();
            state.Velocity = new Vector3(0, 0, cfg.WalkSpeed);
            var r = PlayerMovement.Step(state, default, cfg, Dt);
            Assert.AreEqual(cfg.WalkSpeed - cfg.Acceleration * Dt, r.Velocity.z, Tol);
        }

        [Test]
        public void InvalidDeltaTime_ReturnsStateUnchanged()
        {
            var state = Grounded(30f);
            state.Velocity = new Vector3(1, 2, 3);
            var input = new MovementInput { Move = Vector2.one, Jump = true, Sprint = true, Yaw = 90f };
            foreach (var bad in new[] { 0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                var r = PlayerMovement.Step(state, input, MovementSettings.Default, bad);
                Assert.AreEqual(state.Velocity, r.Velocity, bad.ToString());
                Assert.AreEqual(state.Yaw, r.Yaw, bad.ToString());
                Assert.AreEqual(state.IsGrounded, r.IsGrounded, bad.ToString());
            }
        }

        [Test]
        public void ZeroSettings_ProduceNoNaN()
        {
            var input = new MovementInput { Move = Vector2.one, Jump = true, Sprint = true, Yaw = 10f };
            foreach (var state in new[] { Grounded(), Airborne() })
            {
                var r = PlayerMovement.Step(state, input, default(MovementSettings), Dt);
                AssertFinite(r);
                Assert.AreEqual(0f, r.Velocity.x, Tol);
                Assert.AreEqual(0f, r.Velocity.z, Tol);
            }
        }

        [Test]
        public void ZeroGravityOrJumpHeight_DoesNotJump()
        {
            var cfg = MovementSettings.Default;
            cfg.Gravity = 0f;
            var r = PlayerMovement.Step(Grounded(), new MovementInput { Jump = true }, cfg, Dt);
            Assert.AreEqual(-cfg.GroundedStickVelocity, r.Velocity.y, Tol);

            cfg = MovementSettings.Default;
            cfg.JumpHeight = 0f;
            r = PlayerMovement.Step(Grounded(), new MovementInput { Jump = true }, cfg, Dt);
            Assert.AreEqual(-cfg.GroundedStickVelocity, r.Velocity.y, Tol);
        }

        [Test]
        public void InvalidSettings_ProduceNoNaN()
        {
            var bad = new MovementSettings
            {
                WalkSpeed = float.NaN,
                SprintSpeed = float.PositiveInfinity,
                AimSpeedMultiplier = -3f,
                JumpHeight = float.NegativeInfinity,
                Gravity = -9f,
                Acceleration = float.NaN,
                InstantAcceleration = false,
                GroundedStickVelocity = float.NaN,
                AirControl = float.PositiveInfinity,
            };
            var input = new MovementInput { Move = Vector2.one, Jump = true, Sprint = true, Aim = true, Yaw = 33f };
            AssertFinite(PlayerMovement.Step(Grounded(), input, bad, Dt));
            AssertFinite(PlayerMovement.Step(Airborne(), input, bad, Dt));
            bad.InstantAcceleration = true;
            AssertFinite(PlayerMovement.Step(Grounded(), input, bad, Dt));
            AssertFinite(PlayerMovement.Step(Airborne(), input, bad, Dt));
        }

        [Test]
        public void AirControlAboveOne_IsClamped()
        {
            var cfg = MovementSettings.Default;
            cfg.AirControl = 5f;
            var r = PlayerMovement.Step(Airborne(), Forward(), cfg, Dt);
            Assert.AreEqual(cfg.WalkSpeed, r.Velocity.z, Tol);
        }

        [Test]
        public void Step_IsDeterministic()
        {
            var cfg = MovementSettings.Default;
            cfg.InstantAcceleration = false;
            var state = Grounded(12f);
            state.Velocity = new Vector3(1.3f, 0, -0.7f);
            var input = new MovementInput { Move = new Vector2(0.3f, 0.9f), Sprint = true, Yaw = 123.4f };
            var a = PlayerMovement.Step(state, input, cfg, Dt);
            var b = PlayerMovement.Step(state, input, cfg, Dt);
            Assert.IsTrue(a.Velocity == b.Velocity);
            Assert.IsTrue(a.Yaw == b.Yaw);
            Assert.AreEqual(a.IsGrounded, b.IsGrounded);
        }

        [Test]
        public void IsGrounded_IsPassedThroughUnchanged()
        {
            var cfg = MovementSettings.Default;
            Assert.IsTrue(PlayerMovement.Step(Grounded(), Forward(), cfg, Dt).IsGrounded);
            Assert.IsFalse(PlayerMovement.Step(Airborne(), Forward(), cfg, Dt).IsGrounded);
        }

        [Test]
        public void Yaw_NegativeZeroAndTinyNegativeBecomePositiveZero()
        {
            var cfg = MovementSettings.Default;
            var negZero = PlayerMovement.Step(Grounded(), new MovementInput { Yaw = -0f }, cfg, Dt).Yaw;
            Assert.AreEqual(0f, negZero);
            Assert.IsTrue(float.IsPositiveInfinity(1f / negZero));
            var tiny = PlayerMovement.Step(Grounded(), new MovementInput { Yaw = -1e-8f }, cfg, Dt).Yaw;
            Assert.AreEqual(0f, tiny);
            Assert.IsTrue(float.IsPositiveInfinity(1f / tiny));
            Assert.Less(PlayerMovement.Step(Grounded(), new MovementInput { Yaw = 359.9999f }, cfg, Dt).Yaw, 360f);
        }

        [Test]
        public void Move_HostileMagnitudesStayWithinSprintSpeed()
        {
            var cfg = MovementSettings.Default;
            foreach (var move in new[]
            {
                new Vector2(float.MaxValue, float.MaxValue), new Vector2(1e30f, 0), new Vector2(1e19f, 1e19f),
                new Vector2(-float.MaxValue, 0),
            })
            {
                var r = PlayerMovement.Step(Grounded(), new MovementInput { Move = move, Sprint = true }, cfg, Dt);
                AssertFinite(r);
                Assert.LessOrEqual(HorizontalSpeed(r), cfg.SprintSpeed + Tol, move.ToString());
            }
        }

        [Test]
        public void AimSpeedMultiplier_IsClampedToZeroOne()
        {
            var cfg = MovementSettings.Default;
            var input = Forward();
            input.Aim = true;
            cfg.AimSpeedMultiplier = 5f;
            Assert.AreEqual(cfg.WalkSpeed, HorizontalSpeed(PlayerMovement.Step(Grounded(), input, cfg, Dt)), Tol);
            cfg.AimSpeedMultiplier = -1f;
            Assert.AreEqual(0f, HorizontalSpeed(PlayerMovement.Step(Grounded(), input, cfg, Dt)), Tol);
        }

        [Test]
        public void Airborne_GradualAccelerationIsScaledByAirControl()
        {
            var cfg = MovementSettings.Default;
            cfg.InstantAcceleration = false;
            cfg.AirControl = 0.5f;
            var r = PlayerMovement.Step(Airborne(), Forward(), cfg, Dt);
            Assert.AreEqual(cfg.Acceleration * 0.5f * Dt, HorizontalSpeed(r), Tol);
        }

        [Test]
        public void Airborne_InstantMovesHalfwayWithHalfAirControl()
        {
            var cfg = MovementSettings.Default;
            cfg.InstantAcceleration = true;
            cfg.AirControl = 0.5f;
            var r = PlayerMovement.Step(Airborne(new Vector3(0, 0, 2f)), Forward(), cfg, Dt);
            Assert.AreEqual((2f + cfg.WalkSpeed) * 0.5f, r.Velocity.z, Tol);
        }

        [Test]
        public void OverflowingSettings_ReturnFiniteResult()
        {
            var input = new MovementInput { Move = Vector2.one, Sprint = true, Jump = true };
            var huge = MovementSettings.Default;
            huge.WalkSpeed = 3e38f;
            huge.SprintSpeed = 3e38f;
            AssertFinite(PlayerMovement.Step(Grounded(), input, huge, Dt));
            AssertFinite(PlayerMovement.Step(Airborne(), input, huge, Dt));

            huge = MovementSettings.Default;
            huge.Gravity = 3e38f;
            huge.JumpHeight = 3e38f;
            AssertFinite(PlayerMovement.Step(Grounded(), input, huge, Dt));
            AssertFinite(PlayerMovement.Step(Airborne(), input, huge, Dt));
        }

        [Test]
        public void NonFiniteStateVelocity_IsTreatedAsZero()
        {
            var cfg = MovementSettings.Default;
            foreach (var bad in new[] { new Vector3(float.NaN, 0, 0), new Vector3(0, float.PositiveInfinity, 0), new Vector3(0, 0, float.NegativeInfinity) })
            {
                var g = Grounded();
                g.Velocity = bad;
                AssertFinite(PlayerMovement.Step(g, Forward(), cfg, Dt));
                var a = Airborne(bad);
                var r = PlayerMovement.Step(a, Forward(), cfg, Dt);
                AssertFinite(r);
                Assert.AreEqual(-cfg.Gravity * Dt, r.Velocity.y, Tol);
            }
        }

        [Test]
        public void Replay_SameSequenceGivesIdenticalFinalState()
        {
            var cfg = MovementSettings.Default;
            cfg.InstantAcceleration = false;

            MovementState Run()
            {
                var state = Grounded(10f);
                for (int i = 0; i < 60; i++)
                {
                    var input = new MovementInput
                    {
                        Move = new Vector2(Mathf.Sin(i * 0.37f), Mathf.Cos(i * 0.91f) * 1.5f),
                        Sprint = i % 7 < 3,
                        Aim = i % 11 == 0,
                        Jump = i % 5 == 0,
                        Yaw = i * 17.3f - 200f,
                    };
                    state = PlayerMovement.Step(state, input, cfg, Dt);
                    state.IsGrounded = i % 4 != 0;
                }
                return state;
            }

            var a = Run();
            var b = Run();
            Assert.IsTrue(a.Velocity == b.Velocity);
            Assert.IsTrue(a.Yaw == b.Yaw);
            Assert.AreEqual(a.IsGrounded, b.IsGrounded);
            AssertFinite(a);
        }
    }
}
