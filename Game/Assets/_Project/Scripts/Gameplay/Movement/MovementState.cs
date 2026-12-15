using System;
using UnityEngine;

namespace WaterWar.Gameplay.Movement
{
    /// <summary>Tick'ler arası taşınan hareket durumunu tut.</summary>
    [Serializable]
    public struct MovementState
    {
        /// <summary>Dünya uzayında hız (m/s).</summary>
        public Vector3 Velocity;

        /// <summary>Karakterin baktığı yatay açı (derece).</summary>
        public float Yaw;

        /// <summary>CharacterController.Move sonrası çağıran tarafından yazılır; Step bunu hesaplamaz.</summary>
        public bool IsGrounded;
    }
}
