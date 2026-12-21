using UnityEngine;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Gameplay.Base
{
    /// <summary>
    /// Taş ve depo hesabı (#25). Saf ve deterministiktir; Time, Random ve global durum kullanmaz, tam sayı matematiği kullanır.
    /// Sunucu otoriterdir; client aynı fonksiyonları tahmin/gösterim için çağırabilir.
    /// </summary>
    public static class StoneDepotMath
    {
        const int Scale = StoneDepotSettings.TickRate;

        /// <summary>Tam canlı yeni taş.</summary>
        public static StoneState SpawnStone(in StoneDepotSettings settings)
        {
            var s = StoneDepotSettings.Prepare(settings);
            return new StoneState { Health = s.StoneMaxHealth };
        }

        /// <summary>Maç başı dolu yeni depo.</summary>
        public static DepotState SpawnDepot(in StoneDepotSettings settings)
        {
            var s = StoneDepotSettings.Prepare(settings);
            return new DepotState { Water = s.DepotCapacity, ProductionCarry = 0 };
        }

        public static bool IsBroken(in StoneState stone) => stone.Health <= 0;

        /// <summary>
        /// Rakip isabeti. Takım kimlikleri eşitse ya da biri negatif (bilinmeyen) ise hiçbir şey yapmaz; kırık taşa da isabet etmez.
        /// Aksi halde can -= damage (0'ın altına inmez). Taş iyileşmez; ıslaklık uygulanmaz.
        /// </summary>
        // Sunucu takım kimliklerini kendi kayıtlarından alır; client'tan gelen değere asla güvenme.
        public static StoneState ApplyHit(StoneState stone, int damage, int attackerTeamId, int stoneTeamId, in StoneDepotSettings settings)
        {
            if (attackerTeamId < 0 || stoneTeamId < 0 || attackerTeamId == stoneTeamId)
                return stone;
            var s = StoneDepotSettings.Prepare(settings);
            stone.Health = Mathf.Clamp(stone.Health, 0, s.StoneMaxHealth);
            if (stone.Health <= 0)
                return stone;
            stone.Health = Mathf.Max(0, stone.Health - Mathf.Clamp(damage, 0, 100000));
            return stone;
        }

        /// <summary>Silah ayarındaki taş hasarıyla takım kontrollü isabet.</summary>
        public static StoneState ApplyHit(StoneState stone, in WeaponSettings weapon, int attackerTeamId, int stoneTeamId, in StoneDepotSettings settings)
            => ApplyHit(stone, weapon.StoneDamagePerHit, attackerTeamId, stoneTeamId, settings);

        /// <summary>
        /// Bir tick'lik üretim; tick başına bir kez çağır. Taş kırık değilse depoya saniyede tam ProductionPerSecond birim ekler
        /// (tick başına ProductionPerSecond/30; artık DepotState.ProductionCarry'de birikir, kayma olmaz). Fazlası kaybolur.
        /// Kırıkken üretim durur; depodaki su kalır.
        /// </summary>
        public static DepotState Tick(DepotState depot, in StoneState stone, in StoneDepotSettings settings)
        {
            var s = StoneDepotSettings.Prepare(settings);
            depot.Water = Mathf.Clamp(depot.Water, 0, s.DepotCapacity);
            depot.ProductionCarry = Mathf.Clamp(depot.ProductionCarry, 0, Scale - 1);
            if (stone.Health <= 0)
                return depot;

            int total = depot.ProductionCarry + s.ProductionPerSecond;
            int add = total / Scale;
            depot.ProductionCarry = total % Scale;
            depot.Water = Mathf.Min(s.DepotCapacity, depot.Water + add);
            return depot;
        }

        /// <summary>Menzil içinde mi (mesafe karesi, m²)? NaN/negatif mesafe menzil dışıdır.</summary>
        public static bool IsInRange(float distanceSqr, in StoneDepotSettings settings)
        {
            var s = StoneDepotSettings.Prepare(settings);
            return !float.IsNaN(distanceSqr) && distanceSqr >= 0f && distanceSqr <= s.RefillRangeMeters * s.RefillRangeMeters;
        }

        /// <summary>
        /// Bir tick'lik doldurma; etkileşim tuşu basılıyken tick başına bir kez çağır. Dönüş: depodan tüpe aktarılan su.
        /// Sadece KENDİ takımının deposundan (depotTeamId == playerTeamId, ikisi de >= 0) ve menzil içindeyken çalışır;
        /// rakip depodan su çalma M2'dir (bu kontrol kaldırılınca açılır). Aktarılan = min(RefillPerTick, tüpte boş yer, depodaki su);
        /// depo tam o kadar azalır, tüp o kadar artar. Birden fazla oyuncu için aynı depoyla art arda çağır.
        /// </summary>
        // Takım kimlikleri ve konumlar sunucunun kendi kayıtlarından gelir; client'tan gelen değere asla güvenme.
        public static int Refill(ref WeaponState tank, ref DepotState depot, in WeaponSettings weapon, in StoneDepotSettings settings,
            int depotTeamId, int playerTeamId, float distanceSqr, bool interactHeld)
        {
            if (!interactHeld || depotTeamId < 0 || depotTeamId != playerTeamId)
                return 0;
            if (!IsInRange(distanceSqr, settings))
                return 0;

            var w = WeaponSettings.Sanitize(weapon);
            var s = StoneDepotSettings.Prepare(settings);
            tank.Water = Mathf.Clamp(tank.Water, 0, w.Capacity);
            depot.Water = Mathf.Clamp(depot.Water, 0, s.DepotCapacity);

            int amount = Mathf.Min(w.RefillPerTick, Mathf.Min(w.Capacity - tank.Water, depot.Water));
            if (amount <= 0)
                return 0;
            tank.Water += amount;
            depot.Water -= amount;
            return amount;
        }

        /// <summary>Depo doluluğu 0..1. HUD için.</summary>
        public static float DepotFillNormalized(in DepotState depot, in StoneDepotSettings settings)
        {
            var s = StoneDepotSettings.Prepare(settings);
            return s.DepotCapacity <= 0 ? 0f : Mathf.Clamp01(depot.Water / (float)s.DepotCapacity);
        }

        /// <summary>Taşın can oranı 0..1. HUD için.</summary>
        public static float StoneHealthNormalized(in StoneState stone, in StoneDepotSettings settings)
        {
            var s = StoneDepotSettings.Prepare(settings);
            return Mathf.Clamp01(stone.Health / (float)s.StoneMaxHealth);
        }
    }
}
