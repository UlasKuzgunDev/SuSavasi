using System;

namespace WaterWar.Gameplay.Health
{
    /// <summary>
    /// Can ve ıslaklık durumu (saf struct; reconcile'a girer).
    /// Değerler SABİT NOKTA tam sayıdır: 1 puan = <see cref="HealthSettings.TickRate"/> (30) birim.
    /// Böylece "saniyede N puan" tam olarak tick başına N birim eder, float kayması olmaz.
    /// DİKKAT: <c>default</c> = 0 can = ölü. Doğuşta <see cref="HealthMath.Spawn"/> kullan.
    /// </summary>
    [Serializable]
    public struct HealthState
    {
        /// <summary>Can, sabit nokta birim. 0 veya altı = ölü.</summary>
        public int HealthUnits;

        /// <summary>Islaklık, sabit nokta birim.</summary>
        public int WetnessUnits;

        /// <summary>Son isabetten beri geçen tick (üst sınırlı).</summary>
        public int TicksSinceHit;
    }
}
