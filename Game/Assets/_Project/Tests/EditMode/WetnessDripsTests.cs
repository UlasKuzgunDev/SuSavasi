using NUnit.Framework;
using UnityEngine;
using WaterWar.Client.Effects;

namespace WaterWar.Tests.EditMode
{
    public class WetnessDripsTests
    {
        const float Max = 30f;

        [Test]
        public void EmissionRateFor_Zero_ReturnsZero()
        {
            Assert.AreEqual(0f, WetnessDrips.EmissionRateFor(0f, Max));
        }

        [Test]
        public void EmissionRateFor_Negative_ReturnsZero()
        {
            Assert.AreEqual(0f, WetnessDrips.EmissionRateFor(-0.5f, Max));
        }

        [Test]
        public void EmissionRateFor_AboveOne_ClampsToMaxRate()
        {
            Assert.AreEqual(Max, WetnessDrips.EmissionRateFor(3f, Max), 1e-4f);
        }

        [Test]
        public void EmissionRateFor_One_ReturnsMaxRate()
        {
            Assert.AreEqual(Max, WetnessDrips.EmissionRateFor(1f, Max), 1e-4f);
        }

        [Test]
        public void EmissionRateFor_Mid_UsesSquaredCurve()
        {
            Assert.AreEqual(Max * 0.25f, WetnessDrips.EmissionRateFor(0.5f, Max), 1e-4f);
        }

        [Test]
        public void EmissionRateFor_SmallValue_IsPositive()
        {
            Assert.Greater(WetnessDrips.EmissionRateFor(0.01f, Max), 0f);
        }

        [Test]
        public void EmissionRateFor_IsMonotonic()
        {
            float previous = WetnessDrips.EmissionRateFor(0f, Max);
            for (int i = 1; i <= 100; i++)
            {
                float rate = WetnessDrips.EmissionRateFor(i / 100f, Max);
                Assert.GreaterOrEqual(rate, previous, $"Rate dropped at wetness {i / 100f}.");
                previous = rate;
            }
        }

        [Test]
        public void EmissionRateFor_NaNOrNonPositiveMax_ReturnsZero()
        {
            Assert.AreEqual(0f, WetnessDrips.EmissionRateFor(float.NaN, Max));
            Assert.AreEqual(0f, WetnessDrips.EmissionRateFor(1f, 0f));
            Assert.AreEqual(0f, WetnessDrips.EmissionRateFor(1f, -5f));
        }

        [Test]
        public void SetWetness_AppliesEmissionRateAndHandlesRepeatCalls()
        {
            var go = new GameObject("DripsTest");
            try
            {
                var system = go.AddComponent<ParticleSystem>();
                var drips = go.AddComponent<WetnessDrips>();
                var maxRate = new SerializedObjectProxy(drips).MaxRate;

                drips.SetWetness(0.5f);
                Assert.AreEqual(maxRate * 0.25f, system.emission.rateOverTime.constant, 1e-4f);

                drips.SetWetness(0.5f);
                Assert.AreEqual(maxRate * 0.25f, system.emission.rateOverTime.constant, 1e-4f);

                drips.SetWetness(1f);
                Assert.AreEqual(maxRate, system.emission.rateOverTime.constant, 1e-4f);

                drips.SetWetness(0f);
                Assert.AreEqual(0f, system.emission.rateOverTime.constant, 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // Read the serialized maxRate without exposing it in the public API.
        readonly struct SerializedObjectProxy
        {
            public readonly float MaxRate;

            public SerializedObjectProxy(WetnessDrips drips)
            {
                var so = new UnityEditor.SerializedObject(drips);
                MaxRate = so.FindProperty("maxRate").floatValue;
            }
        }
    }
}
