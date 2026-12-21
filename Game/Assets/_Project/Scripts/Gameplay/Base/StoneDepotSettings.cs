using System;
using UnityEngine;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Gameplay.Base
{
    /// <summary>
    /// Taş, depo ve yeniden doğma ayarları (bkz. karar #25). Bütün sayıları buradan oku.
    /// <c>default(StoneDepotSettings)</c> hep sıfırdır: <see cref="Default"/> veya bir <see cref="StoneDepotConfig"/> kullan.
    /// Saniyelik alanlar "saniyede tam sayı"dır; tick'e <see cref="TickRate"/> (30 Hz) ile çevrilir.
    /// </summary>
    [Serializable]
    public struct StoneDepotSettings
    {
        /// <summary>Varsayılan tick hızı; silah koduyla aynı sabit.</summary>
        public const int TickRate = WeaponSettings.AssumedTickRate;

        /// <summary>Depo kapasitesi (su birimi; silahın Capacity'siyle aynı birim).</summary>
        public int DepotCapacity;

        /// <summary>Taşın, kırılmadıkça depoya eklediği su (saniyede birim).</summary>
        public int ProductionPerSecond;

        /// <summary>Taşın başlangıç canı.</summary>
        public int StoneMaxHealth;

        /// <summary>Depodan doldurma menzili (m), oyuncu ile depo arası.</summary>
        public float RefillRangeMeters;

        /// <summary>Yeniden doğma bekleme süresi, maçın başında (sn).</summary>
        public int RespawnBaseSeconds;

        /// <summary>Her tam <see cref="RespawnStepIntervalSeconds"/> için bekleme süresine eklenen sn.</summary>
        public int RespawnStepSeconds;

        /// <summary>Bekleme süresinin bir kademe arttığı maç süresi (sn). GDD: 300 (5 dk).</summary>
        public int RespawnStepIntervalSeconds;

        /// <summary>Bekleme süresinin üst sınırı (sn).</summary>
        public int RespawnMaxSeconds;

        public static StoneDepotSettings Default => new StoneDepotSettings
        {
            DepotCapacity = 6000,
            ProductionPerSecond = 100,
            StoneMaxHealth = 600,
            RefillRangeMeters = 2f,
            RespawnBaseSeconds = 5,
            RespawnStepSeconds = 3,
            RespawnStepIntervalSeconds = 300,
            RespawnMaxSeconds = 20,
        };

        /// <summary>Geçersiz değerleri temizle: tam sayılar aralığa kırpılır, NaN/Infinity menzil varsayılana döner.</summary>
        public static StoneDepotSettings Sanitize(in StoneDepotSettings s)
        {
            return new StoneDepotSettings
            {
                DepotCapacity = Mathf.Clamp(s.DepotCapacity, 0, 1000000),
                ProductionPerSecond = Mathf.Clamp(s.ProductionPerSecond, 0, 100000),
                StoneMaxHealth = Mathf.Clamp(s.StoneMaxHealth, 1, 1000000),
                RefillRangeMeters = IsFinite(s.RefillRangeMeters) ? Mathf.Clamp(s.RefillRangeMeters, 0f, 100f) : Default.RefillRangeMeters,
                RespawnBaseSeconds = Mathf.Clamp(s.RespawnBaseSeconds, 0, 600),
                RespawnStepSeconds = Mathf.Clamp(s.RespawnStepSeconds, 0, 600),
                RespawnStepIntervalSeconds = Mathf.Clamp(s.RespawnStepIntervalSeconds, 1, 36000),
                RespawnMaxSeconds = Mathf.Clamp(s.RespawnMaxSeconds, 0, 600),
            };
        }

        /// <summary>Ayar zaten temiz mi (Sanitize değiştirmez)? Sanitize ile aynı sınırları uygular.</summary>
        public static bool IsValid(in StoneDepotSettings s)
        {
            return s.DepotCapacity >= 0 && s.DepotCapacity <= 1000000
                && s.ProductionPerSecond >= 0 && s.ProductionPerSecond <= 100000
                && s.StoneMaxHealth >= 1 && s.StoneMaxHealth <= 1000000
                && IsFinite(s.RefillRangeMeters) && s.RefillRangeMeters >= 0f && s.RefillRangeMeters <= 100f
                && s.RespawnBaseSeconds >= 0 && s.RespawnBaseSeconds <= 600
                && s.RespawnStepSeconds >= 0 && s.RespawnStepSeconds <= 600
                && s.RespawnStepIntervalSeconds >= 1 && s.RespawnStepIntervalSeconds <= 36000
                && s.RespawnMaxSeconds >= 0 && s.RespawnMaxSeconds <= 600;
        }

        /// <summary>Geçerliyse aynen, değilse temizlenmiş kopya döndür.</summary>
        public static StoneDepotSettings Prepare(in StoneDepotSettings s) => IsValid(s) ? s : Sanitize(s);

        static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
