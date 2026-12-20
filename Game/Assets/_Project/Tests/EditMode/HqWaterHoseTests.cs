using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WaterWar.Client.Effects;

namespace WaterWar.Tests.EditMode
{
    // The HQ water hose (variant A) on the look-dev kids: own prefab, team colour, the shared hose stays as it was.
    public class HqWaterHoseTests
    {
        const string HqPrefabPath = "Assets/_Project/Art/LookDev/CharacterHQ/FX_WaterHoseHQ.prefab";
        const string OldPrefabPath = "Assets/_Project/Art/Effects/Prefabs/FX_WaterHose.prefab";
        const string ScenePath = "Assets/_Project/Scenes/ArtLookDevStylized.unity";
        const string MaterialPrefix = "Assets/_Project/Art/LookDev/CharacterHQ/Materials/M_HQ_Hose_";
        static readonly string[] Teams = { "Pink", "Green", "Yellow" };
        static readonly string[] HqBones = { "Chest", "Chest", "Hips", "Hips", "WeaponSocket", "WeaponSocket" };

        static WaterHose LoadHose(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, path + " missing");
            return prefab.GetComponent<WaterHose>();
        }

        [Test]
        public void HqPrefab_HasSixAnchorsOnChestHipsAndWeaponSocket()
        {
            var hose = LoadHose(HqPrefabPath);
            Assert.AreEqual(HqBones.Length, hose.AnchorSpecs.Length);
            for (int i = 0; i < HqBones.Length; i++)
                Assert.AreEqual(HqBones[i], hose.AnchorSpecs[i].bone, "anchor " + i);
            Assert.Less(hose.Radius, 0.02f, "HQ hose is thinner than the old default");
        }


        [Test]
        public void HqPrefab_AnchorsMatchTheCommittedFinalAnchors()
        {
            var type = System.Type.GetType("WaterWar.Art.Editor.LookDevCharacterHQHoseCreator, Assembly-CSharp-Editor");
            if (type == null)
                Assert.Fail("Editor assembly not reachable");
            var expected = (WaterHose.AnchorSpec[])type.GetProperty("FinalAnchors", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            var actual = LoadHose(HqPrefabPath).AnchorSpecs;
            Assert.AreEqual(expected.Length, actual.Length);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.AreEqual(expected[i].bone, actual[i].bone, "anchor " + i);
                Assert.Less(Vector3.Distance(expected[i].localOffset, actual[i].localOffset), 1e-4f, "anchor " + i);
            }
        }
        [Test]
        public void HqPrefab_IsNotTheSharedHosePrefab()
        {
            Assert.AreNotEqual(AssetDatabase.AssetPathToGUID(OldPrefabPath), AssetDatabase.AssetPathToGUID(HqPrefabPath));
        }

        [Test]
        public void OldPrefab_KeepsItsDefaultAnchorsAndSize()
        {
            var hose = LoadHose(OldPrefabPath);
            var expected = new[] { "Chest", "Chest", "Spine", "Spine", "RightLowerArm", "WeaponSocket", "WeaponSocket", "WeaponSocket" };
            Assert.AreEqual(expected.Length, hose.AnchorSpecs.Length);
            for (int i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected[i], hose.AnchorSpecs[i].bone, "anchor " + i);
            Assert.AreEqual(0.02f, hose.Radius, 1e-6f);
            var so = new SerializedObject(hose);
            Assert.AreEqual(6, so.FindProperty("sides").intValue);
            Assert.AreEqual(0.03f, so.FindProperty("fittingRadius").floatValue, 1e-6f);
            Assert.AreEqual(0.035f, so.FindProperty("fittingLength").floatValue, 1e-6f);
        }

        [Test]
        public void TeamHoseMaterials_DifferPerTeam()
        {
            var colors = new Color[Teams.Length];
            for (int i = 0; i < Teams.Length; i++)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPrefix + Teams[i] + ".mat");
                Assert.IsNotNull(material, Teams[i]);
                colors[i] = material.GetColor("_BaseColor");
            }
            Assert.AreNotEqual(colors[0], colors[1]);
            Assert.AreNotEqual(colors[1], colors[2]);
            Assert.AreNotEqual(colors[0], colors[2]);
        }

        [Test]
        public void StylizedScene_AllFourHqKidsHaveATeamColouredHqHose()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                GameObject root = null;
                foreach (var go in scene.GetRootGameObjects())
                    if (go.name == "HQ Characters")
                        root = go;
                Assert.IsNotNull(root, "HQ Characters root");

                int kids = 0;
                foreach (Transform kid in root.transform)
                {
                    if (!kid.name.StartsWith("SplashKid_"))
                        continue;
                    kids++;
                    var hoses = kid.GetComponentsInChildren<WaterHose>(true);
                    Assert.AreEqual(1, hoses.Length, kid.name);
                    Assert.AreEqual("FX_WaterHoseHQ", hoses[0].name, kid.name);
                    Assert.AreEqual(HqBones.Length, hoses[0].Anchors.Length, kid.name);
                    foreach (var anchor in hoses[0].Anchors)
                        Assert.IsNotNull(anchor, kid.name);
                    string team = kid.name.Split('_')[1];
                    var expected = AssetDatabase.LoadAssetAtPath<Material>(MaterialPrefix + team + ".mat");
                    Assert.AreSame(expected, hoses[0].GetComponent<MeshRenderer>().sharedMaterial, kid.name);
                }
                Assert.AreEqual(4, kids, "Idle, Run, Aim and the jump preview kid");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void StylizedScene_OldPlayersKeepTheSharedHose()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                int old = 0;
                foreach (var go in scene.GetRootGameObjects())
                    if (go.name.StartsWith("Player_"))
                    {
                        var hose = go.GetComponentInChildren<WaterHose>(true);
                        Assert.IsNotNull(hose, go.name);
                        Assert.AreEqual("FX_WaterHose", hose.name);
                        old++;
                    }
                Assert.AreEqual(3, old);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        [Category("Slow")]
        public void HqHose_ClearsTheBodyAndBendsGently()
        {
            var type = System.Type.GetType("WaterWar.Art.Editor.LookDevCharacterHQHoseCheck, Assembly-CSharp-Editor");
            if (type == null)
                Assert.Fail("Editor assembly not reachable");
            var args = new object[] { 0f, 0f, 0f };
            type.GetMethod("MeasureFinal", BindingFlags.Public | BindingFlags.Static).Invoke(null, args);
            float body = (float)args[0], bend = (float)args[2];
            Assert.GreaterOrEqual(body, 0.005f, "body clearance incl. hands (m)");
            Assert.GreaterOrEqual(bend, 0.04f, "tightest bend radius (m)");
        }
    }
}
