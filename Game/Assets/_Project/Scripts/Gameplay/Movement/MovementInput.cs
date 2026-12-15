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

        /// <summary>Bu tick'te zıplama tuşuna basıldı (kenar, basılı tutma değil). Tuşu tutmak tekrar zıplatmaz; netcode tick'ler arası basışları biriktirir.</summary>
        public bool Jump;
        public bool Sprint;
        public bool Aim;

        /// <summary>Kameranın yatay açısı (derece).</summary>
        public float Yaw;
    }
}
