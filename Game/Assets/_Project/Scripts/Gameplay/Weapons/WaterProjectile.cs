using System;
using UnityEngine;

namespace WaterWar.Gameplay.Weapons
{
    /// <summary>Uçan su mermisi (saf veri). Sunucu hafif bir liste tutar, client'lar sadece görsel gösterir (bkz. #17).</summary>
    [Serializable]
    public struct WaterProjectile
    {
        /// <summary>Dünya uzayında konum (m).</summary>
        public Vector3 Position;

        /// <summary>Dünya uzayında hız (m/s).</summary>
        public Vector3 Velocity;

        /// <summary>Kalan ömür (tick). 0 olunca mermi ölür. Geçen yaş = LifetimeTicks - RemainingTicks (catch-up için yeterlidir; SpawnTick tutulmaz).</summary>
        public int RemainingTicks;

        /// <summary>Taşınan su; isabette bildirilir (ıslaklığa çevrilmesi G3, taş hasarı G4).</summary>
        public int Water;

        /// <summary>Ateş eden oyuncu. Ateş eden kendini vuramaz; filtreyi N2 yapar.</summary>
        public int OwnerId;

        /// <summary>Ateş edenin takımı; takım arkadaşının içinden geçmek için N2 kullanır (-1 = yok).</summary>
        public int TeamId;

        /// <summary>Atış sırası. Görsel tekrar anahtarı = OwnerId + ShotIndex.</summary>
        public uint ShotIndex;

        /// <summary>Mermi hâlâ uçuyor mu: ömrü bitmedi ve konum/hız sonlu.</summary>
        public bool IsAlive => RemainingTicks > 0 && IsFinite(Position) && IsFinite(Velocity);

        static bool IsFinite(Vector3 v)
            => !float.IsNaN(v.x) && !float.IsInfinity(v.x)
            && !float.IsNaN(v.y) && !float.IsInfinity(v.y)
            && !float.IsNaN(v.z) && !float.IsInfinity(v.z);
    }
}
