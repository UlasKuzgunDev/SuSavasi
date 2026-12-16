using System;

namespace WaterWar.Gameplay.Weapons
{
    /// <summary>
    /// Bir tick için silah girdisi. Sunucuda client'tan geldiği için güvenme.
    /// Nişan (Aim) ve yatay açı (Yaw) burada yoktur; <c>MovementInput</c>'tan okunur (tek kaynak, bkz. #18).
    /// </summary>
    [Serializable]
    public struct WeaponInput
    {
        /// <summary>Ateş tuşu basılı (tutma). Tick'ler arasında biten kısa tık <c>PlayerInputReader</c>'da latch'lenir ve bir tick'te true olur.</summary>
        public bool Fire;

        /// <summary>Kameranın dikey açısı (derece, işaretli; negatif = yukarı bakış). NaN/Infinity = geçersiz; bu durumda atış yapılmaz.</summary>
        public float Pitch;
    }
}
