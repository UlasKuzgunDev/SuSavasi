using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using WaterWar.Client;
using WaterWar.Gameplay.Base;
using WaterWar.Gameplay.Health;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Tests.EditMode
{
    public class StoneDepotMathTests
    {
        static readonly StoneDepotSettings S = StoneDepotSettings.Default;
        static readonly WeaponSettings W = WeaponSettings.Default;
        const int Hz = StoneDepotSettings.TickRate;
        const int Own = 0;
        const int Enemy = 1;

        static DepotState Run(DepotState depot, in StoneState stone, int ticks)
        {
            for (int i = 0; i < ticks; i++)
                depot = StoneDepotMath.Tick(depot, stone, S);
            return depot;
        }

        static int Wait(int matchSeconds) => RespawnMath.WaitTicks(matchSeconds * Hz, S) / Hz;

        // Üretim

        [Test]
        public void Spawn_StoneFullHealth_DepotFull()
        {
            Assert.AreEqual(600, StoneDepotMath.SpawnStone(S).Health);
            Assert.AreEqual(6000, StoneDepotMath.SpawnDepot(S).Water);
            Assert.IsFalse(StoneDepotMath.IsBroken(StoneDepotMath.SpawnStone(S)));
        }

        [Test]
        public void Production_ExactlyHundredPerSecond_NoDrift()
        {
            var stone = StoneDepotMath.SpawnStone(S);
            var depot = new DepotState { Water = 0 };
            for (int sec = 1; sec <= 40; sec++)
            {
                depot = Run(depot, stone, Hz);
                Assert.AreEqual(sec * 100, depot.Water, $"saniye {sec}");
            }
            // 7 tick sonrası 23 değil 23.33 -> 23; artık taşınır, 60 sn'de tam 6000.
            Assert.AreEqual(23, Run(new DepotState(), stone, 7).Water);
            Assert.AreEqual(6000, Run(new DepotState(), stone, Hz * 60).Water);
        }

        [Test]
        public void Production_NonDivisibleRate_StillExactPerSecond()
        {
            var s = S;
            s.ProductionPerSecond = 7;
            s.DepotCapacity = 100000;
            var stone = StoneDepotMath.SpawnStone(s);
            var depot = new DepotState();
            for (int i = 0; i < Hz * 100; i++)
                depot = StoneDepotMath.Tick(depot, stone, s);
            Assert.AreEqual(700, depot.Water);
        }

        [Test]
        public void Production_CapsAtCapacity_OverflowLost()
        {
            var stone = StoneDepotMath.SpawnStone(S);
            var depot = new DepotState { Water = 5950 };
            depot = Run(depot, stone, Hz * 5);
            Assert.AreEqual(6000, depot.Water);
            depot = Run(depot, stone, Hz * 5);
            Assert.AreEqual(6000, depot.Water);
        }

        [Test]
        public void Production_BrokenStone_NoProduction_WaterRemains()
        {
            var broken = new StoneState { Health = 0 };
            var depot = new DepotState { Water = 1234 };
            depot = Run(depot, broken, Hz * 10);
            Assert.AreEqual(1234, depot.Water);
        }

        [Test]
        public void Production_BrokenStone_CarryUnchanged()
        {
            var broken = new StoneState { Health = 0 };
            var depot = new DepotState { Water = 10, ProductionCarry = 17 };
            depot = Run(depot, broken, 50);
            Assert.AreEqual(17, depot.ProductionCarry);
            Assert.AreEqual(10, depot.Water);
        }

        [Test]
        public void Production_AfterDrain_RefillsAtHundredPerSecond()
        {
            var stone = StoneDepotMath.SpawnStone(S);
            var depot = new DepotState { Water = 0 };
            depot = Run(depot, stone, Hz * 3);
            Assert.AreEqual(300, depot.Water);
        }

        // Doldurma

        [Test]
        public void Refill_AddsRefillPerTick_AndDepotLosesSame()
        {
            var tank = new WeaponState { Water = 0 };
            var depot = StoneDepotMath.SpawnDepot(S);
            int moved = StoneDepotMath.Refill(ref tank, ref depot, W, S, Own, Own, 1f, true);
            Assert.AreEqual(W.RefillPerTick, moved);
            Assert.AreEqual(W.RefillPerTick, tank.Water);
            Assert.AreEqual(6000 - W.RefillPerTick, depot.Water);
        }

        [Test]
        public void Refill_EmptyToFull_TakesAboutThreeSeconds_Conserves()
        {
            var tank = new WeaponState();
            var depot = StoneDepotMath.SpawnDepot(S);
            int ticks = 0;
            while (tank.Water < W.Capacity && ticks < 1000)
            {
                StoneDepotMath.Refill(ref tank, ref depot, W, S, Own, Own, 0f, true);
                ticks++;
            }
            Assert.AreEqual(W.Capacity, tank.Water);
            Assert.AreEqual(6000 - W.Capacity, depot.Water);
            Assert.AreEqual(Mathf.CeilToInt(W.Capacity / (float)W.RefillPerTick), ticks);
            Assert.That(ticks / (float)Hz, Is.InRange(2.5f, 3.5f));
        }

        [Test]
        public void Refill_LimitedByTankFreeSpace()
        {
            var tank = new WeaponState { Water = W.Capacity - 5 };
            var depot = StoneDepotMath.SpawnDepot(S);
            int moved = StoneDepotMath.Refill(ref tank, ref depot, W, S, Own, Own, 0f, true);
            Assert.AreEqual(5, moved);
            Assert.AreEqual(W.Capacity, tank.Water);
            Assert.AreEqual(5995, depot.Water);
            Assert.AreEqual(0, StoneDepotMath.Refill(ref tank, ref depot, W, S, Own, Own, 0f, true));
            Assert.AreEqual(5995, depot.Water);
        }

        [Test]
        public void Refill_LimitedByDepotWater()
        {
            var tank = new WeaponState { Water = 0 };
            var depot = new DepotState { Water = 9 };
            int moved = StoneDepotMath.Refill(ref tank, ref depot, W, S, Own, Own, 0f, true);
            Assert.AreEqual(9, moved);
            Assert.AreEqual(9, tank.Water);
            Assert.AreEqual(0, depot.Water);
            Assert.AreEqual(0, StoneDepotMath.Refill(ref tank, ref depot, W, S, Own, Own, 0f, true));
        }

        [Test]
        public void Refill_DepotWithoutProduction_RemainingWaterStillUsable()
        {
            var tank = new WeaponState();
            var depot = new DepotState { Water = 100 };
            int moved = StoneDepotMath.Refill(ref tank, ref depot, W, S, Own, Own, 0f, true);
            Assert.AreEqual(W.RefillPerTick, moved);
        }

        [Test]
        public void Refill_PreservesCooldownAndShotIndex()
        {
            var tank = new WeaponState { Water = 10, CooldownTicks = 3, ShotIndex = 77 };
            var depot = StoneDepotMath.SpawnDepot(S);
            StoneDepotMath.Refill(ref tank, ref depot, W, S, Own, Own, 0f, true);
            Assert.AreEqual(3, tank.CooldownTicks);
            Assert.AreEqual(77u, tank.ShotIndex);
        }

        [Test]
        public void Refill_TwoPlayers_ShareDepot_Conserves()
        {
            var a = new WeaponState();
            var b = new WeaponState();
            var depot = new DepotState { Water = 20 };
            StoneDepotMath.Refill(ref a, ref depot, W, S, Own, Own, 0f, true);
            StoneDepotMath.Refill(ref b, ref depot, W, S, Own, Own, 0f, true);
            Assert.AreEqual(20, a.Water + b.Water + depot.Water);
            Assert.AreEqual(14, a.Water);
            Assert.AreEqual(6, b.Water);
            Assert.AreEqual(0, depot.Water);
        }

        [Test]
        public void Refill_RangeBoundary()
        {
            var depot = StoneDepotMath.SpawnDepot(S);
            var tank = new WeaponState();
            Assert.Greater(StoneDepotMath.Refill(ref tank, ref depot, W, S, Own, Own, 4f, true), 0, "tam 2 m menzilde");
            tank = new WeaponState();
            Assert.AreEqual(0, StoneDepotMath.Refill(ref tank, ref depot, W, S, Own, Own, 4.01f, true));
            Assert.AreEqual(0, tank.Water);
        }

        [Test]
        public void Refill_NotHoldingOrBadDistance_Nothing()
        {
            var depot = StoneDepotMath.SpawnDepot(S);
            var tank = new WeaponState();
            Assert.AreEqual(0, StoneDepotMath.Refill(ref tank, ref depot, W, S, Own, Own, 0f, false));
            Assert.AreEqual(0, StoneDepotMath.Refill(ref tank, ref depot, W, S, Own, Own, float.NaN, true));
            Assert.AreEqual(0, StoneDepotMath.Refill(ref tank, ref depot, W, S, Own, Own, -1f, true));
            Assert.AreEqual(0, tank.Water);
            Assert.AreEqual(6000, depot.Water);
        }

        [Test]
        public void Refill_EnemyDepot_NotAllowed()
        {
            var depot = StoneDepotMath.SpawnDepot(S);
            var tank = new WeaponState();
            Assert.AreEqual(0, StoneDepotMath.Refill(ref tank, ref depot, W, S, Enemy, Own, 0f, true));
            Assert.AreEqual(0, tank.Water);
            Assert.AreEqual(6000, depot.Water);
        }

        [Test]
        public void Refill_UnknownTeams_NotAllowed()
        {
            var depot = StoneDepotMath.SpawnDepot(S);
            var tank = new WeaponState();
            Assert.AreEqual(0, StoneDepotMath.Refill(ref tank, ref depot, W, S, -1, -1, 0f, true));
        }

        // Taş hasarı

        [Test]
        public void StoneHit_EnemyDamagesByStoneDamagePerHit()
        {
            var stone = StoneDepotMath.SpawnStone(S);
            stone = StoneDepotMath.ApplyHit(stone, W, Enemy, Own, S);
            Assert.AreEqual(598, stone.Health);
            stone = StoneDepotMath.ApplyHit(stone, 5, Enemy, Own, S);
            Assert.AreEqual(593, stone.Health);
        }

        [Test]
        public void StoneHit_OwnTeam_NoDamage()
        {
            var stone = StoneDepotMath.SpawnStone(S);
            var after = StoneDepotMath.ApplyHit(stone, W, Own, Own, S);
            Assert.AreEqual(600, after.Health);
        }

        [Test]
        public void StoneHit_300Hits_BreaksAndStaysBroken()
        {
            var stone = StoneDepotMath.SpawnStone(S);
            for (int i = 0; i < 299; i++)
                stone = StoneDepotMath.ApplyHit(stone, W, Enemy, Own, S);
            Assert.AreEqual(2, stone.Health);
            Assert.IsFalse(StoneDepotMath.IsBroken(stone));
            stone = StoneDepotMath.ApplyHit(stone, W, Enemy, Own, S);
            Assert.AreEqual(0, stone.Health);
            Assert.IsTrue(StoneDepotMath.IsBroken(stone));
            for (int i = 0; i < 10; i++)
                stone = StoneDepotMath.ApplyHit(stone, W, Enemy, Own, S);
            Assert.AreEqual(0, stone.Health);
        }

        [Test]
        public void StoneHit_UnknownTeamId_NoDamage()
        {
            var stone = StoneDepotMath.SpawnStone(S);
            Assert.AreEqual(600, StoneDepotMath.ApplyHit(stone, W, -1, Own, S).Health);
            Assert.AreEqual(600, StoneDepotMath.ApplyHit(stone, W, Enemy, -1, S).Health);
            Assert.AreEqual(600, StoneDepotMath.ApplyHit(stone, W, -1, -1, S).Health);
        }

        [Test]
        public void StoneHit_NeverBelowZero()
        {
            var stone = new StoneState { Health = 1 };
            stone = StoneDepotMath.ApplyHit(stone, 50, Enemy, Own, S);
            Assert.AreEqual(0, stone.Health);
        }

        [Test]
        public void Stone_NeverHeals_OverTime()
        {
            var stone = StoneDepotMath.ApplyHit(StoneDepotMath.SpawnStone(S), 100, Enemy, Own, S);
            var depot = new DepotState();
            for (int i = 0; i < Hz * 600; i++)
                depot = StoneDepotMath.Tick(depot, stone, S);
            Assert.AreEqual(500, stone.Health);
        }

        [Test]
        public void StoneHit_NegativeDamage_DoesNotHeal()
        {
            var stone = new StoneState { Health = 100 };
            stone = StoneDepotMath.ApplyHit(stone, -50, Enemy, Own, S);
            Assert.AreEqual(100, stone.Health);
        }

        // HUD

        [Test]
        public void Hud_Normalized()
        {
            Assert.AreEqual(1f, StoneDepotMath.DepotFillNormalized(StoneDepotMath.SpawnDepot(S), S), 1e-6f);
            Assert.AreEqual(0.5f, StoneDepotMath.DepotFillNormalized(new DepotState { Water = 3000 }, S), 1e-6f);
            Assert.AreEqual(0f, StoneDepotMath.DepotFillNormalized(new DepotState(), S), 1e-6f);
            Assert.AreEqual(1f, StoneDepotMath.StoneHealthNormalized(StoneDepotMath.SpawnStone(S), S), 1e-6f);
            Assert.AreEqual(0.5f, StoneDepotMath.StoneHealthNormalized(new StoneState { Health = 300 }, S), 1e-6f);
            Assert.AreEqual(0f, StoneDepotMath.StoneHealthNormalized(new StoneState(), S), 1e-6f);
        }

        // Yeniden doğma

        [Test]
        public void Respawn_Formula()
        {
            Assert.AreEqual(5, Wait(0));
            Assert.AreEqual(5 * Hz, RespawnMath.WaitTicks(5 * 60 * Hz - 1, S), "4:59 hâlâ 5 sn");
            Assert.AreEqual(8 * Hz, RespawnMath.WaitTicks(5 * 60 * Hz, S), "5:00 -> 8 sn");
            Assert.AreEqual(11 * Hz, RespawnMath.WaitTicks(10 * 60 * Hz, S), "10:00 -> 11 sn");
            Assert.AreEqual(14 * Hz, RespawnMath.WaitTicks(15 * 60 * Hz, S));
            Assert.AreEqual(17 * Hz, RespawnMath.WaitTicks(20 * 60 * Hz, S));
            Assert.AreEqual(20 * Hz, RespawnMath.WaitTicks(25 * 60 * Hz, S));
        }

        [Test]
        public void Respawn_CappedAt20Seconds_LargeAndExtremeTimes()
        {
            Assert.AreEqual(20 * Hz, RespawnMath.WaitTicks(30 * 60 * Hz, S));
            Assert.AreEqual(20 * Hz, RespawnMath.WaitTicks(int.MaxValue, S));
        }

        [Test]
        public void Respawn_MaxBelowBase_ReturnsMax()
        {
            var s = S;
            s.RespawnMaxSeconds = 3;
            Assert.AreEqual(3 * Hz, RespawnMath.WaitTicks(0, s));
            Assert.AreEqual(3 * Hz, RespawnMath.WaitTicks(600 * Hz, s));
        }

        [Test]
        public void Respawn_NegativeElapsed_TreatedAsZero()
        {
            Assert.AreEqual(5 * Hz, RespawnMath.WaitTicks(-100, S));
        }

        [Test]
        public void Respawn_BrokenStone_CannotRespawn()
        {
            Assert.IsFalse(RespawnMath.CanRespawn(true));
            Assert.IsTrue(RespawnMath.CanRespawn(false));
            Assert.IsFalse(RespawnMath.CanRespawn(new StoneState { Health = 0 }));
            Assert.IsTrue(RespawnMath.CanRespawn(StoneDepotMath.SpawnStone(S)));
        }

        [Test]
        public void Respawn_SpawnState_FullHealth_NoWetness_TankUntouched()
        {
            var vitals = HealthMath.Spawn(HealthSettings.Default);
            Assert.AreEqual(100, HealthMath.Health(vitals));
            Assert.AreEqual(0f, HealthMath.WetnessExact(vitals));
            // Doğuş tüpe dokunmaz: WeaponState hiç çağrılmaz, ölmeden önceki su aynen kalır (#25).
        }

        // Ayarlar

        [Test]
        public void Default_MatchesDecision25()
        {
            var d = StoneDepotSettings.Default;
            Assert.AreEqual(6000, d.DepotCapacity);
            Assert.AreEqual(100, d.ProductionPerSecond);
            Assert.AreEqual(600, d.StoneMaxHealth);
            Assert.AreEqual(2f, d.RefillRangeMeters);
            Assert.AreEqual(5, d.RespawnBaseSeconds);
            Assert.AreEqual(3, d.RespawnStepSeconds);
            Assert.AreEqual(300, d.RespawnStepIntervalSeconds);
            Assert.AreEqual(20, d.RespawnMaxSeconds);
            Assert.AreEqual(2, WeaponSettings.Default.StoneDamagePerHit);
            Assert.IsTrue(StoneDepotSettings.IsValid(d));
        }

        [Test]
        public void ConfigAsset_MatchesDefault()
        {
            var config = AssetDatabase.LoadAssetAtPath<StoneDepotConfig>("Assets/_Project/Config/StoneDepotConfig.asset");
            Assert.IsNotNull(config, "StoneDepotConfig.asset eksik");
            Assert.AreEqual(StoneDepotSettings.Default, config.Settings);
        }

        [Test]
        public void WeaponConfigAsset_StoneDamagePerHitIsTwo()
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponConfig>("Assets/_Project/Config/WeaponConfig.asset");
            Assert.IsNotNull(weapon);
            Assert.AreEqual(2, weapon.Settings.StoneDamagePerHit);
            Assert.AreEqual(WeaponSettings.Default, weapon.Settings);
        }

        [Test]
        public void Sanitize_ClampsBadValues_AndIsValidAgrees()
        {
            var bad = new StoneDepotSettings
            {
                DepotCapacity = -1, ProductionPerSecond = -5, StoneMaxHealth = 0, RefillRangeMeters = float.NaN,
                RespawnBaseSeconds = -1, RespawnStepSeconds = 9999, RespawnStepIntervalSeconds = 0, RespawnMaxSeconds = -3,
            };
            Assert.IsFalse(StoneDepotSettings.IsValid(bad));
            var fixedSettings = StoneDepotSettings.Sanitize(bad);
            Assert.IsTrue(StoneDepotSettings.IsValid(fixedSettings));
            Assert.AreEqual(0, fixedSettings.DepotCapacity);
            Assert.AreEqual(0, fixedSettings.ProductionPerSecond);
            Assert.AreEqual(1, fixedSettings.StoneMaxHealth);
            Assert.AreEqual(2f, fixedSettings.RefillRangeMeters);
            Assert.AreEqual(600, fixedSettings.RespawnStepSeconds);
            Assert.AreEqual(1, fixedSettings.RespawnStepIntervalSeconds);
            Assert.AreEqual(fixedSettings, StoneDepotSettings.Sanitize(fixedSettings));
            Assert.IsFalse(StoneDepotSettings.IsValid(default));
        }

        [Test]
        public void DefaultSettingsStruct_DoesNotThrowOrDivideByZero()
        {
            Assert.DoesNotThrow(() => RespawnMath.WaitTicks(1000, default));
            Assert.DoesNotThrow(() => StoneDepotMath.Tick(new DepotState(), new StoneState { Health = 5 }, default));
        }

        [Test]
        public void WeaponSanitize_ClampsStoneDamagePerHit()
        {
            var w = WeaponSettings.Default;
            w.StoneDamagePerHit = -4;
            Assert.AreEqual(0, WeaponSettings.Sanitize(w).StoneDamagePerHit);
            w.StoneDamagePerHit = 5000;
            Assert.AreEqual(1000, WeaponSettings.Sanitize(w).StoneDamagePerHit);
            w.StoneDamagePerHit = 7;
            Assert.AreEqual(7, WeaponSettings.Sanitize(w).StoneDamagePerHit);
        }

        // Deneme sahnesi

        [Test]
        public void TestScene_HasOwnAndEnemyBase_WithConfigs()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                "Assets/_Project/Scenes/WaterPistolTest.unity", UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                bool own = false, enemy = false;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var b in root.GetComponentsInChildren<TestStoneDepot>(true))
                    {
                        var so = new SerializedObject(b);
                        Assert.IsNotNull(so.FindProperty("stoneDepotConfig").objectReferenceValue, b.name);
                        Assert.IsNotNull(so.FindProperty("stoneRenderer").objectReferenceValue, b.name);
                        Assert.IsNotNull(so.FindProperty("depotVisual").objectReferenceValue, b.name);
                        int team = so.FindProperty("teamId").intValue;
                        own |= team == 0;
                        enemy |= team == 1;
                    }
                Assert.IsTrue(own && enemy);
            }
            finally
            {
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
