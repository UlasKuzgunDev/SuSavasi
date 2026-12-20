using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using WaterWar.Gameplay.Health;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Tests.EditMode
{
    public class HealthMathTests
    {
        static readonly HealthSettings S = HealthSettings.Default;
        const int Hz = HealthSettings.TickRate;

        static HealthState Run(HealthState st, int ticks)
        {
            for (int i = 0; i < ticks; i++)
                st = HealthMath.Tick(st, S);
            return st;
        }

        static HealthState WithWetness(int wetness, int health = 100)
        {
            var st = HealthMath.Spawn(S);
            st.WetnessUnits = wetness * Hz;
            st.HealthUnits = health * Hz;
            st.TicksSinceHit = 0;
            return st;
        }

        [Test]
        public void Spawn_IsFullHealthDryAndAlive()
        {
            var st = HealthMath.Spawn(S);
            Assert.AreEqual(100, HealthMath.Health(st));
            Assert.AreEqual(0f, HealthMath.WetnessExact(st));
            Assert.IsFalse(HealthMath.IsDead(st));
            Assert.IsTrue(HealthMath.IsDead(default));
        }

        [TestCase(0, 0)]
        [TestCase(29, 0)]
        [TestCase(30, 1)]
        [TestCase(59, 1)]
        [TestCase(60, 2)]
        [TestCase(84, 2)]
        [TestCase(85, 3)]
        [TestCase(100, 3)]
        public void StageIndex_FollowsWetnessBoundaries(int wetness, int expected)
        {
            Assert.AreEqual(expected, HealthMath.StageIndex(WithWetness(wetness), S));
        }

        [Test]
        public void StageName_AndIsSick()
        {
            Assert.AreEqual("Nezle", HealthMath.StageName(WithWetness(40), S));
            Assert.IsFalse(HealthMath.IsSick(WithWetness(10), S));
            Assert.IsTrue(HealthMath.IsSick(WithWetness(30), S));
            Assert.AreEqual(0.3f, HealthMath.SickThresholdNormalized(S), 1e-5f);
            Assert.AreEqual(0.5f, HealthMath.WetnessNormalized(WithWetness(50), S), 1e-5f);
        }

        [Test]
        public void Hit_ReducesHealthAndAddsWetness_PistolValues()
        {
            var w = WeaponSettings.Default;
            var st = HealthMath.ApplyHit(HealthMath.Spawn(S), w, 0, 1, S);
            Assert.AreEqual(98, HealthMath.Health(st));
            Assert.AreEqual(4f, HealthMath.WetnessExact(st));
            Assert.AreEqual(0, st.TicksSinceHit);
        }

        [Test]
        public void Hit_FriendlyTeam_DoesNothing()
        {
            var before = HealthMath.Spawn(S);
            var after = HealthMath.ApplyHit(before, WeaponSettings.Default, 1, 1, S);
            Assert.AreEqual(before, after);
        }

        [Test]
        public void Hit_NoTeamIds_AreNotFriendly()
        {
            var after = HealthMath.ApplyHit(HealthMath.Spawn(S), WeaponSettings.Default, -1, -1, S);
            Assert.AreEqual(98, HealthMath.Health(after));
        }

        [Test]
        public void Hit_ClampsWetnessAndHealth_AndDeadIgnoresHits()
        {
            var st = HealthMath.ApplyHit(WithWetness(98), 1000, 50, S);
            Assert.AreEqual(0, HealthMath.Health(st));
            Assert.IsTrue(HealthMath.IsDead(st));
            Assert.AreEqual(100f, HealthMath.WetnessExact(st));
            Assert.AreEqual(st, HealthMath.ApplyHit(st, 5, 5, S));
        }

        [TestCase(40, 50)]
        [TestCase(70, 30)]
        [TestCase(95, 10)]
        public void Sickness_NeverTakesHealthBelowStageFloor(int wetness, int floor)
        {
            // Kurumayı engellemek için her saniye vur (damage 0, wetness 0 yeter: TicksSinceHit sıfırlanır).
            var st = WithWetness(wetness);
            for (int i = 0; i < 120 * Hz; i++)
            {
                if (i % Hz == 0)
                    st = HealthMath.ApplyHit(st, 0, 0, S);
                st = HealthMath.Tick(st, S);
            }
            Assert.AreEqual(floor, HealthMath.Health(st));
            Assert.AreEqual(floor * Hz, st.HealthUnits);
        }

        [Test]
        public void Sickness_BelowFloor_DoesNotHealOrHurt()
        {
            var st = WithWetness(95, 5);
            var after = HealthMath.Tick(st, S);
            Assert.AreEqual(5 * Hz, after.HealthUnits);
        }

        [Test]
        public void Sickness_DamageRateIsExactPerSecond()
        {
            var st = Run(WithWetness(95), Hz);
            Assert.AreEqual(100 * Hz - 2 * Hz, st.HealthUnits);
            st = Run(WithWetness(70), Hz);
            Assert.AreEqual(100 * Hz - 1 * Hz, st.HealthUnits);
        }

        [Test]
        public void Hit_CanKillFromFloor()
        {
            var st = WithWetness(95, 10);
            st = HealthMath.ApplyHit(st, 10, 4, S);
            Assert.IsTrue(HealthMath.IsDead(st));
            Assert.AreEqual(0, HealthMath.Health(st));
        }

        [Test]
        public void Dead_TickDoesNothing()
        {
            var st = HealthMath.ApplyHit(WithWetness(90), 1000, 0, S);
            var after = HealthMath.Tick(st, S);
            Assert.AreEqual(st, after);
        }

        // Kurumanın başladığı ilk tick'i bul (ıslaklık düşer).
        static int TicksUntilDrying(int wetness)
        {
            var st = WithWetness(wetness);
            for (int i = 1; i < 100 * Hz; i++)
            {
                var next = HealthMath.Tick(st, S);
                if (next.WetnessUnits < st.WetnessUnits)
                    return i;
                st = next;
            }
            return -1;
        }

        [TestCase(10, 3)]
        [TestCase(40, 5)]
        [TestCase(70, 7)]
        [TestCase(95, 10)]
        public void Drying_StartsAfterCurrentStageDelay(int wetness, int seconds)
        {
            Assert.AreEqual(seconds * Hz, TicksUntilDrying(wetness));
        }

        [Test]
        public void Drying_DrainsAtConfiguredRate()
        {
            var st = WithWetness(20);
            st = Run(st, 3 * Hz - 1);
            Assert.AreEqual(20 * Hz, st.WetnessUnits);
            st = Run(st, 1);
            Assert.AreEqual(20 * Hz - S.DrainPerSecond, st.WetnessUnits);
            st = Run(st, Hz);
            Assert.AreEqual(20 * Hz - 31 * S.DrainPerSecond, st.WetnessUnits);
        }

        [Test]
        public void Drying_NeverGoesBelowZero()
        {
            var st = Run(WithWetness(5), 30 * Hz);
            Assert.AreEqual(0, st.WetnessUnits);
        }

        [Test]
        public void Stage_LightensAsItDries()
        {
            var st = WithWetness(95);
            st = Run(st, 10 * Hz + 2 * Hz); // 10 sn bekle, ~2 sn kuru
            Assert.Less(HealthMath.StageIndex(st, S), 3);
        }

        [Test]
        public void Regen_OnlyWhenHealthyAfterDelay()
        {
            var st = WithWetness(0, 50);
            st = Run(st, 4 * Hz - 1);
            Assert.AreEqual(50 * Hz, st.HealthUnits);
            st = Run(st, 1);
            Assert.AreEqual(50 * Hz + S.RegenPerSecond, st.HealthUnits);
            st = Run(st, Hz - 1);
            Assert.AreEqual(55 * Hz, st.HealthUnits);
        }

        [Test]
        public void Regen_CapsAtMax()
        {
            var st = Run(WithWetness(0, 99), 20 * Hz);
            Assert.AreEqual(100 * Hz, st.HealthUnits);
        }

        [Test]
        public void Regen_NeverWhileSick()
        {
            var st = WithWetness(40, 60);
            for (int i = 0; i < 60 * Hz; i++)
            {
                if (i % Hz == 0)
                    st = HealthMath.ApplyHit(st, 0, 0, S);
                var next = HealthMath.Tick(st, S);
                Assert.LessOrEqual(next.HealthUnits, st.HealthUnits);
                st = next;
            }
        }

        [Test]
        public void Regen_NeverFromHitFreshStageUntilDelay()
        {
            var st = HealthMath.ApplyHit(HealthMath.Spawn(S), 10, 4, S);
            st = Run(st, 3 * Hz);
            Assert.AreEqual(90 * Hz, st.HealthUnits);
        }

        [Test]
        public void Clamping_KeepsStateInRange()
        {
            var st = new HealthState { HealthUnits = 99999, WetnessUnits = -50, TicksSinceHit = -3 };
            st = HealthMath.Tick(st, S);
            Assert.LessOrEqual(st.HealthUnits, 100 * Hz);
            Assert.GreaterOrEqual(st.WetnessUnits, 0);
            Assert.GreaterOrEqual(st.TicksSinceHit, 0);
        }

        [Test]
        public void Determinism_SameInputsSameOutputs()
        {
            HealthState Simulate()
            {
                var st = HealthMath.Spawn(S);
                var w = WeaponSettings.Default;
                for (int i = 0; i < 3000; i++)
                {
                    if (i % 7 == 0 && i % 500 < 200)
                        st = HealthMath.ApplyHit(st, w, 0, 1, S);
                    st = HealthMath.Tick(st, S);
                }
                return st;
            }
            var a = Simulate();
            var b = Simulate();
            Assert.AreEqual(a, b);
        }

        [Test]
        public void Sanitize_FixesBadConfig()
        {
            var bad = new HealthSettings
            {
                MaxHealth = -5, MaxWetness = 0, DrainPerSecond = -1, RegenDelaySeconds = -9, RegenPerSecond = -2,
                Stages = new[]
                {
                    new SicknessStage { Name = null, MinWetness = 20, DamagePerSecond = -1, HealthFloor = 5000, DryDelaySeconds = 99999 },
                    new SicknessStage { Name = "x", MinWetness = 0, DamagePerSecond = 2, HealthFloor = 1, DryDelaySeconds = 1 },
                },
            };
            var s = HealthSettings.Sanitize(bad);
            Assert.AreEqual(1, s.MaxHealth);
            Assert.AreEqual(1, s.MaxWetness);
            Assert.AreEqual(0, s.DrainPerSecond);
            Assert.AreEqual(0, s.RegenDelaySeconds);
            Assert.AreEqual(0, s.RegenPerSecond);
            Assert.AreEqual(0, s.Stages[0].MinWetness);
            Assert.AreEqual(string.Empty, s.Stages[0].Name);
            Assert.AreEqual(0, s.Stages[0].DamagePerSecond);
            Assert.AreEqual(1, s.Stages[0].HealthFloor);
            Assert.AreEqual(600, s.Stages[0].DryDelaySeconds);
            Assert.IsTrue(HealthSettings.IsValid(s));
            for (int i = 1; i < s.Stages.Length; i++)
                Assert.Greater(s.Stages[i].MinWetness, s.Stages[i - 1].MinWetness);
        }

        [Test]
        public void Sanitize_NullOrEmptyStages_FallBackToDefault_AndMathStillWorks()
        {
            var noStages = HealthSettings.Default;
            noStages.Stages = null;
            var s = HealthSettings.Sanitize(noStages);
            Assert.AreEqual(4, s.Stages.Length);
            var st = HealthMath.Tick(HealthMath.Spawn(default), default);
            Assert.IsFalse(HealthMath.IsDead(st));
        }

        [Test]
        public void Sanitize_DefaultIsUnchanged()
        {
            Assert.IsTrue(HealthSettings.IsValid(S));
            AssertSame(S, HealthSettings.Sanitize(S));
        }

        [Test]
        public void Default_MatchesAgreedValues()
        {
            Assert.AreEqual(4, S.Stages.Length);
            Assert.AreEqual(new[] { 0, 30, 60, 85 }, new[] { S.Stages[0].MinWetness, S.Stages[1].MinWetness, S.Stages[2].MinWetness, S.Stages[3].MinWetness });
            Assert.AreEqual(new[] { 0, 1, 1, 2 }, new[] { S.Stages[0].DamagePerSecond, S.Stages[1].DamagePerSecond, S.Stages[2].DamagePerSecond, S.Stages[3].DamagePerSecond });
            Assert.AreEqual(new[] { 0, 50, 30, 10 }, new[] { S.Stages[0].HealthFloor, S.Stages[1].HealthFloor, S.Stages[2].HealthFloor, S.Stages[3].HealthFloor });
            Assert.AreEqual(new[] { 3, 5, 7, 10 }, new[] { S.Stages[0].DryDelaySeconds, S.Stages[1].DryDelaySeconds, S.Stages[2].DryDelaySeconds, S.Stages[3].DryDelaySeconds });
            Assert.AreEqual(4, S.RegenDelaySeconds);
            Assert.AreEqual(5, S.RegenPerSecond);
        }

        [Test]
        public void HealthConfigAsset_MatchesDefault()
        {
            var config = AssetDatabase.LoadAssetAtPath<HealthConfig>("Assets/_Project/Config/HealthConfig.asset");
            Assert.IsNotNull(config, "HealthConfig.asset eksik");
            AssertSame(HealthSettings.Default, config.Settings);
        }

        [Test]
        public void WeaponConfigAsset_HasHitValues_AndMatchesDefault()
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponConfig>("Assets/_Project/Config/WeaponConfig.asset");
            Assert.IsNotNull(weapon, "WeaponConfig.asset eksik");
            Assert.AreEqual(WeaponSettings.Default, weapon.Settings);
            Assert.AreEqual(2, weapon.Settings.DamagePerHit);
            Assert.AreEqual(4, weapon.Settings.WetnessPerHit);
        }

        [Test]
        public void WeaponSanitize_ClampsHitValues()
        {
            var s = WeaponSettings.Sanitize(new WeaponSettings { DamagePerHit = -3, WetnessPerHit = 99999 });
            Assert.AreEqual(0, s.DamagePerHit);
            Assert.AreEqual(1000, s.WetnessPerHit);
        }

        [Test]
        public void Regen_WorksWhileHealthyWithSomeWetness()
        {
            var st = WithWetness(20, 50);
            st = Run(st, 4 * Hz);
            Assert.AreEqual(50 * Hz + S.RegenPerSecond, st.HealthUnits);
            Assert.AreEqual(0, HealthMath.StageIndex(st, S));
        }

        [Test]
        public void Drying_AcrossStageBoundary_KeepsCountingDelay()
        {
            // Zatürre'de 10 sn bekle; sonra kurur, Grip/Nezle/Sağlıklı'dan geçerken gecikme saymaya devam eder (sıfırlanmaz).
            var st = WithWetness(100);
            st = Run(st, 10 * Hz);
            int previous = HealthMath.StageIndex(st, S);
            bool crossed = false;
            for (int i = 0; i < 10 * Hz; i++)
            {
                var next = HealthMath.Tick(st, S);
                Assert.Less(next.WetnessUnits, st.WetnessUnits + 1, "kuruma kesintisiz sürmeli");
                Assert.LessOrEqual(next.WetnessUnits, st.WetnessUnits);
                int idx = HealthMath.StageIndex(next, S);
                if (idx < previous) crossed = true;
                previous = idx;
                st = next;
                if (st.WetnessUnits == 0) break;
            }
            Assert.IsTrue(crossed);
            Assert.AreEqual(0, st.WetnessUnits);
        }

        [Test]
        public void Tick_WithBadStageOrder_UsesSanitizedStages()
        {
            var bad = HealthSettings.Default;
            bad.Stages = new[]
            {
                new SicknessStage { Name = "A", MinWetness = 10, DamagePerSecond = 0, HealthFloor = 0, DryDelaySeconds = 3 },
                new SicknessStage { Name = "B", MinWetness = 50, DamagePerSecond = 6, HealthFloor = 40, DryDelaySeconds = 3 },
                new SicknessStage { Name = "C", MinWetness = 20, DamagePerSecond = 1, HealthFloor = 10, DryDelaySeconds = 3 },
            };
            var clean = HealthSettings.Sanitize(bad);
            var st = new HealthState { HealthUnits = 100 * Hz, WetnessUnits = 60 * Hz, TicksSinceHit = 0 };
            var a = HealthMath.Tick(st, bad);
            var b = HealthMath.Tick(st, clean);
            Assert.AreEqual(b, a);
            Assert.AreEqual(0, clean.Stages[0].MinWetness);
            for (int i = 1; i < clean.Stages.Length; i++)
                Assert.Greater(clean.Stages[i].MinWetness, clean.Stages[i - 1].MinWetness);
        }

        [Test]
        public void IsValid_RejectsOutOfRange_SoPrepareSanitizes()
        {
            var bad = HealthSettings.Default;
            bad.DrainPerSecond = 2_000_000_000;
            Assert.IsFalse(HealthSettings.IsValid(bad));
            var st = HealthMath.Tick(WithWetness(50), bad);
            Assert.GreaterOrEqual(st.WetnessUnits, 0);
            var nullName = HealthSettings.Default;
            nullName.Stages[0].Name = null;
            Assert.IsTrue(HealthSettings.IsValid(nullName));
        }

        [Test]
        public void TestScene_DummiesReferenceConfigs()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/WaterPistolTest.unity", UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                int count = 0;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var dummy in root.GetComponentsInChildren<WaterWar.Client.TargetDummy>(true))
                    {
                        count++;
                        var so = new SerializedObject(dummy);
                        Assert.IsNotNull(so.FindProperty("healthConfig").objectReferenceValue, dummy.name);
                        Assert.IsNotNull(so.FindProperty("weaponConfig").objectReferenceValue, dummy.name);
                    }
                Assert.Greater(count, 0);
            }
            finally
            {
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
            }
        }

        static void AssertSame(HealthSettings expected, HealthSettings actual)
        {
            Assert.AreEqual(expected.MaxHealth, actual.MaxHealth);
            Assert.AreEqual(expected.MaxWetness, actual.MaxWetness);
            Assert.AreEqual(expected.DrainPerSecond, actual.DrainPerSecond);
            Assert.AreEqual(expected.RegenDelaySeconds, actual.RegenDelaySeconds);
            Assert.AreEqual(expected.RegenPerSecond, actual.RegenPerSecond);
            Assert.AreEqual(expected.Stages.Length, actual.Stages.Length);
            for (int i = 0; i < expected.Stages.Length; i++)
                Assert.AreEqual(expected.Stages[i], actual.Stages[i], $"stage {i}");
        }
    }
}
