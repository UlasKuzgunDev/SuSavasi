using System;
using UnityEngine;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Gameplay.Health
{
    /// <summary>
    /// Can, ıslaklık ve hastalık ayarları (bkz. karar #23). Bütün sayıları buradan oku.
    /// <c>default(HealthSettings)</c> geçersizdir (Stages null): <see cref="Default"/> veya bir <see cref="HealthConfig"/> kullan.
    /// Hız alanları "saniyede tam sayı"dır; tick'e <see cref="TickRate"/> (30 Hz) ile çevrilir.
    /// </summary>
    [Serializable]
    public struct HealthSettings
    {
        /// <summary>Varsayılan tick hızı; silah koduyla aynı sabit.</summary>
        public const int TickRate = WeaponSettings.AssumedTickRate;

        public const int MaxStageCount = 8;

        /// <summary>En yüksek can (başlangıç canı).</summary>
        public int MaxHealth;

        /// <summary>En yüksek ıslaklık.</summary>
        public int MaxWetness;

        /// <summary>Kuruma hızı: boşalmaya başlayınca saniyede düşen ıslaklık.</summary>
        public int DrainPerSecond;

        /// <summary>Son isabetten sonra can dolmaya başlama süresi (sn). Sadece ilk evrede (sağlıklı) çalışır.</summary>
        public int RegenDelaySeconds;

        /// <summary>Can dolma hızı (saniyede).</summary>
        public int RegenPerSecond;

        /// <summary>Evreler, MinWetness artan sırada; ilki sağlıklı evredir (can dolar, hastalık yok).</summary>
        public SicknessStage[] Stages;

        public static HealthSettings Default => new HealthSettings
        {
            MaxHealth = 100,
            MaxWetness = 100,
            DrainPerSecond = 15,
            RegenDelaySeconds = 4,
            RegenPerSecond = 5,
            Stages = new[]
            {
                new SicknessStage { Name = "Sağlıklı", MinWetness = 0, DamagePerSecond = 0, HealthFloor = 0, DryDelaySeconds = 3 },
                new SicknessStage { Name = "Nezle", MinWetness = 30, DamagePerSecond = 1, HealthFloor = 50, DryDelaySeconds = 5 },
                new SicknessStage { Name = "Grip", MinWetness = 60, DamagePerSecond = 3, HealthFloor = 30, DryDelaySeconds = 7 },
                new SicknessStage { Name = "Zatürre", MinWetness = 85, DamagePerSecond = 6, HealthFloor = 10, DryDelaySeconds = 10 },
            },
        };

        /// <summary>
        /// Geçersiz değerleri temizle: negatifler alt sınıra, NaN/Infinity varsayılana döner; boş/null evre listesi varsayılan listeye döner;
        /// ilk evrenin MinWetness'i 0 olur, sonrakiler kesin artan ve MaxWetness'i aşmayan sırada tutulur; en fazla 8 evre.
        /// </summary>
        public static HealthSettings Sanitize(in HealthSettings s)
        {
            var d = Default;
            int maxHealth = Mathf.Clamp(s.MaxHealth, 1, 10000);
            int maxWetness = Mathf.Clamp(s.MaxWetness, 1, 10000);

            var source = s.Stages != null && s.Stages.Length > 0 ? s.Stages : d.Stages;
            int count = Mathf.Min(source.Length, MaxStageCount);
            var stages = new SicknessStage[count];
            int previousMin = -1;
            for (int i = 0; i < count; i++)
            {
                var st = source[i];
                // Evreler MaxWetness'e sığmıyorsa listeyi kısalt.
                if (i > 0 && previousMin + 1 > maxWetness)
                {
                    System.Array.Resize(ref stages, i);
                    break;
                }
                int min = i == 0 ? 0 : Mathf.Clamp(st.MinWetness, previousMin + 1, maxWetness);
                stages[i] = new SicknessStage
                {
                    Name = st.Name ?? string.Empty,
                    MinWetness = min,
                    DamagePerSecond = Mathf.Clamp(st.DamagePerSecond, 0, 10000),
                    HealthFloor = Mathf.Clamp(st.HealthFloor, 0, maxHealth),
                    DryDelaySeconds = Mathf.Clamp(st.DryDelaySeconds, 0, 600),
                };
                previousMin = min;
            }

            return new HealthSettings
            {
                MaxHealth = maxHealth,
                MaxWetness = maxWetness,
                DrainPerSecond = Mathf.Clamp(s.DrainPerSecond, 0, 10000),
                RegenDelaySeconds = Mathf.Clamp(s.RegenDelaySeconds, 0, 600),
                RegenPerSecond = Mathf.Clamp(s.RegenPerSecond, 0, 10000),
                Stages = stages,
            };
        }

        /// <summary>Ayar zaten temiz mi (Sanitize değiştirmez)? Allocation yapmaz; Sanitize ile aynı sınırları uygular. Null Name geçerli sayılır (mantık Name kullanmaz).</summary>
        public static bool IsValid(in HealthSettings s)
        {
            if (s.Stages == null || s.Stages.Length == 0 || s.Stages.Length > MaxStageCount)
                return false;
            if (s.MaxHealth < 1 || s.MaxHealth > 10000 || s.MaxWetness < 1 || s.MaxWetness > 10000)
                return false;
            if (s.DrainPerSecond < 0 || s.DrainPerSecond > 10000 || s.RegenPerSecond < 0 || s.RegenPerSecond > 10000
                || s.RegenDelaySeconds < 0 || s.RegenDelaySeconds > 600)
                return false;
            int previous = -1;
            for (int i = 0; i < s.Stages.Length; i++)
            {
                var st = s.Stages[i];
                if (st.DamagePerSecond < 0 || st.DamagePerSecond > 10000
                    || st.HealthFloor < 0 || st.HealthFloor > s.MaxHealth
                    || st.DryDelaySeconds < 0 || st.DryDelaySeconds > 600
                    || st.MinWetness > s.MaxWetness)
                    return false;
                if (i == 0 ? st.MinWetness != 0 : st.MinWetness <= previous)
                    return false;
                previous = st.MinWetness;
            }
            return true;
        }

        /// <summary>Geçerliyse aynen, değilse temizlenmiş kopya döndür.</summary>
        public static HealthSettings Prepare(in HealthSettings s) => IsValid(s) ? s : Sanitize(s);

        /// <summary>Tam saniyeyi tick'e çevir (kesin, yuvarlama yok).</summary>
        public static int SecondsToTicks(int seconds) => Mathf.Max(0, seconds) * TickRate;
    }
}
