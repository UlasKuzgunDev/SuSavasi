using System;
using UnityEngine;

namespace WaterWar.Gameplay.Weapons
{
    /// <summary>
    /// Silah ayarları. Bütün sayıları buradan oku; kodda sabit sayı kullanma.
    /// <c>default(WeaponSettings)</c> hep sıfırdır: <see cref="Default"/> veya bir <see cref="WeaponConfig"/> asset'i kullan.
    /// DİKKAT: tick sayısıyla verilen alanlar (FireIntervalTicks, LifetimeTicks) 30 Hz ağ tick'ini varsayar;
    /// tick hızı değişirse bu değerler yeniden hesaplanmalıdır (bkz. <see cref="FireIntervalTicksFor"/>).
    /// </summary>
    [Serializable]
    public struct WeaponSettings
    {
        public const int AssumedTickRate = 30;

        /// <summary>Hazne büyüklüğü (tam sayı su birimi).</summary>
        public int Capacity;

        /// <summary>Atış başına harcanan su. Haznede bu kadar su yoksa atış yapılmaz.</summary>
        public int WaterPerShot;

        /// <summary>Doldurma sırasında tick başına eklenen su (depodan, E basılıyken). 30 Hz'de 14 ile boştan dolu ~2.9 sn. 30 Hz tick'e bağlıdır.</summary>
        public int RefillPerTick;

        /// <summary>Atışlar arası tick sayısı (30 Hz'de 4 = 7.5 atış/sn). 30 Hz tick'e bağlıdır.</summary>
        public int FireIntervalTicks;

        /// <summary>Mermi çıkış hızı (m/s).</summary>
        public float ProjectileSpeed;

        /// <summary>Mermi yerçekimi büyüklüğü (pozitif, m/s²).</summary>
        public float Gravity;

        /// <summary>Mermi ömrü (tick). 30 Hz tick'e bağlıdır.</summary>
        public int LifetimeTicks;

        /// <summary>Kalçadan ateşte saçılma koni yarı açısı (derece).</summary>
        public float HipSpreadDegrees;

        /// <summary>Nişan alırken saçılma yarı açısı (derece); GDD: 0.</summary>
        public float AimSpreadDegrees;

        /// <summary>Mermi başına taşınan su (isabette G3/G4'e bildirilir).</summary>
        public int WaterPerProjectile;

        /// <summary>Rakibe her isabetin götürdüğü can (G3, bkz. #23).</summary>
        public int DamagePerHit;

        /// <summary>Rakibe her isabetin eklediği ıslaklık (G3, bkz. #23).</summary>
        public int WetnessPerHit;

        /// <summary>Rakip taşa her isabetin götürdüğü can (G4, bkz. #25). Taşa ıslaklık uygulanmaz.</summary>
        public int StoneDamagePerHit;

        /// <summary>Karakter kökünden çıkış noktası, yaw'a göre yerel (x = sağ, y = yukarı, z = ileri). Sunucuda animasyon olmadığı için sabittir. Nişan almıyorken kullanılır.</summary>
        public Vector3 MuzzleOffset;

        /// <summary>Nişan alırken (MovementInput.Aim) kullanılan çıkış noktası; MuzzleOffset ile aynı uzayda. Sunucu ve client aynı Aim bayrağıyla seçer.</summary>
        public Vector3 AimMuzzleOffset;

        /// <summary>Nişan raycast'i isabet vermezse nişan noktasının kameradan uzaklığı (m).</summary>
        public float AimConvergenceDistance;

        /// <summary>Nişan raycast'inin üst sınırı (m).</summary>
        public float MaxAimDistance;

        public static WeaponSettings Default => new WeaponSettings
        {
            Capacity = 1200,
            WaterPerShot = 40,
            RefillPerTick = 14,
            FireIntervalTicks = 4,
            ProjectileSpeed = 30f,
            Gravity = 8f,
            LifetimeTicks = 36,
            HipSpreadDegrees = 2.5f,
            AimSpreadDegrees = 0f,
            WaterPerProjectile = 40,
            DamagePerHit = 2,
            WetnessPerHit = 4,
            StoneDamagePerHit = 2,
            MuzzleOffset = new Vector3(0.18f, 0.97f, 0.56f),
            AimMuzzleOffset = new Vector3(0.14f, 1.11f, 0.64f),
            AimConvergenceDistance = 50f,
            MaxAimDistance = 100f,
        };

        /// <summary>
        /// Geçersiz değerleri temizle: negatifler alt sınıra, NaN/Infinity varsayılana döner;
        /// FireIntervalTicks ve LifetimeTicks en az 1, WaterPerShot ve RefillPerTick en az 1, saçılma 0..45 derece.
        /// </summary>
        public static WeaponSettings Sanitize(in WeaponSettings s)
        {
            var d = Default;
            return new WeaponSettings
            {
                Capacity = Mathf.Clamp(s.Capacity, 0, 100000),
                WaterPerShot = Mathf.Clamp(s.WaterPerShot, 1, 100000),
                RefillPerTick = Mathf.Clamp(s.RefillPerTick, 1, 100000),
                FireIntervalTicks = Mathf.Clamp(s.FireIntervalTicks, 1, 600),
                ProjectileSpeed = Clamp(s.ProjectileSpeed, d.ProjectileSpeed, 0f, 1000f),
                Gravity = Clamp(s.Gravity, d.Gravity, 0f, 1000f),
                LifetimeTicks = Mathf.Clamp(s.LifetimeTicks, 1, 3600),
                HipSpreadDegrees = Clamp(s.HipSpreadDegrees, d.HipSpreadDegrees, 0f, 45f),
                AimSpreadDegrees = Clamp(s.AimSpreadDegrees, d.AimSpreadDegrees, 0f, 45f),
                WaterPerProjectile = Mathf.Clamp(s.WaterPerProjectile, 0, 100000),
                DamagePerHit = Mathf.Clamp(s.DamagePerHit, 0, 1000),
                WetnessPerHit = Mathf.Clamp(s.WetnessPerHit, 0, 1000),
                StoneDamagePerHit = Mathf.Clamp(s.StoneDamagePerHit, 0, 1000),
                MuzzleOffset = IsFinite(s.MuzzleOffset) ? s.MuzzleOffset : d.MuzzleOffset,
                AimMuzzleOffset = IsFinite(s.AimMuzzleOffset) ? s.AimMuzzleOffset : d.AimMuzzleOffset,
                AimConvergenceDistance = Clamp(s.AimConvergenceDistance, d.AimConvergenceDistance, 1f, 10000f),
                MaxAimDistance = Clamp(s.MaxAimDistance, d.MaxAimDistance, 1f, 10000f),
            };
        }

        /// <summary>Saniyedeki atış sayısını atış aralığına (tick) çevir; yuvarlar, en az 1. Geçersiz girdide 1.</summary>
        public static int FireIntervalTicksFor(float shotsPerSecond, int tickRate)
        {
            if (float.IsNaN(shotsPerSecond) || float.IsInfinity(shotsPerSecond) || shotsPerSecond <= 0f || tickRate <= 0)
                return 1;
            return Mathf.Max(1, Mathf.RoundToInt(tickRate / shotsPerSecond));
        }

        static float Clamp(float value, float fallback, float min, float max)
            => float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value, min, max);

        static bool IsFinite(Vector3 v)
            => !float.IsNaN(v.x) && !float.IsInfinity(v.x)
            && !float.IsNaN(v.y) && !float.IsInfinity(v.y)
            && !float.IsNaN(v.z) && !float.IsInfinity(v.z);
    }
}
