using NUnit.Framework;
using UnityEngine;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Tests.EditMode
{
    public class WaterProjectilesTests
    {
        static readonly WeaponSettings S = WeaponSettings.Default;
        const float Dt = 1f / 30f;

        [Test]
        public void Create_SetsFieldsFromSettings()
        {
            var p = WaterProjectiles.Create(new Vector3(1, 2, 3), new Vector3(0, 0, 4), S, 7, 2, 11u);

            Assert.AreEqual(new Vector3(1, 2, 3), p.Position);
            Assert.AreEqual(S.ProjectileSpeed, p.Velocity.magnitude, 1e-4f);
            Assert.AreEqual(Vector3.forward * S.ProjectileSpeed, p.Velocity);
            Assert.AreEqual(S.LifetimeTicks, p.RemainingTicks);
            Assert.AreEqual(S.WaterPerProjectile, p.Water);
            Assert.AreEqual(7, p.OwnerId);
            Assert.AreEqual(2, p.TeamId);
            Assert.AreEqual(11u, p.ShotIndex);
            Assert.IsTrue(p.IsAlive);
        }

        [Test]
        public void Create_InvalidDirection_UsesForward()
        {
            Assert.AreEqual(Vector3.forward * S.ProjectileSpeed, WaterProjectiles.Create(Vector3.zero, Vector3.zero, S, 0, 0, 0u).Velocity);
            Assert.AreEqual(Vector3.forward * S.ProjectileSpeed, WaterProjectiles.Create(Vector3.zero, new Vector3(float.NaN, 1, 1), S, 0, 0, 0u).Velocity);
        }

        [Test]
        public void Step_MatchesSemiImplicitEulerClosedForm()
        {
            var dir = new Vector3(0.3f, 0.2f, 1f).normalized;
            var start = new Vector3(0, 1.5f, 0);
            var p = WaterProjectiles.Create(start, dir, S, 1, 0, 0u);
            var v0 = p.Velocity;

            const int n = 20;
            for (int i = 0; i < n; i++)
                p = WaterProjectiles.Step(p, S, Dt);

            float expectedY = start.y + v0.y * n * Dt - S.Gravity * Dt * Dt * n * (n + 1) / 2f;
            Assert.AreEqual(start.x + v0.x * n * Dt, p.Position.x, 1e-3f);
            Assert.AreEqual(expectedY, p.Position.y, 1e-3f);
            Assert.AreEqual(start.z + v0.z * n * Dt, p.Position.z, 1e-3f);
            Assert.AreEqual(v0.y - S.Gravity * n * Dt, p.Velocity.y, 1e-3f);
            Assert.AreEqual(S.LifetimeTicks - n, p.RemainingTicks);
        }

        [Test]
        public void Step_DropsBelowStraightLine_AsTimePasses()
        {
            var p = WaterProjectiles.Create(Vector3.zero, Vector3.forward, S, 1, 0, 0u);
            for (int i = 0; i < 20; i++)
                p = WaterProjectiles.Step(p, S, Dt);
            Assert.Less(p.Position.y, 0f);
        }

        [Test]
        public void Step_DiesAfterLifetime_AndDeadProjectileIsUnchanged()
        {
            var p = WaterProjectiles.Create(Vector3.zero, Vector3.forward, S, 1, 0, 0u);
            for (int i = 0; i < S.LifetimeTicks; i++)
            {
                Assert.IsTrue(p.IsAlive, $"tick {i}");
                p = WaterProjectiles.Step(p, S, Dt);
            }

            Assert.IsFalse(p.IsAlive);
            Assert.AreEqual(0, p.RemainingTicks);
            Assert.AreEqual(p, WaterProjectiles.Step(p, S, Dt));
        }

        [Test]
        public void Step_InvalidDelta_ReturnsUnchanged()
        {
            var p = WaterProjectiles.Create(Vector3.zero, Vector3.forward, S, 1, 0, 0u);
            foreach (var bad in new[] { 0f, -Dt, float.NaN, float.PositiveInfinity })
                Assert.AreEqual(p, WaterProjectiles.Step(p, S, bad));
        }

        [Test]
        public void Step_HugeDelta_IsCappedToMaxStep()
        {
            var p = WaterProjectiles.Create(Vector3.zero, Vector3.forward, S, 1, 0, 0u);
            var huge = WaterProjectiles.Step(p, S, 1000f);
            var capped = WaterProjectiles.Step(p, S, WaterProjectiles.MaxStepSeconds);
            Assert.AreEqual(capped, huge);
        }

        [Test]
        public void Step_ZeroGravity_FliesStraight()
        {
            var settings = S;
            settings.Gravity = 0f;
            var p = WaterProjectiles.Create(Vector3.zero, Vector3.forward, settings, 1, 0, 0u);
            for (int i = 0; i < 10; i++)
                p = WaterProjectiles.Step(p, settings, Dt);
            Assert.AreEqual(0f, p.Position.y, 1e-5f);
            Assert.AreEqual(settings.ProjectileSpeed * 10 * Dt, p.Position.z, 1e-3f);
        }

        [Test]
        public void Step_NegativeGravity_TreatedAsZero()
        {
            var settings = S;
            settings.Gravity = -9f;
            var p = WaterProjectiles.Create(Vector3.zero, Vector3.forward, settings, 1, 0, 0u);
            p = WaterProjectiles.Step(p, settings, Dt);
            Assert.AreEqual(0f, p.Position.y, 1e-6f);
        }

        [Test]
        public void IsAlive_FalseForNonFinitePosition()
        {
            var p = WaterProjectiles.Create(new Vector3(float.NaN, 0, 0), Vector3.forward, S, 1, 0, 0u);
            Assert.IsFalse(p.IsAlive);
        }

        [Test]
        public void Step_Deterministic()
        {
            var a = WaterProjectiles.Create(Vector3.up, new Vector3(1, 0.3f, 2), S, 1, 0, 0u);
            var b = a;
            for (int i = 0; i < 30; i++)
            {
                a = WaterProjectiles.Step(a, S, Dt);
                b = WaterProjectiles.Step(b, S, Dt);
            }
            Assert.AreEqual(a, b);
        }
    }
}
