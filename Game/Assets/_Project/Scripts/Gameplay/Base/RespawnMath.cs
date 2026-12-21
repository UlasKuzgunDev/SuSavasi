using UnityEngine;

namespace WaterWar.Gameplay.Base
{
    /// <summary>
    /// Yeniden doğma kuralları (GDD "Maç yapısı", #25). Saf ve deterministiktir.
    /// Doğan oyuncunun durumu için <c>HealthMath.Spawn</c> kullan (can tam, ıslaklık 0); tüpteki su (WeaponState) değiştirilmez.
    /// </summary>
    public static class RespawnMath
    {
        /// <summary>
        /// Bekleme süresi (tick): RespawnBaseSeconds + her tam RespawnStepIntervalSeconds için RespawnStepSeconds, en fazla RespawnMaxSeconds.
        /// Girdi maçın başından geçen tick sayısıdır; negatif girdi 0 sayılır. RespawnMaxSeconds RespawnBaseSeconds'tan küçükse sonuç RespawnMaxSeconds olur.
        /// </summary>
        public static int WaitTicks(int matchElapsedTicks, in StoneDepotSettings settings)
        {
            var s = StoneDepotSettings.Prepare(settings);
            long elapsed = Mathf.Max(0, matchElapsedTicks);
            long intervalTicks = (long)s.RespawnStepIntervalSeconds * StoneDepotSettings.TickRate;
            long seconds = s.RespawnBaseSeconds + (elapsed / intervalTicks) * s.RespawnStepSeconds;
            seconds = System.Math.Min(seconds, s.RespawnMaxSeconds);
            return (int)(seconds * StoneDepotSettings.TickRate);
        }

        /// <summary>Takımın taşı kırıksa oyuncu yeniden doğamaz.</summary>
        public static bool CanRespawn(bool stoneBroken) => !stoneBroken;

        public static bool CanRespawn(in StoneState stone) => CanRespawn(StoneDepotMath.IsBroken(stone));
    }
}
