using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using WaterWar.Client.Effects;

namespace WaterWar.Tests.EditMode
{
    public class StoneDepotVisualTests
    {
        const string StoneRoot = "Assets/_Project/Art/Props/Stone/";
        const string DepotRoot = "Assets/_Project/Art/Props/Depot/";

        readonly List<GameObject> spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in spawned)
                Object.DestroyImmediate(go);
            spawned.Clear();
        }

        static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, path);
            return asset;
        }

        Transform NewAnchor()
        {
            var go = new GameObject("anchor");
            spawned.Add(go);
            return go.transform;
        }

        StoneVisual NewStone() => StoneVisual.Attach(
            Load<GameObject>(StoneRoot + "StoneVisual.prefab").GetComponent<StoneVisual>(), NewAnchor(), Color.green);

        DepotVisual NewDepot() => DepotVisual.Attach(
            Load<GameObject>(DepotRoot + "DepotVisual.prefab").GetComponent<DepotVisual>(), NewAnchor(), Color.green);

        static GameObject Part(Component root, string name) =>
            root.GetComponentsInChildren<Transform>(true).Single(t => t.name == name).gameObject;

        static bool Shown(Component root, string name) => Part(root, name).activeSelf;

        // Stage selection

        [TestCase(1f, StoneStage.Intact)]
        [TestCase(0.7501f, StoneStage.Intact)]
        [TestCase(0.75f, StoneStage.Cracked)]
        [TestCase(0.5001f, StoneStage.Cracked)]
        [TestCase(0.5f, StoneStage.Damaged)]
        [TestCase(0.2501f, StoneStage.Damaged)]
        [TestCase(0.25f, StoneStage.Critical)]
        [TestCase(0.0001f, StoneStage.Critical)]
        [TestCase(0f, StoneStage.Broken)]
        [TestCase(-3f, StoneStage.Broken)]
        [TestCase(7f, StoneStage.Intact)]
        [TestCase(float.NaN, StoneStage.Intact)]
        [TestCase(float.PositiveInfinity, StoneStage.Intact)]
        [TestCase(float.NegativeInfinity, StoneStage.Broken)]
        public void StageFor_Boundaries(float health, StoneStage expected)
        {
            Assert.AreEqual(expected, StoneVisualMath.StageFor(health));
        }

        [Test]
        public void GlowDim_DropsAtEveryStage()
        {
            for (var stage = StoneStage.Cracked; stage <= StoneStage.Broken; stage++)
                Assert.Less(StoneVisualMath.GlowDim(stage), StoneVisualMath.GlowDim(stage - 1) - 0.1f, stage.ToString());
        }

        [Test]
        public void GlowColor_KeepsTheTeamHue()
        {
            Vector4 white = StoneVisualMath.GlowColor(Color.white);
            Vector4 green = StoneVisualMath.GlowColor(new Color(0.3f, 0.65f, 0.4f));
            Assert.AreEqual(1f, white.x, 0.001f);
            Assert.AreEqual(1f, white.z, 0.001f);
            Assert.AreEqual(1f, green.y, 0.001f);
            Assert.Less(green.x, 0.2f);
            Assert.Less(green.z, 0.4f);
        }

        [Test]
        public void BobAndFlicker_StayInRange()
        {
            for (float t = 0f; t < 10f; t += 0.013f)
            {
                Assert.LessOrEqual(Mathf.Abs(StoneVisualMath.Bob(t)), 0.03f);
                Assert.That(StoneVisualMath.Flicker(t), Is.InRange(StoneVisualMath.FlickerFloor, 1f));
            }
        }

        [Test]
        public void Tracker_BurstsOnlyWhenAStandingStoneBreaks()
        {
            var late = new StoneStageTracker();
            Assert.IsTrue(late.Apply(0f, out bool burst));
            Assert.IsFalse(burst);
            Assert.IsFalse(late.Apply(0f, out burst));
            Assert.IsFalse(burst);

            var live = new StoneStageTracker();
            live.Apply(1f, out burst);
            Assert.IsFalse(live.Apply(float.NaN, out burst));
            live.Apply(0f, out burst);
            Assert.IsTrue(burst);
            live.Apply(-1f, out burst);
            Assert.IsFalse(burst);
            live.Apply(1f, out burst);
            live.Apply(0f, out burst);
            Assert.IsTrue(burst);
        }

        // Stone visual

        [Test]
        public void Stone_StagesShowTheMatchingParts()
        {
            var stone = NewStone();
            var expected = new[]
            {
                (1f, "Star_100", new[] { "Blade_1", "Ring_1", "Ring_2" }),
                (0.75f, "Star_75", new[] { "Blade_1", "Ring_1", "Ring_2" }),
                (0.5f, "Star_50", new[] { "Blade_1", "Ring_1" }),
                (0.25f, "Star_25", new[] { "Blade_1_Broken" })
            };
            foreach (var (health, star, parts) in expected)
            {
                stone.SetHealth(health);
                foreach (var name in new[] { "Star_100", "Star_75", "Star_50", "Star_25" })
                    Assert.AreEqual(name == star, Shown(stone, name), $"{health} {name}");
                foreach (var name in new[] { "Blade_1", "Blade_1_Broken", "Ring_1", "Ring_2" })
                    Assert.AreEqual(parts.Contains(name), Shown(stone, name), $"{health} {name}");
                Assert.IsTrue(Shown(stone, "Base"));
                Assert.IsFalse(Shown(stone, "Base_Broken"));
            }
        }

        [Test]
        public void Stone_LateJoinShowsBrokenWithoutBurst()
        {
            var stone = NewStone();
            stone.SetHealth(0f);

            Assert.IsTrue(stone.IsBroken);
            Assert.IsFalse(stone.IsBursting);
            Assert.IsTrue(Shown(stone, "Base_Broken"));
            Assert.IsFalse(Shown(stone, "Base"));
            Assert.IsFalse(Shown(stone, "Shard_01"));
            Assert.IsFalse(Part(stone, "Flash").GetComponent<Renderer>().enabled);
        }

        [Test]
        public void Stone_BurstsOnce()
        {
            var stone = NewStone();
            stone.SetHealth(1f);
            var rest = Part(stone, "Shard_01").transform.localPosition;
            stone.SetHealth(0f);
            Assert.IsTrue(stone.IsBursting);
            Assert.IsTrue(Shown(stone, "Shard_01"));

            stone.Advance(0.3f);
            stone.SetHealth(0f);
            Assert.AreNotEqual(rest, Part(stone, "Shard_01").transform.localPosition);
            stone.Advance(2f);
            Assert.IsFalse(stone.IsBursting);
            stone.SetHealth(0f);
            Assert.IsFalse(stone.IsBursting);
            Assert.IsFalse(Shown(stone, "Shard_01"));
        }

        [Test]
        public void Stone_RestoresAfterBreaking()
        {
            var stone = NewStone();
            stone.SetHealth(1f);
            var shard = Part(stone, "Shard_03").transform;
            Vector3 position = shard.localPosition, scale = shard.localScale;
            stone.SetHealth(0f);
            stone.Advance(0.5f);

            stone.SetHealth(1f);

            Assert.IsFalse(stone.IsBroken);
            Assert.IsFalse(stone.IsBursting);
            Assert.AreEqual(position, shard.localPosition);
            Assert.AreEqual(scale, shard.localScale);
            Assert.IsFalse(shard.gameObject.activeSelf);
            foreach (var name in new[] { "Base", "Blade_1", "Blade_2", "Blade_3", "Blade_4", "Star_100", "Ring_1", "Ring_2" })
                Assert.IsTrue(Shown(stone, name), name);
            Assert.IsFalse(Shown(stone, "Base_Broken"));
            Assert.IsTrue(Part(stone, "Halo").GetComponent<Renderer>().enabled);
        }

        [Test]
        public void Stone_TintsWithoutCreatingMaterialInstances()
        {
            var stone = NewStone();
            var star = Part(stone, "Star_100").GetComponent<Renderer>();
            var shared = star.sharedMaterial;
            stone.SetTeamColor(Color.red);

            var block = new MaterialPropertyBlock();
            star.GetPropertyBlock(block, 0);
            Assert.AreEqual(StoneVisualMath.GlowColor(Color.red), block.GetVector("_TeamColor"));
            Assert.AreSame(shared, star.sharedMaterial);
        }

        // Lifecycle. Edit mode does not send these messages, so send them by hand.
        static void Send(MonoBehaviour target, string message) =>
            target.GetType().GetMethod(message, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(target, null);

        [TestCase(StoneRoot + "StoneVisual.prefab")]
        [TestCase(DepotRoot + "DepotVisual.prefab")]
        public void VisualPrefabs_DriveParticlesFromCode(string path)
        {
            foreach (var system in Load<GameObject>(path).GetComponentsInChildren<ParticleSystem>(true))
                Assert.IsFalse(system.main.playOnAwake, system.name);
        }

        [Test]
        public void Stone_ReEnableKeepsTheBrokenState()
        {
            var stone = NewStone();
            stone.SetHealth(0f);
            stone.gameObject.SetActive(false);
            Send(stone, "OnDisable");
            stone.gameObject.SetActive(true);
            Send(stone, "OnEnable");

            Assert.IsFalse(Part(stone, "Sparks").GetComponent<ParticleSystem>().isPlaying);
            Assert.IsFalse(Part(stone, "Halo").GetComponent<Renderer>().enabled);
            Assert.IsTrue(Shown(stone, "Base_Broken"));
        }

        [Test]
        public void Stone_DisableEndsAnUnfinishedBurst()
        {
            var stone = NewStone();
            stone.SetHealth(1f);
            stone.SetHealth(0f);
            stone.Advance(0.2f);
            Send(stone, "OnDisable");
            Assert.IsFalse(stone.IsBursting);
            Send(stone, "OnEnable");

            Assert.IsFalse(stone.IsBursting);
            Assert.IsFalse(Shown(stone, "Shard_01"));
            Assert.IsFalse(Part(stone, "Flash").GetComponent<Renderer>().enabled);
        }

        [Test]
        public void Stone_UnderAnInactiveAnchorShowsBrokenAfterActivation()
        {
            var anchor = NewAnchor();
            anchor.gameObject.SetActive(false);
            var stone = StoneVisual.Attach(
                Load<GameObject>(StoneRoot + "StoneVisual.prefab").GetComponent<StoneVisual>(), anchor, Color.red);
            stone.SetHealth(1f);
            stone.SetHealth(0f);
            Assert.IsFalse(stone.IsBursting);

            anchor.gameObject.SetActive(true);
            Send(stone, "OnEnable");

            Assert.IsFalse(Part(stone, "Sparks").GetComponent<ParticleSystem>().isPlaying);
            Assert.IsTrue(Shown(stone, "Base_Broken"));
            Assert.IsFalse(Shown(stone, "Shard_01"));
        }

        [Test]
        public void Depot_DisableResetsPouringAndTheNextPourRecovers()
        {
            var depot = NewDepot();
            var jet = Part(depot, "Jet").GetComponent<LineRenderer>();
            depot.Pour();
            Assert.IsTrue(jet.enabled);
            Send(depot, "OnDisable");
            Assert.IsFalse(depot.IsPouring);
            Assert.IsFalse(jet.enabled);

            depot.gameObject.SetActive(false);
            depot.Pour();
            Assert.IsFalse(depot.IsPouring);
            depot.gameObject.SetActive(true);
            depot.Pour();
            Assert.IsTrue(depot.IsPouring);
            Assert.IsTrue(jet.enabled);
        }

        [Test]
        public void PourHold_SurvivesTheFirstLongFrame()
        {
            var hold = new PourHold();
            hold.Pour();
            hold.Advance(1f);
            Assert.IsTrue(hold.IsPouring);
            hold.Pour();
            hold.Advance(1f);
            Assert.IsTrue(hold.IsPouring);
            hold.Advance(1f);
            Assert.IsFalse(hold.IsPouring);
        }

        // Depot visual

        [Test]
        public void Depot_FirstFillAppliesAtOnceThenMovesSmoothly()
        {
            var depot = NewDepot();
            var water = Part(depot, "Water").transform;
            float full = water.localScale.y;

            depot.SetFill(0.5f);
            Assert.AreEqual(full * 0.5f, water.localScale.y, 0.0001f);

            depot.SetFill(0f);
            depot.Advance(0.1f);
            Assert.That(depot.ShownFill, Is.InRange(0.01f, 0.49f));
            depot.Advance(1f);
            Assert.AreEqual(0f, water.localScale.y, 0.0001f);
            Assert.IsFalse(water.GetComponent<Renderer>().enabled);

            depot.SetFill(float.NaN);
            depot.SetFill(4f);
            depot.Advance(1f);
            Assert.AreEqual(full, water.localScale.y, 0.0001f);
            Assert.IsTrue(water.GetComponent<Renderer>().enabled);
        }

        [Test]
        public void PourHold_ToleratesShortGaps()
        {
            var hold = new PourHold();
            Assert.IsFalse(hold.IsPouring);
            hold.Pour();
            hold.Advance(PourHold.HoldSeconds * 0.8f);
            Assert.IsTrue(hold.IsPouring);
            hold.Pour();
            hold.Advance(PourHold.HoldSeconds * 0.8f);
            Assert.IsTrue(hold.IsPouring);
            hold.Advance(PourHold.HoldSeconds * 0.3f);
            Assert.IsFalse(hold.IsPouring);
        }

        [Test]
        public void Depot_PoursSilentlyWithoutAClip()
        {
            var depot = NewDepot();
            var source = depot.GetComponentInChildren<AudioSource>(true);
            source.clip = null;

            depot.Pour();
            Assert.IsTrue(depot.IsPouring);
            depot.Advance(1f);
            depot.Advance(1f);
            Assert.IsFalse(depot.IsPouring);
            Assert.IsTrue(source.loop);
            Assert.AreEqual(1f, source.spatialBlend);
        }

        [Test]
        public void Attach_IsIdempotent()
        {
            var stone = NewStone();
            var stonePrefab = Load<GameObject>(StoneRoot + "StoneVisual.prefab").GetComponent<StoneVisual>();
            Assert.AreSame(stone, StoneVisual.Attach(stonePrefab, stone.transform.parent, Color.red));
            Assert.AreEqual(1, stone.transform.parent.childCount);

            var depot = NewDepot();
            var depotPrefab = Load<GameObject>(DepotRoot + "DepotVisual.prefab").GetComponent<DepotVisual>();
            Assert.AreSame(depot, DepotVisual.Attach(depotPrefab, depot.transform.parent, Color.red));
            Assert.AreEqual(1, depot.transform.parent.childCount);

            Assert.IsNull(StoneVisual.Attach(null, NewAnchor(), Color.red));
            Assert.IsNull(DepotVisual.Attach(depotPrefab, null, Color.red));
        }

        // Prefab contents

        [TestCase(StoneRoot + "StoneColliders.prefab")]
        [TestCase(DepotRoot + "DepotColliders.prefab")]
        public void ColliderPrefabs_HoldOnlyConvexColliders(string path)
        {
            var prefab = Load<GameObject>(path);
            Assert.IsEmpty(prefab.GetComponentsInChildren<MonoBehaviour>(true));
            Assert.IsEmpty(prefab.GetComponentsInChildren<Renderer>(true));
            foreach (var component in prefab.GetComponentsInChildren<Component>(true))
                Assert.IsTrue(component is Transform || component is MeshCollider, component == null ? "missing script" : component.GetType().Name);

            var colliders = prefab.GetComponentsInChildren<MeshCollider>(true);
            Assert.IsNotEmpty(colliders);
            foreach (var collider in colliders)
            {
                Assert.IsTrue(collider.convex, collider.name);
                Assert.IsNotNull(collider.sharedMesh, collider.name);
                Assert.IsTrue(collider.sharedMesh.isReadable, collider.name);
            }
        }

        [Test]
        public void StoneColliders_AreGroupedForToggling()
        {
            var prefab = Load<GameObject>(StoneRoot + "StoneColliders.prefab").transform;
            var intact = prefab.Find("Intact");
            var broken = prefab.Find("Broken");

            Assert.IsTrue(intact.gameObject.activeSelf);
            Assert.IsFalse(broken.gameObject.activeSelf);
            Assert.IsNotNull(intact.Find("Collider_Star"));
            Assert.AreEqual(11, intact.childCount);
            Assert.AreEqual(5, broken.childCount);
            Assert.IsNotNull(broken.Find("Collider_Core"));
        }

        [Test]
        public void GlowStrips_HaveNoNebulaOrCore()
        {
            var strips = Load<Material>("Assets/_Project/Art/Materials/M_StoneGlow.mat");
            Assert.AreEqual(0f, strips.GetFloat("_SwirlStrength"));
            Assert.AreEqual(0f, strips.GetFloat("_CoreStrength"));
            var star = Load<Material>("Assets/_Project/Art/Materials/M_StoneStar.mat");
            Assert.AreEqual(1f, star.GetFloat("_SwirlStrength"));
            Assert.Greater(star.GetFloat("_SpeckStrength"), 2f);
        }

        [Test]
        public void DepotGlass_DrawsAfterTheWater()
        {
            const string materials = "Assets/_Project/Art/Materials/";
            Assert.Greater(Load<Material>(materials + "M_DepotTank.mat").renderQueue,
                Load<Material>(materials + "M_DepotWater.mat").renderQueue);
        }

        [TestCase(StoneRoot + "StoneVisual.prefab")]
        [TestCase(DepotRoot + "DepotVisual.prefab")]
        public void VisualPrefabs_HaveNoCollidersAndNoMissingReferences(string path)
        {
            var prefab = Load<GameObject>(path);
            Assert.IsEmpty(prefab.GetComponentsInChildren<Collider>(true));
            Assert.IsTrue(prefab.GetComponentsInChildren<Component>(true).All(c => c != null), "missing script");

            foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
                Assert.IsNotNull(filter.sharedMesh, filter.name);
            foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                // Particle renderers keep an empty trail slot.
                int required = renderer is ParticleSystemRenderer ? 1 : materials.Length;
                Assert.Greater(materials.Length, 0, renderer.name);
                for (int i = 0; i < required; i++)
                {
                    Assert.IsNotNull(materials[i], renderer.name);
                    Assert.IsNotNull(materials[i].shader, renderer.name);
                    Assert.AreNotEqual("Hidden/InternalErrorShader", materials[i].shader.name, renderer.name);
                }
            }

            var component = prefab.GetComponent<MonoBehaviour>();
            var property = new SerializedObject(component).GetIterator();
            while (property.NextVisible(true))
                if (property.propertyType == SerializedPropertyType.ObjectReference && property.name != "m_Script")
                    Assert.IsNotNull(property.objectReferenceValue, property.propertyPath);
        }
    }
}
