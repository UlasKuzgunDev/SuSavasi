using UnityEngine;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Gameplay.Health
{
    /// <summary>
    /// Can/ıslaklık/hastalık hesabı. Saf ve deterministiktir; Time, Random ve global durum kullanmaz, tam sayı matematiği kullanır.
    /// Sunucu otoriterdir (#23); client aynı fonksiyonları tahmin/gösterim için çağırabilir.
    /// </summary>
    public static class HealthMath
    {
        const int Scale = HealthSettings.TickRate;
        const int MaxTicksSinceHit = 1_000_000;

        /// <summary>Tam canlı, kuru yeni durum.</summary>
        public static HealthState Spawn(in HealthSettings settings)
        {
            var s = HealthSettings.Prepare(settings);
            return new HealthState { HealthUnits = s.MaxHealth * Scale, WetnessUnits = 0, TicksSinceHit = MaxTicksSinceHit };
        }

        public static bool IsDead(in HealthState state) => state.HealthUnits <= 0;

        /// <summary>
        /// Rakip isabeti. Takım kimlikleri eşitse (ve ikisi de >= 0 ise) hiçbir şey yapmaz. Ölüye isabet etmez.
        /// Aksi halde can -= damage, ıslaklık += wetness, TicksSinceHit = 0. Sonuçlar 0..max aralığına sıkıştırılır.
        /// Ateş edenin kendini vurması mermi filtresinde (N2) engellenir; burada takım kontrolü yeterlidir.
        /// </summary>
        // Sunucu takım kimliklerini kendi kayıtlarından alır; client'tan gelen değere asla güvenme.
        public static HealthState ApplyHit(HealthState state, int damage, int wetness, int attackerTeamId, int victimTeamId, in HealthSettings settings)
        {
            if (attackerTeamId >= 0 && attackerTeamId == victimTeamId)
                return state;
            return ApplyHit(state, damage, wetness, settings);
        }

        /// <summary>Silah ayarındaki hasar ve ıslaklıkla takım kontrollü isabet.</summary>
        public static HealthState ApplyHit(HealthState state, in WeaponSettings weapon, int attackerTeamId, int victimTeamId, in HealthSettings settings)
            => ApplyHit(state, weapon.DamagePerHit, weapon.WetnessPerHit, attackerTeamId, victimTeamId, settings);

        /// <summary>Takım kontrolü yapmadan isabet uygula. Sadece test ve takım kontrollü overload'lar içindir.</summary>
        internal static HealthState ApplyHit(HealthState state, int damage, int wetness, in HealthSettings settings)
        {
            var s = HealthSettings.Prepare(settings);
            state = Clamp(state, s);
            if (state.HealthUnits <= 0)
                return state;

            state.HealthUnits = Mathf.Max(0, state.HealthUnits - Mathf.Clamp(damage, 0, 100000) * Scale);
            state.WetnessUnits = Mathf.Min(s.MaxWetness * Scale, state.WetnessUnits + Mathf.Clamp(wetness, 0, 100000) * Scale);
            state.TicksSinceHit = 0;
            return state;
        }

        /// <summary>
        /// Bir tick'lik adım; tick başına bir kez çağır. Ölü durum aynen döner. Sıra: TicksSinceHit++; sonra
        /// 1) hastalık: mevcut evre canı en fazla evrenin alt sınırına kadar düşürür (zaten altındaysa dokunmaz, asla iyileştirmez);
        /// 2) kuruma: TicksSinceHit mevcut evrenin DryDelaySeconds'ını aştıysa ıslaklık tick başına DrainPerSecond birim azalır;
        /// 3) can dolma: kurumadan sonraki evre ilk evreyse ve TicksSinceHit >= RegenDelaySeconds ise can RegenPerSecond birim artar.
        /// Evre her tick ıslaklıktan yeniden hesaplanır; kurudukça hafifler. Ayarlar Prepare ile sınırlı olduğundan toplamlar taşmaz.
        /// </summary>
        public static HealthState Tick(HealthState state, in HealthSettings settings)
        {
            var s = HealthSettings.Prepare(settings);
            state = Clamp(state, s);
            if (state.HealthUnits <= 0)
                return state;
            if (state.TicksSinceHit < MaxTicksSinceHit)
                state.TicksSinceHit++;

            int stageIndex = StageIndexFor(state.WetnessUnits, s);
            var stage = s.Stages[stageIndex];

            int floorUnits = stage.HealthFloor * Scale;
            if (stage.DamagePerSecond > 0 && state.HealthUnits > floorUnits)
                state.HealthUnits = Mathf.Max(floorUnits, state.HealthUnits - stage.DamagePerSecond);

            if (state.WetnessUnits > 0 && state.TicksSinceHit >= HealthSettings.SecondsToTicks(stage.DryDelaySeconds))
                state.WetnessUnits = Mathf.Max(0, state.WetnessUnits - s.DrainPerSecond);

            if (StageIndexFor(state.WetnessUnits, s) == 0
                && state.TicksSinceHit >= HealthSettings.SecondsToTicks(s.RegenDelaySeconds))
                state.HealthUnits = Mathf.Min(s.MaxHealth * Scale, state.HealthUnits + s.RegenPerSecond);

            return state;
        }

        /// <summary>Mevcut evrenin indeksi (0 = sağlıklı).</summary>
        public static int StageIndex(in HealthState state, in HealthSettings settings)
        {
            var s = HealthSettings.Prepare(settings);
            return StageIndexFor(Mathf.Clamp(state.WetnessUnits, 0, s.MaxWetness * Scale), s);
        }

        /// <summary>Mevcut evrenin gösterim adı.</summary>
        public static string StageName(in HealthState state, in HealthSettings settings)
        {
            var s = HealthSettings.Prepare(settings);
            return s.Stages[StageIndexFor(Mathf.Clamp(state.WetnessUnits, 0, s.MaxWetness * Scale), s)].Name;
        }

        /// <summary>Hasta mı (ilk evre dışında bir evrede)? HUD SetSick için.</summary>
        public static bool IsSick(in HealthState state, in HealthSettings settings) => StageIndex(state, settings) > 0;

        /// <summary>Can puanı, yukarı yuvarlı (canlıyken en az 1). HUD SetHealth için.</summary>
        public static int Health(in HealthState state)
            => state.HealthUnits <= 0 ? 0 : (state.HealthUnits + Scale - 1) / Scale;

        /// <summary>Can, kesirli puan (0..MaxHealth).</summary>
        public static float HealthExact(in HealthState state) => Mathf.Max(0, state.HealthUnits) / (float)Scale;

        /// <summary>Islaklık, kesirli puan.</summary>
        public static float WetnessExact(in HealthState state) => Mathf.Max(0, state.WetnessUnits) / (float)Scale;

        /// <summary>Islaklık 0..1. HUD SetWetness için.</summary>
        public static float WetnessNormalized(in HealthState state, in HealthSettings settings)
        {
            var s = HealthSettings.Prepare(settings);
            return Mathf.Clamp01(state.WetnessUnits / (float)(s.MaxWetness * Scale));
        }

        /// <summary>İlk hastalık evresinin başladığı ıslaklık, 0..1. HUD SetSickThreshold için (tek evre varsa 1).</summary>
        public static float SickThresholdNormalized(in HealthSettings settings)
        {
            var s = HealthSettings.Prepare(settings);
            return s.Stages.Length > 1 ? s.Stages[1].MinWetness / (float)s.MaxWetness : 1f;
        }

        static int StageIndexFor(int wetnessUnits, in HealthSettings s)
        {
            int index = 0;
            for (int i = 1; i < s.Stages.Length; i++)
                if (wetnessUnits >= s.Stages[i].MinWetness * Scale)
                    index = i;
            return index;
        }

        static HealthState Clamp(HealthState state, in HealthSettings s)
        {
            state.HealthUnits = Mathf.Clamp(state.HealthUnits, 0, s.MaxHealth * Scale);
            state.WetnessUnits = Mathf.Clamp(state.WetnessUnits, 0, s.MaxWetness * Scale);
            state.TicksSinceHit = Mathf.Clamp(state.TicksSinceHit, 0, MaxTicksSinceHit);
            return state;
        }
    }
}
