using System;

namespace WaterWar.Gameplay.Base
{
    /// <summary>
    /// Deponun durumu (saf struct; reconcile'a girer).
    /// DİKKAT: <c>default</c> = boş depo. Maç başında depo doludur; <see cref="StoneDepotMath.SpawnDepot"/> kullan.
    /// </summary>
    [Serializable]
    public struct DepotState
    {
        /// <summary>Depodaki su (tam sayı birim, 0..DepotCapacity). Silahın Capacity'siyle aynı birim.</summary>
        public int Water;

        /// <summary>
        /// Üretim artığı: saniyelik üretim tick hızına tam bölünmediğinde kalan kısım (0..TickRate-1, "birim x tick" cinsinden).
        /// Böylece saniyede tam ProductionPerSecond birim eklenir, kayma olmaz.
        /// </summary>
        public int ProductionCarry;
    }
}
