using System;
using UnityEngine;

namespace WaterWar.Gameplay.Movement
{
    /// <summary>Bir tick için oyuncu girdisini taşı. Sunucuda client'tan geldiği için güvenme.</summary>
    [Serializable]
    public struct MovementInput
    {
        /// <summary>x = sağa yan yürüme, y = ileri. Kamera yönüne göre; uzunluk en fazla 1 beklenir.</summary>
        public Vector2 Move;

        /// <summary>Bu tick'te zıplama tuşuna basıldı (kenar, basılı tutma değil). Tuşu tutmak tekrar zıplatmaz; tick'ler arası basışları PlayerInputReader biriktirir (bkz. #15).</summary>
        public bool Jump;
        public bool Sprint;
        public bool Aim;

        /// <summary>Kameranın yatay açısı (derece). NaN/Infinity = yön yok; Step bu durumda state.Yaw'ı korur.</summary>
        public float Yaw;
    }
}
