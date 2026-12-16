using NUnit.Framework;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Tests.EditMode
{
    /// <summary>
    /// <see cref="AimGeometry.CameraRay"/> gerçek Cinemachine ThirdPersonFollow kamerasıyla (PlayerCameraRig.prefab) aynı konumu veriyor mu?
    /// Çarpışma itmesi (AvoidObstacles) sahnede collider olmadığı için devrede değildir.
    /// </summary>
    public class CameraRayMatchesCinemachineTests
    {
        const string RigPath = "Assets/_Project/Prefabs/Player/PlayerCameraRig.prefab";

        GameObject rig;
        GameObject cameraObject;
        CinemachineBrain brain;
        CinemachineCamera normalCamera, aimCamera;
        CinemachineThirdPersonFollow normalFollow, aimFollow;
        Transform target;

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigPath);
            Assert.IsNotNull(prefab, RigPath);
            rig = (GameObject)PrefabUtility.InstantiatePrefab(prefab);

            var cameras = rig.GetComponentsInChildren<CinemachineCamera>(true);
            Assert.AreEqual(2, cameras.Length);
            foreach (var cam in cameras)
            {
                if (cam.name.Contains("Aim"))
                {
                    aimCamera = cam;
                    aimFollow = cam.GetComponent<CinemachineThirdPersonFollow>();
                }
                else
                {
                    normalCamera = cam;
                    normalFollow = cam.GetComponent<CinemachineThirdPersonFollow>();
                }
            }

            target = normalCamera.Follow;
            Assert.IsNotNull(target, "Follow target");

            cameraObject = new GameObject("TestMainCamera", typeof(Camera), typeof(CinemachineBrain));
            brain = cameraObject.GetComponent<CinemachineBrain>();
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.ManualUpdate;
            brain.BlendUpdateMethod = CinemachineBrain.BrainUpdateMethods.LateUpdate;
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
        }

        [TearDown]
        public void TearDown()
        {
            if (rig != null) Object.DestroyImmediate(rig);
            if (cameraObject != null) Object.DestroyImmediate(cameraObject);
        }

        [Test]
        public void PrefabAssumptions_AreStillTrue()
        {
            foreach (var follow in new[] { normalFollow, aimFollow })
            {
                Assert.AreEqual(0f, follow.VerticalArmLength, "VerticalArmLength 0 olmalı; aksi halde AimGeometry.CameraRay yanlış olur");
                Assert.AreEqual(1f, follow.CameraSide, "CameraSide 1 olmalı");
            }
        }

        [TestCase(0f, 0f, false)]
        [TestCase(0f, 0f, true)]
        [TestCase(90f, 20f, false)]
        [TestCase(210f, -30f, false)]
        [TestCase(300f, 45f, true)]
        [TestCase(135f, 70f, true)]
        public void CameraRay_MatchesRealCamera(float yaw, float pitch, bool aiming)
        {
            var g = CameraGeometrySettings.Default;
            normalFollow.ShoulderOffset = g.ShoulderOffset;
            normalFollow.CameraDistance = g.Distance;
            aimFollow.ShoulderOffset = g.AimShoulderOffset;
            aimFollow.CameraDistance = g.AimDistance;
            normalFollow.AvoidObstacles.Enabled = false;
            aimFollow.AvoidObstacles.Enabled = false;

            var root = new Vector3(4f, 0.5f, -3f);
            target.SetPositionAndRotation(AimGeometry.Pivot(root, g), Quaternion.Euler(pitch, yaw, 0f));
            normalCamera.Priority = aiming ? 0 : 10;
            aimCamera.Priority = aiming ? 20 : 0;

            brain.ManualUpdate();
            // Cut ile ilk kare; ikinci çağrı durumun oturmasını sağlar.
            brain.ManualUpdate();

            var expected = AimGeometry.CameraRay(root, yaw, pitch, aiming, g);
            var real = cameraObject.transform;

            Assert.AreEqual(0f, Vector3.Distance(expected.origin, real.position), 1e-3f, "kamera konumu");
            Assert.AreEqual(0f, Vector3.Angle(expected.direction, real.forward), 0.05f, "kamera yönü");
        }
    }
}
