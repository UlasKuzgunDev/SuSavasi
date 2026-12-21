using NUnit.Framework;
using UnityEngine;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Tests.EditMode
{
    public class AimGeometryTests
    {
        static readonly CameraGeometrySettings G = CameraGeometrySettings.Default;
        static readonly WeaponSettings W = WeaponSettings.Default;

        static void AssertVector(Vector3 expected, Vector3 actual, float tolerance = 1e-4f)
        {
            Assert.AreEqual(expected.x, actual.x, tolerance, $"x ({actual})");
            Assert.AreEqual(expected.y, actual.y, tolerance, $"y ({actual})");
            Assert.AreEqual(expected.z, actual.z, tolerance, $"z ({actual})");
        }

        [Test]
        public void Pivot_IsRootPlusHeight()
        {
            AssertVector(new Vector3(1, 1 + G.PivotHeight, 2), AimGeometry.Pivot(new Vector3(1, 1, 2), G));
        }

        [Test]
        public void CameraRay_FacingForward_Normal()
        {
            var ray = AimGeometry.CameraRay(Vector3.zero, 0f, 0f, false, G);

            AssertVector(new Vector3(0.6f, 1.6f, -3.5f), ray.origin);
            AssertVector(Vector3.forward, ray.direction);
        }

        [Test]
        public void CameraRay_Aiming_UsesAimValues()
        {
            var ray = AimGeometry.CameraRay(Vector3.zero, 0f, 0f, true, G);

            AssertVector(new Vector3(0.7f, 1.6f, -1.6f), ray.origin);
        }

        [Test]
        public void CameraRay_Yaw90_ShoulderUsesHeadingOnly()
        {
            var ray = AimGeometry.CameraRay(Vector3.zero, 90f, 0f, false, G);

            AssertVector(Vector3.right, ray.direction);
            AssertVector(new Vector3(-3.5f, 1.6f, -0.6f), ray.origin);
        }

        [Test]
        public void CameraRay_PitchDown_CameraGoesUpAndBack_ShoulderIgnoresPitch()
        {
            var ray = AimGeometry.CameraRay(Vector3.zero, 0f, 30f, false, G);
            float sin = Mathf.Sin(30f * Mathf.Deg2Rad);
            float cos = Mathf.Cos(30f * Mathf.Deg2Rad);

            AssertVector(new Vector3(0f, -sin, cos), ray.direction);
            AssertVector(new Vector3(0.6f, 1.6f + sin * 3.5f, -cos * 3.5f), ray.origin);
        }

        [Test]
        public void CameraRay_PitchIsClamped()
        {
            var up = AimGeometry.CameraRay(Vector3.zero, 0f, -89f, false, G);
            var expected = AimGeometry.CameraRay(Vector3.zero, 0f, G.MinPitch, false, G);

            AssertVector(expected.origin, up.origin);
            AssertVector(expected.direction, up.direction);
        }

        [Test]
        public void CameraRay_InvalidAngles_FallBackToZero()
        {
            var bad = AimGeometry.CameraRay(Vector3.zero, float.NaN, float.PositiveInfinity, false, G);
            var zero = AimGeometry.CameraRay(Vector3.zero, 0f, 0f, false, G);

            AssertVector(zero.origin, bad.origin);
            AssertVector(zero.direction, bad.direction);
        }

        [Test]
        public void TrySanitizeAngles_ValidatesClampsAndWraps()
        {
            Assert.IsFalse(AimGeometry.TrySanitizeAngles(float.NaN, 0f, G, out _, out _));
            Assert.IsFalse(AimGeometry.TrySanitizeAngles(0f, float.NegativeInfinity, G, out _, out _));

            Assert.IsTrue(AimGeometry.TrySanitizeAngles(-90f, 500f, G, out float yaw, out float pitch));
            Assert.AreEqual(270f, yaw, 1e-3f);
            Assert.AreEqual(G.MaxPitch, pitch);
        }

        [Test]
        public void TrySanitizeAngles_SwapsReversedLimits()
        {
            var g = G;
            g.MinPitch = 70f;
            g.MaxPitch = -40f;
            AimGeometry.TrySanitizeAngles(0f, -100f, g, out _, out float pitch);
            Assert.AreEqual(-40f, pitch);
        }

        [Test]
        public void MuzzlePosition_RotatesOffsetByYaw()
        {
            var o = W.MuzzleOffset;
            AssertVector(o, AimGeometry.MuzzlePosition(Vector3.zero, 0f, false, W));
            AssertVector(new Vector3(o.z, o.y, -o.x), AimGeometry.MuzzlePosition(Vector3.zero, 90f, false, W));
            AssertVector(new Vector3(10f + o.x, o.y, o.z), AimGeometry.MuzzlePosition(new Vector3(10, 0, 0), 0f, false, W));
            AssertVector(o, AimGeometry.MuzzlePosition(Vector3.zero, float.NaN, false, W));
        }

        [Test]
        public void MuzzlePosition_Aiming_UsesAimOffset_NotAiming_UsesHipOffset()
        {
            var w = W;
            w.MuzzleOffset = new Vector3(0.5f, 0.8f, 0.3f);
            w.AimMuzzleOffset = new Vector3(0.2f, 1.6f, 0.4f);

            AssertVector(w.MuzzleOffset, AimGeometry.MuzzlePosition(Vector3.zero, 0f, false, w));
            AssertVector(w.AimMuzzleOffset, AimGeometry.MuzzlePosition(Vector3.zero, 0f, true, w));
            AssertVector(new Vector3(0.4f, 1.6f, -0.2f), AimGeometry.MuzzlePosition(Vector3.zero, 90f, true, w));
        }

        [Test]
        public void MuzzlePosition_NonFiniteAimOffset_FallsBackToDefault()
        {
            var w = W;
            w.AimMuzzleOffset = new Vector3(float.NaN, 0f, 0f);
            AssertVector(WeaponSettings.Default.AimMuzzleOffset, AimGeometry.MuzzlePosition(Vector3.zero, 0f, true, w));
        }

        [Test]
        public void TryBuildProjectile_StartsAtMuzzleMatchingAimFlag()
        {
            var w = W;
            w.AimMuzzleOffset = new Vector3(0.2f, 1.6f, 0.4f);
            w.AimSpreadDegrees = 0f;
            AimGeometry.TryBuildProjectile(Vector3.zero, 0f, 0f, true, 20f, G, w, 1, 0, 0u, out var aimed);
            AimGeometry.TryBuildProjectile(Vector3.zero, 0f, 0f, false, 20f, G, w, 1, 0, 0u, out var hip);
            AssertVector(w.AimMuzzleOffset, aimed.Position);
            AssertVector(w.MuzzleOffset, hip.Position);
        }

        [Test]
        public void AimPoint_UsesHitDistance_OrConvergence_AndClamps()
        {
            var ray = new Ray(new Vector3(0, 1, 0), Vector3.forward);

            AssertVector(new Vector3(0, 1, 10), AimGeometry.AimPoint(ray, 10f, W));
            AssertVector(new Vector3(0, 1, W.AimConvergenceDistance), AimGeometry.AimPoint(ray, float.NaN, W));
            AssertVector(new Vector3(0, 1, W.AimConvergenceDistance), AimGeometry.AimPoint(ray, -1f, W));
            AssertVector(new Vector3(0, 1, W.MaxAimDistance), AimGeometry.AimPoint(ray, 9999f, W));
        }

        [Test]
        public void ShotDirection_PointsFromMuzzleToAimPoint()
        {
            var dir = AimGeometry.ShotDirection(new Vector3(0, 0, 0), new Vector3(0, 0, 10), Vector3.forward);
            AssertVector(Vector3.forward, dir);

            var up = AimGeometry.ShotDirection(Vector3.zero, new Vector3(0, 10, 10), Vector3.forward);
            AssertVector(new Vector3(0, 1, 1).normalized, up);
        }

        [Test]
        public void ShotDirection_AimPointBehindMuzzleOrOnTop_FallsBackToCameraForward()
        {
            var behind = AimGeometry.ShotDirection(new Vector3(0, 0, 5), new Vector3(0, 0, 1), Vector3.forward);
            var onTop = AimGeometry.ShotDirection(Vector3.one, Vector3.one, Vector3.right);
            var nan = AimGeometry.ShotDirection(Vector3.zero, new Vector3(float.NaN, 0, 0), Vector3.up);

            AssertVector(Vector3.forward, behind);
            AssertVector(Vector3.right, onTop);
            AssertVector(Vector3.up, nan);
        }

        [Test]
        public void TryBuildProjectile_Aiming_NoSpread_StraightLineReachesAimPoint()
        {
            var w = W;
            w.Gravity = 0f;
            var root = new Vector3(3, 0, -2);
            Assert.IsTrue(AimGeometry.TryBuildProjectile(root, 25f, 8f, true, 20f, G, w, 1, 0, 0u, out var p));

            var ray = AimGeometry.CameraRay(root, 25f, 8f, true, G);
            var aimPoint = ray.GetPoint(20f);
            float t = Vector3.Dot(aimPoint - p.Position, p.Velocity.normalized);
            var closest = p.Position + p.Velocity.normalized * t;

            Assert.AreEqual(0f, Vector3.Distance(closest, aimPoint), 1e-3f);
            Assert.AreEqual(w.ProjectileSpeed, p.Velocity.magnitude, 1e-3f);
            AssertVector(AimGeometry.MuzzlePosition(root, 25f, true, w), p.Position);
        }

        [Test]
        public void TryBuildProjectile_Hip_SpreadStaysInsideCone_AndDiffersPerPlayer()
        {
            Assert.IsTrue(AimGeometry.TryBuildProjectile(Vector3.zero, 0f, 0f, false, 20f, G, W, 1, 0, 3u, out var hipA));
            Assert.IsTrue(AimGeometry.TryBuildProjectile(Vector3.zero, 0f, 0f, false, 20f, G, W, 2, 0, 3u, out var hipB));

            Assert.AreNotEqual(hipA.Velocity, hipB.Velocity);
            Assert.AreEqual(W.ProjectileSpeed, hipA.Velocity.magnitude, 1e-3f);
            Assert.IsTrue(AimGeometry.TryBuildProjectile(Vector3.zero, 0f, 0f, false, 20f, G, WithoutSpread(), 1, 0, 3u, out var hipNoSpread));
            Assert.LessOrEqual(Vector3.Angle(hipA.Velocity, hipNoSpread.Velocity), W.HipSpreadDegrees + 0.01f);
        }

        static WeaponSettings WithoutSpread()
        {
            var w = W;
            w.HipSpreadDegrees = 0f;
            return w;
        }

        [Test]
        public void TryBuildProjectile_SameInputs_SameProjectile()
        {
            AimGeometry.TryBuildProjectile(new Vector3(1, 0, 1), 40f, -10f, false, 15f, G, W, 4, 1, 9u, out var a);
            AimGeometry.TryBuildProjectile(new Vector3(1, 0, 1), 40f, -10f, false, 15f, G, W, 4, 1, 9u, out var b);
            Assert.AreEqual(a, b);
            Assert.AreEqual(4, a.OwnerId);
            Assert.AreEqual(1, a.TeamId);
            Assert.AreEqual(9u, a.ShotIndex);
        }

        [Test]
        public void TryBuildProjectile_InvalidAngles_ReturnsFalse()
        {
            Assert.IsFalse(AimGeometry.TryBuildProjectile(Vector3.zero, float.NaN, 0f, false, 10f, G, W, 1, 0, 0u, out var p));
            Assert.IsFalse(AimGeometry.TryBuildProjectile(Vector3.zero, 0f, float.NaN, false, 10f, G, W, 1, 0, 0u, out _));
            Assert.IsFalse(p.IsAlive);
        }

        [Test]
        public void TryBuildProjectile_NoRaycastHit_UsesConvergence()
        {
            var w = W;
            w.Gravity = 0f;
            AimGeometry.TryBuildProjectile(Vector3.zero, 0f, 0f, true, float.NaN, G, w, 1, 0, 0u, out var p);
            var aimPoint = AimGeometry.CameraRay(Vector3.zero, 0f, 0f, true, G).GetPoint(w.AimConvergenceDistance);
            float t = Vector3.Dot(aimPoint - p.Position, p.Velocity.normalized);
            Assert.AreEqual(0f, Vector3.Distance(p.Position + p.Velocity.normalized * t, aimPoint), 1e-3f);
        }

        [Test]
        public void TryMuzzleSweep_StartIsOnVerticalAxisAtMuzzleHeight()
        {
            var root = new Vector3(3f, 2f, -4f);
            Assert.IsTrue(AimGeometry.TryMuzzleSweep(root, 77f, false, W, out var from, out _));
            AssertVector(new Vector3(3f, 2f + W.MuzzleOffset.y, -4f), from);
            Assert.IsTrue(AimGeometry.TryMuzzleSweep(root, 77f, true, W, out from, out _));
            AssertVector(new Vector3(3f, 2f + W.AimMuzzleOffset.y, -4f), from);
        }

        [TestCase(0f, false)]
        [TestCase(33f, true)]
        [TestCase(-90f, false)]
        [TestCase(-450f, true)]
        [TestCase(725f, false)]
        [TestCase(360f, true)]
        public void TryMuzzleSweep_EndEqualsProjectileSpawn(float yaw, bool aiming)
        {
            var root = new Vector3(1f, 0.5f, 2f);
            Assert.IsTrue(AimGeometry.TryMuzzleSweep(root, yaw, aiming, W, out _, out var to));
            Assert.IsTrue(AimGeometry.TryBuildProjectile(root, yaw, 0f, aiming, float.NaN, G, W, 1, 0, 0u, out var p));
            AssertVector(p.Position, to);
        }

        [TestCase(0f, false)]
        [TestCase(123f, false)]
        [TestCase(-200f, true)]
        public void TryMuzzleSweep_SameHeight_HorizontalLengthIsMuzzleOffset(float yaw, bool aiming)
        {
            var offset = aiming ? W.AimMuzzleOffset : W.MuzzleOffset;
            AimGeometry.TryMuzzleSweep(Vector3.zero, yaw, aiming, W, out var from, out var to);
            Assert.AreEqual(from.y, to.y, 1e-5f);
            Assert.AreEqual(new Vector2(offset.x, offset.z).magnitude, new Vector2(to.x - from.x, to.z - from.z).magnitude, 1e-4f);
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void TryMuzzleSweep_InvalidYaw_ReturnsFalse_LikeTryBuildProjectile(float yaw)
        {
            Assert.IsFalse(AimGeometry.TryMuzzleSweep(Vector3.one, yaw, false, W, out _, out _));
            Assert.IsFalse(AimGeometry.TryBuildProjectile(Vector3.one, yaw, 0f, false, float.NaN, G, W, 1, 0, 0u, out _));
        }

        [Test]
        public void TryMuzzleSweep_BrokenSettings_EndEqualsProjectileSpawn()
        {
            var w = W;
            w.MuzzleOffset = new Vector3(float.NaN, -1f, float.PositiveInfinity);
            w.AimMuzzleOffset = new Vector3(0.1f, float.NaN, 0.2f);
            foreach (bool aiming in new[] { false, true })
            {
                Assert.IsTrue(AimGeometry.TryMuzzleSweep(Vector3.one, 45f, aiming, w, out var from, out var to));
                Assert.IsTrue(AimGeometry.TryBuildProjectile(Vector3.one, 45f, 0f, aiming, float.NaN, G, w, 1, 0, 0u, out var p));
                AssertVector(p.Position, to);
                Assert.IsFalse(float.IsNaN(from.y) || float.IsInfinity(from.y));
            }
        }

        [Test]
        public void TryMuzzleSweep_ZeroHorizontalOffset_FromEqualsTo()
        {
            var w = W;
            w.MuzzleOffset = new Vector3(0f, 1f, 0f);
            AimGeometry.TryMuzzleSweep(new Vector3(2f, 0f, 3f), 80f, false, w, out var from, out var to);
            AssertVector(from, to);
        }
    }
}
