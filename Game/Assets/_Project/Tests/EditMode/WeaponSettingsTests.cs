using NUnit.Framework;
using UnityEngine;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Tests.EditMode
{
    public class WeaponSettingsTests
    {
        [Test]
        public void Default_MatchesAgreedStartingValues()
        {
            var d = WeaponSettings.Default;
            Assert.AreEqual(1200, d.Capacity);
            Assert.AreEqual(40, d.WaterPerShot);
            Assert.AreEqual(4, d.FireIntervalTicks);
            Assert.AreEqual(30f, d.ProjectileSpeed);
            Assert.AreEqual(8f, d.Gravity);
            Assert.AreEqual(36, d.LifetimeTicks);
            Assert.AreEqual(2.5f, d.HipSpreadDegrees);
            Assert.AreEqual(0f, d.AimSpreadDegrees);
            Assert.AreEqual(new Vector3(0.18f, 0.97f, 0.56f), d.MuzzleOffset);
            Assert.AreEqual(new Vector3(0.14f, 1.11f, 0.64f), d.AimMuzzleOffset);
        }

        [Test]
        public void Default_FullTankLastsAboutFourSeconds()
        {
            var d = WeaponSettings.Default;
            float seconds = d.Capacity / d.WaterPerShot * d.FireIntervalTicks / (float)WeaponSettings.AssumedTickRate;
            Assert.AreEqual(4f, seconds, 0.01f);
        }

        [Test]
        public void Sanitize_ClampsNegativesAndNaN()
        {
            var bad = new WeaponSettings
            {
                Capacity = -5, WaterPerShot = -1, FireIntervalTicks = 0, ProjectileSpeed = float.NaN,
                Gravity = -3f, LifetimeTicks = -1, HipSpreadDegrees = 999f, AimSpreadDegrees = -1f,
                WaterPerProjectile = -4, MuzzleOffset = new Vector3(float.NaN, 0, 0), AimMuzzleOffset = new Vector3(0, float.PositiveInfinity, 0),
                AimConvergenceDistance = float.PositiveInfinity, MaxAimDistance = 0f,
            };

            var s = WeaponSettings.Sanitize(bad);

            Assert.AreEqual(0, s.Capacity);
            Assert.AreEqual(1, s.WaterPerShot);
            Assert.AreEqual(1, s.FireIntervalTicks);
            Assert.AreEqual(WeaponSettings.Default.ProjectileSpeed, s.ProjectileSpeed);
            Assert.AreEqual(0f, s.Gravity);
            Assert.AreEqual(1, s.LifetimeTicks);
            Assert.AreEqual(45f, s.HipSpreadDegrees);
            Assert.AreEqual(0f, s.AimSpreadDegrees);
            Assert.AreEqual(0, s.WaterPerProjectile);
            Assert.AreEqual(WeaponSettings.Default.MuzzleOffset, s.MuzzleOffset);
            Assert.AreEqual(WeaponSettings.Default.AimMuzzleOffset, s.AimMuzzleOffset);
            Assert.AreEqual(WeaponSettings.Default.AimConvergenceDistance, s.AimConvergenceDistance);
            Assert.AreEqual(1f, s.MaxAimDistance);
        }

        [Test]
        public void Sanitize_DefaultIsUnchanged()
        {
            Assert.AreEqual(WeaponSettings.Default, WeaponSettings.Sanitize(WeaponSettings.Default));
        }

        [Test]
        public void FireIntervalTicksFor_RoundsAndClamps()
        {
            Assert.AreEqual(4, WeaponSettings.FireIntervalTicksFor(8f, 30));
            Assert.AreEqual(30, WeaponSettings.FireIntervalTicksFor(1f, 30));
            Assert.AreEqual(1, WeaponSettings.FireIntervalTicksFor(1000f, 30));
            Assert.AreEqual(1, WeaponSettings.FireIntervalTicksFor(0f, 30));
            Assert.AreEqual(1, WeaponSettings.FireIntervalTicksFor(float.NaN, 30));
            Assert.AreEqual(1, WeaponSettings.FireIntervalTicksFor(8f, 0));
        }
    }
}
