using System;

namespace WaterWar.Gameplay.Movement
{
    /// <summary>
    /// Hareket ayarları. Bütün sayıları buradan oku; kodda sabit sayı kullanma.
    /// <c>default(MovementSettings)</c> ve <c>new MovementSettings()</c> hep sıfırdır:
    /// <see cref="Default"/> veya bir <see cref="MovementConfig"/> asset'i kullan.
    /// </summary>
    [Serializable]
    public struct MovementSettings
    {
        /// <summary>Yürüme hızı (m/s).</summary>
        public float WalkSpeed;

        /// <summary>Koşma hızı (m/s).</summary>
        public float SprintSpeed;

        /// <summary>Nişan alırken yürüme hızı çarpanı (0..1).</summary>
        public float AimSpeedMultiplier;

        /// <summary>Zıplama yüksekliği (metre). Zıplama hızı bundan ve Gravity'den türetilir.</summary>
        public float JumpHeight;

        /// <summary>Yerçekimi büyüklüğü (pozitif, m/s²).</summary>
        public float Gravity;

        /// <summary>Hedef hıza ulaşma ivmesi (m/s²). InstantAcceleration true ise yok sayılır.</summary>
        public float Acceleration;

        /// <summary>True ise hız anında hedef değere çıkar.</summary>
        public bool InstantAcceleration;

        /// <summary>Yerdeyken korunan aşağı yönlü hız büyüklüğü (pozitif, m/s); CharacterController'ın yerde kalmasını sağlar.</summary>
        public float GroundedStickVelocity;

        /// <summary>Havada ivme ve yön değiştirme oranı (0..1).</summary>
        public float AirControl;

        public static MovementSettings Default => new MovementSettings
        {
            WalkSpeed = 4.5f,
            SprintSpeed = 7f,
            AimSpeedMultiplier = 0.6f,
            JumpHeight = 1.2f,
            Gravity = 20f,
            Acceleration = 50f,
            InstantAcceleration = true,
            GroundedStickVelocity = 2f,
            AirControl = 1f,
        };
    }
}
