using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using WaterWar.Client.Hud;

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
        Text healthText, waterText, respawnText;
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
            hud.SetSickThreshold(0.7f);
            Assert.AreEqual(0.6f, wetnessFill.fillAmount, 1e-5f);
            Assert.AreEqual(0.7f, marker.anchorMin.x, 1e-5f);
            Assert.AreEqual(0.7f, marker.anchorMax.x, 1e-5f);
        }

        [Test]
        public void SetSick_SwitchesColor()
        {
            hud.SetSick(true);
            Assert.AreEqual(Color.green, wetnessFill.color);
            hud.SetSick(false);
            Assert.AreEqual(Color.cyan, wetnessFill.color);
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
                hud.SetSickThreshold(-1f);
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
                    empty.SetSickThreshold(0.5f);
                    empty.SetSick(true);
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
}
