using NUnit.Framework;
using UnityEngine;
using WaterWar.Gameplay.Player;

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
    }
}
