using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using WaterWar.Client.Hud;
using WaterWar.Gameplay.Health;

namespace WaterWar.Tests.EditMode
{
    public class HudFormatTests
    {
        [TestCase(50f, 100f, 0.5f)]
        [TestCase(150f, 100f, 1f)]
        [TestCase(-5f, 100f, 0f)]
        [TestCase(10f, 0f, 0f)]
        [TestCase(10f, -3f, 0f)]
        [TestCase(float.NaN, 100f, 0f)]
        [TestCase(10f, float.NaN, 0f)]
        [TestCase(float.PositiveInfinity, float.PositiveInfinity, 0f)]
        [TestCase(float.PositiveInfinity, 100f, 1f)]
        [TestCase(float.NegativeInfinity, 100f, 0f)]
        [TestCase(10f, float.PositiveInfinity, 0f)]
        public void Fraction_IsClampedAndSafe(float current, float max, float expected)
        {
            Assert.AreEqual(expected, HudFormat.Fraction(current, max), 1e-5f);
        }

        [Test]
        public void Clamp01_NaNAndOutOfRange()
        {
            Assert.AreEqual(0f, HudFormat.Clamp01(float.NaN));
            Assert.AreEqual(1f, HudFormat.Clamp01(float.PositiveInfinity));
            Assert.AreEqual(0f, HudFormat.Clamp01(-1f));
            Assert.AreEqual(1f, HudFormat.Clamp01(2f));
            Assert.AreEqual(0.25f, HudFormat.Clamp01(0.25f), 1e-5f);
        }

        [TestCase(12, 30, "12 / 30")]
        [TestCase(40, 30, "30 / 30")]
        [TestCase(-4, 30, "0 / 30")]
        [TestCase(5, 0, "0 / 0")]
        [TestCase(5, -2, "0 / 0")]
        public void WaterText_Format(int current, int max, string expected)
        {
            Assert.AreEqual(expected, HudFormat.WaterText(current, max));
        }

        [TestCase(75f, 100f, "75 / 100")]
        [TestCase(0.2f, 100f, "1 / 100")]
        [TestCase(0f, 100f, "0 / 100")]
        [TestCase(500f, 100f, "100 / 100")]
        [TestCase(float.NaN, 100f, "0 / 0")]
        [TestCase(10f, 0f, "0 / 0")]
        [TestCase(float.PositiveInfinity, 100f, "100 / 100")]
        [TestCase(float.NegativeInfinity, 100f, "0 / 100")]
        [TestCase(10f, float.PositiveInfinity, "0 / 0")]
        [TestCase(1e20f, 1e20f, "9999999 / 9999999")]
        public void HealthText_Format(float current, float max, string expected)
        {
            Assert.AreEqual(expected, HudFormat.HealthText(current, max));
        }

        [TestCase(5f, 5)]
        [TestCase(5.3f, 6)]
        [TestCase(0.01f, 1)]
        [TestCase(0f, 0)]
        [TestCase(-2f, 0)]
        [TestCase(float.NaN, 0)]
        [TestCase(float.PositiveInfinity, 9999)]
        public void CountdownSeconds_RoundsUpAndIsSafe(float secondsLeft, int expected)
        {
            Assert.AreEqual(expected, HudFormat.CountdownSeconds(secondsLeft));
        }

        [Test]
        public void CountdownText_UsesTurkishMessage()
        {
            Assert.AreEqual("Yeniden doğuyorsun: 5", HudFormat.CountdownText(4.2f));
            Assert.AreEqual("Yeniden doğamazsın", HudFormat.CannotRespawnText);
        }
    }

    public class PlayerHudTests
    {
        GameObject root;
        PlayerHud hud;
        Image healthFill, wetnessFill, waterFill;
        Text healthText, waterText, respawnText, stageText;
        RectTransform marker;
        GameObject respawnRoot;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("HudTest");
            hud = root.AddComponent<PlayerHud>();
            healthFill = NewChild<Image>("HealthFill");
            wetnessFill = NewChild<Image>("WetnessFill");
            waterFill = NewChild<Image>("WaterFill");
            healthText = NewChild<Text>("HealthText");
            waterText = NewChild<Text>("WaterText");
            respawnText = NewChild<Text>("RespawnText");
            stageText = NewChild<Text>("StageText");
            stageText.gameObject.SetActive(false);
            marker = (RectTransform)new GameObject("Marker", typeof(RectTransform)).transform;
            marker.SetParent(root.transform, false);
            marker.anchorMin = new Vector2(0f, 0f);
            marker.anchorMax = new Vector2(0f, 1f);
            respawnRoot = new GameObject("RespawnRoot");
            respawnRoot.transform.SetParent(root.transform, false);
            respawnRoot.SetActive(false);

