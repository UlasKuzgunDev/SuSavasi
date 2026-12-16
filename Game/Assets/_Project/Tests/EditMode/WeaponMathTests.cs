using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using WaterWar.Gameplay.Movement;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Tests.EditMode
{
    public class WeaponMathTests
    {
        static readonly WeaponSettings S = WeaponSettings.Default;
        static readonly MovementInput Move = new MovementInput { Yaw = 10f };
        static readonly WeaponInput Fire = new WeaponInput { Fire = true, Pitch = 5f };
        static readonly WeaponInput Idle = new WeaponInput { Fire = false, Pitch = 5f };

        static WeaponState Full() => new WeaponState { Water = S.Capacity };

        [Test]
        public void DefaultState_IsEmptyTank_FireIsEmpty()
        {
            var next = WeaponMath.TryFire(default, Fire, Move, S, out var result);

            Assert.AreEqual(FireOutcome.Empty, result.Outcome);
            Assert.IsFalse(result.Fired);
            Assert.AreEqual(0, result.WaterSpent);
            Assert.AreEqual(0, next.Water);
            Assert.AreEqual(0u, next.ShotIndex);
        }

        [Test]
        public void Fire_SpendsWater_SetsCooldown_IncrementsShotIndex()
        {
            var next = WeaponMath.TryFire(Full(), Fire, Move, S, out var result);

            Assert.IsTrue(result.Fired);
            Assert.AreEqual(S.WaterPerShot, result.WaterSpent);
            Assert.AreEqual(0u, result.ShotIndex);
            Assert.AreEqual(S.Capacity - S.WaterPerShot, next.Water);
            Assert.AreEqual(S.FireIntervalTicks, next.CooldownTicks);
            Assert.AreEqual(1u, next.ShotIndex);
        }

        [Test]
        public void Fire_NotRequested_DoesNothing()
        {
            var next = WeaponMath.TryFire(Full(), Idle, Move, S, out var result);

            Assert.AreEqual(FireOutcome.NotRequested, result.Outcome);
            Assert.AreEqual(S.Capacity, next.Water);
            Assert.AreEqual(0, next.CooldownTicks);
        }

        [Test]
        public void Cooldown_CountsDown_FiresAgainAtInterval()
        {
            var state = Full();
            state = WeaponMath.TryFire(state, Fire, Move, S, out _);

            for (int i = 1; i < S.FireIntervalTicks; i++)
            {
                state = WeaponMath.TryFire(state, Fire, Move, S, out var r);
                Assert.AreEqual(FireOutcome.Cooldown, r.Outcome, $"tick +{i}");
            }

            state = WeaponMath.TryFire(state, Fire, Move, S, out var again);
            Assert.IsTrue(again.Fired);
            Assert.AreEqual(1u, again.ShotIndex);
        }

        [Test]
        public void Cooldown_CountsDownEvenWithoutFireInput()
        {
            var state = WeaponMath.TryFire(Full(), Fire, Move, S, out _);

            for (int i = 0; i < S.FireIntervalTicks; i++)
                state = WeaponMath.TryFire(state, Idle, Move, S, out _);

            Assert.AreEqual(0, state.CooldownTicks);
            WeaponMath.TryFire(state, Fire, Move, S, out var r);
            Assert.IsTrue(r.Fired);
        }

        [Test]
        public void ReleaseAndRepress_DoesNotSkipCooldown()
        {
            var state = WeaponMath.TryFire(Full(), Fire, Move, S, out _);
            state = WeaponMath.TryFire(state, Idle, Move, S, out _);
            state = WeaponMath.TryFire(state, Fire, Move, S, out var r);

            Assert.AreEqual(FireOutcome.Cooldown, r.Outcome);
        }

        [Test]
        public void HoldFire_FullTank_FiresExactlyThirtyShotsInFourSeconds()
        {
            var state = Full();
            int shots = 0;
            for (int tick = 0; tick < 120; tick++)
            {
                state = WeaponMath.TryFire(state, Fire, Move, S, out var r);
                if (r.Fired)
                {
                    Assert.AreEqual(0, tick % S.FireIntervalTicks, "cadence");
                    shots++;
                }
            }

            Assert.AreEqual(30, shots);
            Assert.AreEqual(0, state.Water);
            Assert.AreEqual(30u, state.ShotIndex);
        }

        [Test]
        public void HoldFire_AfterEmpty_StaysEmpty()
        {
            var state = new WeaponState { Water = S.WaterPerShot };
            state = WeaponMath.TryFire(state, Fire, Move, S, out var first);
            Assert.IsTrue(first.Fired);

            for (int i = 0; i < S.FireIntervalTicks + 3; i++)
                state = WeaponMath.TryFire(state, Fire, Move, S, out _);

            WeaponMath.TryFire(state, Fire, Move, S, out var r);
            Assert.AreEqual(FireOutcome.Empty, r.Outcome);
            Assert.AreEqual(0, state.Water);
        }

        [Test]
        public void NotEnoughWaterForOneShot_IsEmpty_WaterKept()
        {
            var state = new WeaponState { Water = S.WaterPerShot - 1 };
            var next = WeaponMath.TryFire(state, Fire, Move, S, out var r);

            Assert.AreEqual(FireOutcome.Empty, r.Outcome);
            Assert.AreEqual(S.WaterPerShot - 1, next.Water);
        }

        [Test]
        public void InvalidPitchOrYaw_BlocksFire()
        {
            foreach (var bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                WeaponMath.TryFire(Full(), new WeaponInput { Fire = true, Pitch = bad }, Move, S, out var a);
                WeaponMath.TryFire(Full(), Fire, new MovementInput { Yaw = bad }, S, out var b);
                Assert.AreEqual(FireOutcome.NotRequested, a.Outcome);
                Assert.AreEqual(FireOutcome.NotRequested, b.Outcome);
            }
        }

        [Test]
        public void SprintAndAim_DoNotBlockFire()
        {
            var movement = new MovementInput { Yaw = 0f, Sprint = true, Aim = true };
            WeaponMath.TryFire(Full(), Fire, movement, S, out var r);
            Assert.IsTrue(r.Fired);
        }

        [Test]
        public void Sanitize_CorruptStateAndSettings()
        {
            var state = new WeaponState { Water = S.Capacity * 10, CooldownTicks = -5 };
            var settings = S;
            settings.WaterPerShot = 0;
            settings.FireIntervalTicks = -3;

            var next = WeaponMath.TryFire(state, Fire, Move, settings, out var r);

            Assert.IsTrue(r.Fired);
            Assert.AreEqual(1, r.WaterSpent);
            Assert.AreEqual(S.Capacity - 1, next.Water);
            Assert.AreEqual(1, next.CooldownTicks);
        }

        [Test]
        public void CorruptHugeCooldown_IsCappedToInterval()
        {
            var state = new WeaponState { Water = S.Capacity, CooldownTicks = 100000 };
            for (int i = 0; i < S.FireIntervalTicks; i++)
                state = WeaponMath.TryFire(state, Idle, Move, S, out _);
            Assert.AreEqual(0, state.CooldownTicks);
        }

        [Test]
        public void Replay_SameInputs_SameResult()
        {
            var a = Full();
            var b = Full();
            for (int tick = 0; tick < 100; tick++)
            {
                var input = new WeaponInput { Fire = tick % 7 != 0, Pitch = tick };
                a = WeaponMath.TryFire(a, input, Move, S, out var ra);
                b = WeaponMath.TryFire(b, input, Move, S, out var rb);
                Assert.AreEqual(a, b);
                Assert.AreEqual(ra.Outcome, rb.Outcome);
            }
        }

        [Test]
        public void AddWater_ClampsToCapacity()
        {
            var state = new WeaponState { Water = S.Capacity - 10 };
            Assert.AreEqual(S.Capacity, WeaponMath.AddWater(state, 500, S).Water);
            Assert.AreEqual(S.Capacity - 5, WeaponMath.AddWater(state, 5, S).Water);
        }

        [Test]
        public void AddWater_IgnoresNonPositive_AndSurvivesOverflow()
        {
            var state = new WeaponState { Water = 100 };
            Assert.AreEqual(100, WeaponMath.AddWater(state, 0, S).Water);
            Assert.AreEqual(100, WeaponMath.AddWater(state, -50, S).Water);
            Assert.AreEqual(S.Capacity, WeaponMath.AddWater(state, int.MaxValue, S).Water);
        }

        [Test]
        public void AddWater_KeepsOtherFields()
        {
            var state = new WeaponState { Water = 0, CooldownTicks = 2, ShotIndex = 9 };
            var next = WeaponMath.AddWater(state, 40, S);
            Assert.AreEqual(2, next.CooldownTicks);
            Assert.AreEqual(9u, next.ShotIndex);
        }

        [Test]
        public void Refill_AddsRefillPerTick()
        {
            var state = new WeaponState { Water = 100, CooldownTicks = 2, ShotIndex = 9 };
            var next = WeaponMath.Refill(state, S);
            Assert.AreEqual(100 + S.RefillPerTick, next.Water);
            Assert.AreEqual(2, next.CooldownTicks);
            Assert.AreEqual(9u, next.ShotIndex);
        }

        [Test]
        public void Refill_ClampsAtCapacity_AndFullTankUnchanged()
        {
            var nearFull = new WeaponState { Water = S.Capacity - 1 };
            Assert.AreEqual(S.Capacity, WeaponMath.Refill(nearFull, S).Water);
            var full = new WeaponState { Water = S.Capacity };
            Assert.AreEqual(full, WeaponMath.Refill(full, S));
        }

        [Test]
        public void Refill_FromEmpty_TakesAboutThreeSeconds()
        {
            var state = new WeaponState();
            int ticks = 0;
            while (state.Water < S.Capacity && ticks < 10000)
            {
                state = WeaponMath.Refill(state, S);
                ticks++;
            }
            float seconds = ticks / (float)WeaponSettings.AssumedTickRate;
            Assert.That(seconds, Is.InRange(2.5f, 3.5f));
        }

        [Test]
        public void Refill_BadRefillRate_IsSanitizedToAtLeastOne()
        {
            var bad = S;
            bad.RefillPerTick = -5;
            Assert.AreEqual(1, WeaponMath.Refill(new WeaponState(), bad).Water);
            bad.RefillPerTick = 0;
            Assert.AreEqual(1, WeaponMath.Refill(new WeaponState(), bad).Water);
        }

        [Test]
        public void Seed_IsDeterministic_AndDependsOnPlayerAndShot()
        {
            Assert.AreEqual(WeaponMath.ComputeSeed(3, 7), WeaponMath.ComputeSeed(3, 7));
            Assert.AreNotEqual(WeaponMath.ComputeSeed(3, 7), WeaponMath.ComputeSeed(4, 7));
            Assert.AreNotEqual(WeaponMath.ComputeSeed(3, 7), WeaponMath.ComputeSeed(3, 8));
        }

        [Test]
        public void Seed_NoCollisionsInSmallRange()
        {
            var seen = new HashSet<uint>();
            for (int player = 0; player < 20; player++)
                for (uint shot = 0; shot < 500; shot++)
                    Assert.IsTrue(seen.Add(WeaponMath.ComputeSeed(player, shot)), $"collision p{player} s{shot}");
        }

        [Test]
        public void SpreadOffset_InsideUnitDisk_AndCoversAllQuadrants()
        {
            int[] quadrants = new int[4];
            const int n = 4000;
            for (uint seed = 0; seed < n; seed++)
            {
                var o = WeaponMath.SpreadOffset(seed);
                Assert.LessOrEqual(o.sqrMagnitude, 1.0001f);
                quadrants[(o.x >= 0 ? 0 : 1) + (o.y >= 0 ? 0 : 2)]++;
            }

            foreach (var q in quadrants)
                Assert.Greater(q, n / 8);
        }

        [Test]
        public void SpreadOffset_SameSeedSameOffset()
        {
            Assert.AreEqual(WeaponMath.SpreadOffset(12345u), WeaponMath.SpreadOffset(12345u));
        }

        [Test]
        public void ApplySpread_ZeroSpread_ReturnsNormalizedDirection()
        {
            var result = WeaponMath.ApplySpread(new Vector3(0f, 0f, 5f), 0f, 99u);
            Assert.AreEqual(Vector3.forward, result);
        }

        [Test]
        public void ApplySpread_StaysInsideCone_AndVaries()
        {
            var dir = new Vector3(0.3f, -0.2f, 1f).normalized;
            var results = new HashSet<Vector3>();
            for (uint seed = 0; seed < 500; seed++)
            {
                var result = WeaponMath.ApplySpread(dir, 2.5f, seed);
                Assert.AreEqual(1f, result.magnitude, 1e-4f);
                Assert.LessOrEqual(Vector3.Angle(dir, result), 2.5f + 0.01f);
                results.Add(result);
            }
            Assert.Greater(results.Count, 400);
        }

        [Test]
        public void ApplySpread_StraightUp_DoesNotBreak()
        {
            var result = WeaponMath.ApplySpread(Vector3.up, 3f, 5u);
            Assert.IsFalse(float.IsNaN(result.x) || float.IsNaN(result.y) || float.IsNaN(result.z));
            Assert.LessOrEqual(Vector3.Angle(Vector3.up, result), 3.01f);
        }

        [Test]
        public void ApplySpread_InvalidDirection_ReturnsForward()
        {
            Assert.AreEqual(Vector3.forward, WeaponMath.ApplySpread(Vector3.zero, 2f, 1u));
            Assert.AreEqual(Vector3.forward, WeaponMath.ApplySpread(new Vector3(float.NaN, 0f, 0f), 2f, 1u));
        }

        [Test]
        public void ApplySpread_InvalidSpread_ReturnsDirection()
        {
            Assert.AreEqual(Vector3.forward, WeaponMath.ApplySpread(Vector3.forward, float.NaN, 1u));
            Assert.AreEqual(Vector3.forward, WeaponMath.ApplySpread(Vector3.forward, -4f, 1u));
        }

        [Test]
        public void SpreadFor_PicksHipOrAim()
        {
            Assert.AreEqual(S.HipSpreadDegrees, WeaponMath.SpreadFor(false, S));
            Assert.AreEqual(0f, WeaponMath.SpreadFor(true, S));
        }
    }
}
