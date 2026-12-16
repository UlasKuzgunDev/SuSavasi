using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using WaterWar.Client;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Tests.EditMode
{
    public class CameraGeometryTests
    {
        // Taşıma öncesi CameraConfig.asset'teki değerler; taşıma bunları değiştirmemeli.
        [Test]
        public void Default_PreservesPreviousCameraConfigValues()
        {
            var d = CameraGeometrySettings.Default;
            Assert.AreEqual(1.6f, d.PivotHeight);
            Assert.AreEqual(new Vector3(0.6f, 0f, 0f), d.ShoulderOffset);
            Assert.AreEqual(3.5f, d.Distance);
            Assert.AreEqual(new Vector3(0.7f, 0f, 0f), d.AimShoulderOffset);
            Assert.AreEqual(1.6f, d.AimDistance);
            Assert.AreEqual(-40f, d.MinPitch);
            Assert.AreEqual(70f, d.MaxPitch);
        }

        [Test]
        public void GeometryAsset_MatchesDefault_AndIsLinkedFromCameraConfig()
        {
            var geometry = AssetDatabase.LoadAssetAtPath<CameraGeometryConfig>("Assets/_Project/Config/CameraGeometryConfig.asset");
            var camera = AssetDatabase.LoadAssetAtPath<CameraConfig>("Assets/_Project/Config/CameraConfig.asset");

            Assert.IsNotNull(geometry, "CameraGeometryConfig.asset eksik");
            Assert.IsNotNull(camera, "CameraConfig.asset eksik");
            Assert.AreEqual(CameraGeometrySettings.Default, geometry.Settings);
            Assert.AreSame(geometry, camera.Geometry);
        }

        [Test]
        public void Sanitize_DefaultIsUnchanged()
        {
            Assert.AreEqual(CameraGeometrySettings.Default, CameraGeometrySettings.Sanitize(CameraGeometrySettings.Default));
        }

        [Test]
        public void Sanitize_FixesNonFiniteNegativeAndReversedValues()
        {
            var d = CameraGeometrySettings.Default;
            var bad = new CameraGeometrySettings
            {
                PivotHeight = float.NaN,
                ShoulderOffset = new Vector3(float.PositiveInfinity, 0f, 0f),
                Distance = -2f,
                AimShoulderOffset = new Vector3(0f, float.NaN, 0f),
                AimDistance = float.NegativeInfinity,
                MinPitch = 70f,
                MaxPitch = -40f,
            };

            var s = CameraGeometrySettings.Sanitize(bad);

            Assert.AreEqual(d.PivotHeight, s.PivotHeight);
            Assert.AreEqual(d.ShoulderOffset, s.ShoulderOffset);
            Assert.AreEqual(0f, s.Distance);
            Assert.AreEqual(d.AimShoulderOffset, s.AimShoulderOffset);
            Assert.AreEqual(d.AimDistance, s.AimDistance);
            Assert.AreEqual(-40f, s.MinPitch);
            Assert.AreEqual(70f, s.MaxPitch);
        }

        [Test]
        public void AimGeometry_WithNaNGeometry_StaysFinite()
        {
            var bad = CameraGeometrySettings.Default;
            bad.PivotHeight = float.NaN;
            bad.Distance = float.NaN;

            var ray = AimGeometry.CameraRay(Vector3.zero, 10f, 5f, false, bad);

            Assert.IsFalse(float.IsNaN(ray.origin.x) || float.IsNaN(ray.origin.y) || float.IsNaN(ray.origin.z));
            Assert.AreEqual(CameraGeometrySettings.Default.PivotHeight, AimGeometry.Pivot(Vector3.zero, bad).y);
        }

        [Test]
        public void CameraConfig_WithoutGeometry_FallsBackToDefault()
        {
            var config = ScriptableObject.CreateInstance<CameraConfig>();
            try
            {
                Assert.AreEqual(CameraGeometrySettings.Default, config.GeometrySettings);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void WeaponConfigAsset_MatchesDefault()
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponConfig>("Assets/_Project/Config/WeaponConfig.asset");
            Assert.IsNotNull(weapon, "WeaponConfig.asset eksik");
            Assert.AreEqual(WeaponSettings.Default, weapon.Settings);
        }
    }
}