            var so = new SerializedObject(hud);
            so.FindProperty("healthFill").objectReferenceValue = healthFill;
            so.FindProperty("healthText").objectReferenceValue = healthText;
            so.FindProperty("wetnessFill").objectReferenceValue = wetnessFill;
            so.FindProperty("sickThresholdMarker").objectReferenceValue = marker;
            so.FindProperty("waterFill").objectReferenceValue = waterFill;
            so.FindProperty("waterText").objectReferenceValue = waterText;
            so.FindProperty("respawnRoot").objectReferenceValue = respawnRoot;
            so.FindProperty("respawnText").objectReferenceValue = respawnText;
            so.FindProperty("wetnessColor").colorValue = Color.cyan;
            so.FindProperty("sickColor").colorValue = Color.green;
            so.FindProperty("stageText").objectReferenceValue = stageText;
            var worse = so.FindProperty("worseStageColors");
            worse.arraySize = 2;
            worse.GetArrayElementAtIndex(0).colorValue = Color.yellow;
            worse.GetArrayElementAtIndex(1).colorValue = Color.red;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
        }

        T NewChild<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            return go.AddComponent<T>();
        }

        [Test]
        public void SetWater_UpdatesFillAndText()
        {
            hud.SetWater(12, 30);
            Assert.AreEqual(0.4f, waterFill.fillAmount, 1e-5f);
            Assert.AreEqual("12 / 30", waterText.text);
        }

        [Test]
        public void SetHealth_UpdatesFillAndText()
        {
            hud.SetHealth(25f, 100f);
            Assert.AreEqual(0.25f, healthFill.fillAmount, 1e-5f);
            Assert.AreEqual("25 / 100", healthText.text);
        }

        [Test]
        public void SetWetnessAndThreshold_UpdateFillAndMarker()
        {
            hud.SetWetness(0.6f);
            hud.SetStageThresholds(new[] { 0.7f });
            Assert.AreEqual(0.6f, wetnessFill.fillAmount, 1e-5f);
            Assert.AreEqual(0.7f, marker.anchorMin.x, 1e-5f);
            Assert.AreEqual(0.7f, marker.anchorMax.x, 1e-5f);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void SetSicknessStage_ColorsBarAndNamePerStage(int index)
        {
            var expected = new[] { Color.cyan, Color.green, Color.yellow, Color.red }[index];
            hud.SetSicknessStage(index, "Ad");
            Assert.AreEqual(expected, wetnessFill.color);
            Assert.AreEqual(index > 0, stageText.gameObject.activeSelf);
            if (index > 0)
            {
                Assert.AreEqual(expected, stageText.color);
                Assert.AreEqual("Ad", stageText.text);
            }
        }

        [Test]
        public void SetSicknessStage_OutOfRangeIndexIsClamped()
        {
            hud.SetSicknessStage(-3, "Ad");
            Assert.AreEqual(Color.cyan, wetnessFill.color);
            Assert.IsFalse(stageText.gameObject.activeSelf);
            hud.SetSicknessStage(99, "Ad");
            Assert.AreEqual(Color.red, wetnessFill.color);
            Assert.IsTrue(stageText.gameObject.activeSelf);
            hud.SetSicknessStage(int.MinValue, "Ad");
            Assert.AreEqual(Color.cyan, wetnessFill.color);
        }

        [TestCase(null)]
        [TestCase("")]
        public void SetSicknessStage_MissingNameHidesTextButColorsBar(string name)
        {
            hud.SetSicknessStage(1, "Ad");
            hud.SetSicknessStage(2, name);
            Assert.IsFalse(stageText.gameObject.activeSelf);
            Assert.AreEqual(Color.yellow, wetnessFill.color);
            Assert.IsFalse(hud.IsStagePopping);
        }

        [Test]
        public void SetSicknessStage_FirstValueDoesNotPop()
        {
            hud.SetSicknessStage(2, "Ad");
            Assert.IsFalse(hud.IsStagePopping);
        }

        [Test]
        public void SetSicknessStage_PopsOnlyWhenWorse()
        {
            var scale = stageText.rectTransform;
            hud.SetSicknessStage(1, "Ad");
            hud.SetSicknessStage(1, "Ad");
            Assert.IsFalse(hud.IsStagePopping);

            hud.SetSicknessStage(2, "Ad");
            float start = Time.unscaledTime;
            Assert.IsTrue(hud.IsStagePopping);
            hud.UpdatePop(start + 0.125f);
            Assert.Greater(scale.localScale.x, 1.1f);

            hud.SetSicknessStage(0, "Ad");
            Assert.IsFalse(hud.IsStagePopping);
            Assert.AreEqual(Vector3.one, scale.localScale);

            hud.SetSicknessStage(1, "Ad");
            hud.UpdatePop(start + 0.125f);
            hud.UpdatePop(start + 10f);
            Assert.IsFalse(hud.IsStagePopping);
            Assert.AreEqual(Vector3.one, scale.localScale);
        }

        [Test]
        public void Disable_StopsPopAndResetsScale()
        {
            hud.SetSicknessStage(0, "Ad");
            hud.SetSicknessStage(1, "Ad");
            stageText.rectTransform.localScale = new Vector3(1.3f, 1.3f, 1f);
            Invoke("OnDisable");
            Assert.IsFalse(hud.IsStagePopping);
            Assert.AreEqual(Vector3.one, stageText.rectTransform.localScale);
        }

        [Test]
        public void Marker_IsHiddenUntilThresholdsArrive()
        {
            Invoke("Awake");
            Assert.IsFalse(marker.gameObject.activeSelf);
            hud.SetStageThresholds(new[] { 0.4f });
            Assert.IsTrue(marker.gameObject.activeSelf);
            Invoke("Awake");
            Assert.IsTrue(marker.gameObject.activeSelf);
        }

        // Call Unity messages by hand; edit mode does not send them.
        void Invoke(string message)
        {
            typeof(PlayerHud).GetMethod(message, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);
        }

        [Test]
        public void StageThresholds_FromDefaultSettingsLandOnTheirPositions()
        {
            var settings = HealthSettings.Default;
            var thresholds = new List<float>();
            for (int i = 1; i < settings.Stages.Length; i++)
                thresholds.Add(settings.Stages[i].MinWetness / (float)settings.MaxWetness);

            hud.SetStageThresholds(thresholds);

            var markers = ActiveMarkers();
            Assert.AreEqual(thresholds.Count, markers.Count);
            for (int i = 0; i < markers.Count; i++)
            {
                Assert.AreEqual(thresholds[i], markers[i].anchorMin.x, 1e-5f);
                Assert.AreEqual(thresholds[i], markers[i].anchorMax.x, 1e-5f);
                Assert.AreEqual(1f, markers[i].anchorMax.y, 1e-5f);
            }
        }

        [Test]
        public void StageThresholds_HandleDifferingCounts()
        {
            hud.SetStageThresholds(new[] { 0.2f, 0.4f, 0.6f, 0.8f, 0.9f });
            Assert.AreEqual(5, ActiveMarkers().Count);
            hud.SetStageThresholds(new[] { 0.5f });
            Assert.AreEqual(1, ActiveMarkers().Count);
            hud.SetStageThresholds(null);
            Assert.AreEqual(0, ActiveMarkers().Count);
            hud.SetStageThresholds(new float[0]);
            Assert.AreEqual(0, ActiveMarkers().Count);
            hud.SetStageThresholds(new[] { 0.1f, 0.3f });
            Assert.AreEqual(2, ActiveMarkers().Count);
            hud.SetStageThresholds(new float[100]);
            Assert.AreEqual(PlayerHud.MaxThresholdMarkers, ActiveMarkers().Count);
        }

        List<RectTransform> ActiveMarkers()
        {
            var found = new List<RectTransform>();
            foreach (Transform child in root.transform)
                if (child.name.StartsWith("Marker") && child.gameObject.activeSelf)
                    found.Add((RectTransform)child);
            return found;
        }

        [Test]
        public void Respawn_ShowAndHide()
        {
            hud.ShowRespawnCountdown(4.2f);
            Assert.IsTrue(respawnRoot.activeSelf);
            Assert.AreEqual("Yeniden doğuyorsun: 5", respawnText.text);
            hud.ShowCannotRespawn();
            Assert.AreEqual("Yeniden doğamazsın", respawnText.text);
            hud.HideRespawn();
            Assert.IsFalse(respawnRoot.activeSelf);
        }

        [Test]
        public void BadInput_DoesNotThrowAndStaysInRange()
        {
            Assert.DoesNotThrow(() =>
            {
                hud.SetHealth(float.NaN, 0f);
                hud.SetHealth(-5f, -10f);
                hud.SetWetness(float.NaN);
                hud.SetWetness(5f);
                hud.SetStageThresholds(new[] { -1f, float.NaN });
                hud.SetSicknessStage(-1, null);
                hud.SetWater(-3, 0);
                hud.SetWater(100, 30);
                hud.ShowRespawnCountdown(float.NaN);
                hud.ShowRespawnCountdown(-1f);
            });
            Assert.AreEqual(0f, healthFill.fillAmount);
            Assert.AreEqual(1f, wetnessFill.fillAmount);
            Assert.AreEqual(0f, marker.anchorMin.x);
            Assert.AreEqual("30 / 30", waterText.text);
            Assert.AreEqual("Yeniden doğuyorsun: 0", respawnText.text);
        }

        [Test]
        public void ShowStoneBroken_FillsLinesNewestFirstAndShowsRoot()
        {
            var alertRoot = new GameObject("AlertRoot");
            alertRoot.transform.SetParent(root.transform, false);
            alertRoot.SetActive(false);
            var lines = new[] { NewChild<Text>("L0"), NewChild<Text>("L1"), NewChild<Text>("L2") };
            var so = new SerializedObject(hud);
            so.FindProperty("alertRoot").objectReferenceValue = alertRoot;
            var array = so.FindProperty("alertLines");
            array.arraySize = lines.Length;
            for (int i = 0; i < lines.Length; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = lines[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            hud.ShowStoneBroken("Pembe", Color.red);
            hud.ShowStoneBroken("Mavi", Color.blue);

            Assert.IsTrue(alertRoot.activeSelf);
            StringAssert.Contains("Mavi", lines[0].text);
            StringAssert.Contains("Pembe", lines[1].text);
            Assert.IsTrue(lines[1].gameObject.activeSelf);
            Assert.IsFalse(lines[2].gameObject.activeSelf);
        }

        [Test]
        public void MissingReferences_DoNotThrow()
        {
            var empty = new GameObject("Empty").AddComponent<PlayerHud>();
            try
            {
                Assert.DoesNotThrow(() =>
                {
                    empty.SetHealth(1f, 2f);
                    empty.SetWetness(0.5f);
                    empty.SetStageThresholds(new[] { 0.5f });
                    empty.SetSicknessStage(2, "Ad");
                    empty.SetWater(1, 2);
                    empty.ShowRespawnCountdown(3f);
                    empty.ShowCannotRespawn();
                    empty.HideRespawn();
                    empty.ShowStoneBroken("A", Color.white);
                });
            }
            finally
            {
                Object.DestroyImmediate(empty.gameObject);
            }
        }
    }

    public class HudStageTests
    {
        [Test]
        public void ColorFor_UsesLastColorBeyondTheList()
        {
            var worse = new[] { Color.yellow, Color.red };
            Assert.AreEqual(Color.cyan, HudStage.ColorFor(0, Color.cyan, Color.green, worse));
            Assert.AreEqual(Color.green, HudStage.ColorFor(1, Color.cyan, Color.green, worse));
            Assert.AreEqual(Color.red, HudStage.ColorFor(int.MaxValue, Color.cyan, Color.green, worse));
            Assert.AreEqual(Color.green, HudStage.ColorFor(3, Color.cyan, Color.green, null));
            Assert.AreEqual(Color.green, HudStage.ColorFor(3, Color.cyan, Color.green, new Color[0]));
        }

        [Test]
        public void Tracker_ReportsOnlyWorsening()
        {
            var tracker = new StagePopTracker();
            Assert.IsFalse(tracker.Observe(1), "first value");
            Assert.IsFalse(tracker.Observe(1), "same stage");
            Assert.IsTrue(tracker.Observe(3), "worse");
            Assert.IsFalse(tracker.Observe(2), "better");
            Assert.IsTrue(tracker.Observe(3), "worse again");
            Assert.IsFalse(tracker.Observe(-5), "healthy");
        }

        [Test]
        public void PopScale_StartsAndEndsAtOneAndPeaksInTheMiddle()
        {
            Assert.AreEqual(1f, HudStage.PopScale(0f, 0.25f, 1.4f));
            Assert.AreEqual(1.4f, HudStage.PopScale(0.125f, 0.25f, 1.4f), 1e-5f);
            Assert.AreEqual(1f, HudStage.PopScale(0.25f, 0.25f, 1.4f));
            Assert.AreEqual(1f, HudStage.PopScale(float.NaN, 0.25f, 1.4f));
            Assert.AreEqual(1f, HudStage.PopScale(0.1f, 0f, 1.4f));
            Assert.AreEqual(1f, HudStage.PopScale(0.1f, 0.25f, float.NaN));
        }
    }

    public class HudPrefabTests
    {
        const string PrefabPath = "Assets/_Project/Art/UI/HUD.prefab";

        [TestCase("healthFill")]
        [TestCase("wetnessFill")]
        [TestCase("waterFill")]
        public void Prefab_BarFillIsFilledWithABorderlessOpaqueSprite(string field)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var fill = (Image)new SerializedObject(prefab.GetComponent<PlayerHud>()).FindProperty(field).objectReferenceValue;
            Assert.AreEqual(Image.Type.Filled, fill.type);
            Assert.AreEqual(Image.FillMethod.Horizontal, fill.fillMethod);
            Assert.IsNotNull(fill.sprite);
            Assert.AreEqual(Vector4.zero, fill.sprite.border);

            // Read the source file: a soft edge would be baked into its alpha.
            var path = AssetDatabase.GetAssetPath(fill.sprite);
            StringAssert.EndsWith(".png", path);
            var texture = new Texture2D(2, 2);
            try
            {
                Assert.IsTrue(texture.LoadImage(File.ReadAllBytes(path)));
                foreach (var pixel in texture.GetPixels32())
                    Assert.AreEqual(255, pixel.a);
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        [TestCase(0.05f)]
        [TestCase(0.5f)]
        [TestCase(1f)]
        public void Prefab_BarFillEdgeSitsAtTheValue(float amount)
        {
            var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            var mesh = new Mesh();
            try
            {
                var fill = (Image)new SerializedObject(instance.GetComponent<PlayerHud>()).FindProperty("wetnessFill").objectReferenceValue;
                fill.fillAmount = amount;
                var rect = fill.rectTransform.rect;
                using (var helper = new VertexHelper())
                {
                    var populate = typeof(Image).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic,
                        null, new[] { typeof(VertexHelper) }, null);
                    populate.Invoke(fill, new object[] { helper });
                    helper.FillMesh(mesh);
                }
                Assert.AreEqual(rect.xMin, mesh.bounds.min.x, 0.01f);
                Assert.AreEqual(rect.xMin + rect.width * amount, mesh.bounds.max.x, 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void Prefab_HasAllReferencesWired()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, PrefabPath);
            var so = new SerializedObject(prefab.GetComponent<PlayerHud>());
            string[] references =
            {
                "healthFill", "healthText", "wetnessFill", "sickThresholdMarker", "stageText",
                "waterFill", "waterText", "respawnRoot", "respawnText", "alertRoot"
            };
            foreach (var name in references)
                Assert.IsNotNull(so.FindProperty(name).objectReferenceValue, name);
            var lines = so.FindProperty("alertLines");
            Assert.Greater(lines.arraySize, 0);
            for (int i = 0; i < lines.arraySize; i++)
                Assert.IsNotNull(lines.GetArrayElementAtIndex(i).objectReferenceValue, "alertLines " + i);
        }
    }
}
