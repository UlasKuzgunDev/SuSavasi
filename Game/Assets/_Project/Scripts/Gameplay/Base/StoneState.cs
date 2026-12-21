using System;

namespace WaterWar.Gameplay.Base
{
    /// <summary>
    /// Taşın durumu (saf struct; reconcile'a girer). Can tam sayıdır (1 puan = 1 can).
    /// DİKKAT: <c>default</c> = 0 can = kırık. Başlangıçta <see cref="StoneDepotMath.SpawnStone"/> kullan.
    /// </summary>
    [Serializable]
    public struct StoneState
    {
        /// <summary>Taşın canı. 0 veya altı = kırık (kalıcı).</summary>
        public int Health;
    }
}
