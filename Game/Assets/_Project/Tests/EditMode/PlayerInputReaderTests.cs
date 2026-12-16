using NUnit.Framework;
using UnityEngine;
using WaterWar.Gameplay.Player;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Tests.EditMode
{
    public class PlayerInputReaderTests
    {
        [Test]
        public void Sample_WithoutCamera_YawIsNaN()
        {
            // Açık sahnedeki MainCamera'ları testin süresince kapat.
            var disabled = new System.Collections.Generic.List<Camera>();
            while (Camera.main != null)
            {
                var main = Camera.main;
                main.enabled = false;
                disabled.Add(main);
            }

            var go = new GameObject("reader");
            try
            {
                var reader = go.AddComponent<PlayerInputReader>();
                Assert.IsTrue(float.IsNaN(reader.Sample().Yaw));
            }
            finally
            {
                Object.DestroyImmediate(go);
                foreach (var c in disabled)
                    c.enabled = true;
            }
        }

        [Test]
        public void Sample_WithCameraTransform_YawIsCameraYaw()
        {
            var go = new GameObject("reader");
            var cam = new GameObject("cam");
            try
            {
                cam.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                var reader = go.AddComponent<PlayerInputReader>();
                reader.CameraTransform = cam.transform;
                Assert.AreEqual(90f, reader.Sample().Yaw, 1e-3f);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(cam);
            }
        }
    
        [Test]
        public void SampleWithWeapon_WithoutCamera_YawAndPitchAreNaN_NoFire()
        {
            var disabled = new System.Collections.Generic.List<Camera>();
            while (Camera.main != null)
            {
                var main = Camera.main;
                main.enabled = false;
                disabled.Add(main);
            }

            var go = new GameObject("reader");
            try
            {
                var reader = go.AddComponent<PlayerInputReader>();
                var movement = reader.Sample(out WeaponInput weapon);

                Assert.IsTrue(float.IsNaN(movement.Yaw));
                Assert.IsTrue(float.IsNaN(weapon.Pitch));
                Assert.IsFalse(weapon.Fire);
            }
            finally
            {
                Object.DestroyImmediate(go);
                foreach (var c in disabled)
                    c.enabled = true;
            }
        }

        [TestCase(0f, 0f)]
        [TestCase(30f, 30f)]
        [TestCase(-20f, -20f)]
        [TestCase(70f, 70f)]
        public void SampleWithWeapon_PitchIsSignedCameraPitch(float cameraPitch, float expected)
        {
            var go = new GameObject("reader");
            var cam = new GameObject("cam");
            try
            {
                cam.transform.rotation = Quaternion.Euler(cameraPitch, 90f, 0f);
                var reader = go.AddComponent<PlayerInputReader>();
                reader.CameraTransform = cam.transform;

                var movement = reader.Sample(out WeaponInput weapon);

                Assert.AreEqual(expected, weapon.Pitch, 1e-3f);
                Assert.AreEqual(90f, movement.Yaw, 1e-3f);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(cam);
            }
        }

        [Test]
        public void Sample_WrapperMatchesOverloadMovement()
        {
            var go = new GameObject("reader");
            var cam = new GameObject("cam");
            try
            {
                cam.transform.rotation = Quaternion.Euler(10f, 45f, 0f);
                var reader = go.AddComponent<PlayerInputReader>();
                reader.CameraTransform = cam.transform;

                var viaWrapper = reader.Sample();
                var viaOverload = reader.Sample(out _);

                Assert.AreEqual(viaOverload.Yaw, viaWrapper.Yaw);
                Assert.AreEqual(viaOverload.Aim, viaWrapper.Aim);
                Assert.AreEqual(viaOverload.Move, viaWrapper.Move);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(cam);
            }
        }

        [Test]
        public void FireEnabled_DefaultsToTrue()
        {
            var go = new GameObject("reader");
            try
            {
                Assert.IsTrue(go.AddComponent<PlayerInputReader>().FireEnabled);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
