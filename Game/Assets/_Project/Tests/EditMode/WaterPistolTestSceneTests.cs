using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WaterWar.Client;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Tests.EditMode
{
    /// <summary>Çevrimdışı deneme sahnesi bozulmasın: eksik script yok, shooter ve dummy'ler bağlı.</summary>
    public class WaterPistolTestSceneTests
    {
        const string ScenePath = "Assets/_Project/Scenes/WaterPistolTest.unity";

        [Test]
        public void Scene_HasNoMissingScripts_AndShooterIsWired()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                int missing = 0;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                        missing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                Assert.AreEqual(0, missing, "eksik script");

                LocalWeaponShooter shooter = null;
                int dummies = 0;
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (shooter == null)
                        shooter = root.GetComponentInChildren<LocalWeaponShooter>(true);
                    dummies += root.GetComponentsInChildren<TargetDummy>(true).Length;
                }

                Assert.IsNotNull(shooter);
                var so = new SerializedObject(shooter);
                Assert.IsNotNull(so.FindProperty("weaponConfig").objectReferenceValue as WeaponConfig);
                Assert.IsNotNull(so.FindProperty("geometryConfig").objectReferenceValue as CameraGeometryConfig);
                Assert.GreaterOrEqual(dummies, 5);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
