using System;
using UnityEngine;

namespace WaterWar.Client
{
    /// <summary>
    /// Kamera ayarları. Bütün sayıları buradan oku; kodda sabit sayı kullanma.
    /// Kamera geometrisi (pivot, omuz, mesafe, pitch sınırı) burada değil, Gameplay'deki
    /// <see cref="WaterWar.Gameplay.Weapons.CameraGeometrySettings"/> içindedir (sunucu da okur, bkz. #17).
    /// <c>default(CameraSettings)</c> ve <c>new CameraSettings()</c> hep sıfırdır:
    /// <see cref="Default"/> veya bir <see cref="CameraConfig"/> asset'i kullan.
    /// </summary>
    [Serializable]
    public struct CameraSettings
    {
        /// <summary>Fare hassasiyeti (fare delta birimi başına derece).</summary>
        public float LookSensitivity;

        /// <summary>Nişan alırken hassasiyet çarpanı.</summary>
        public float AimSensitivityMultiplier;

        /// <summary>Dikey görüş açısı (derece). Normal kamera.</summary>
        public float Fov;

        /// <summary>Nişan alırken görüş açısı (derece).</summary>
        public float AimFov;

        /// <summary>Normal ile nişan kamerası arasındaki geçiş süresi (sn).</summary>
        public float AimBlendTime;

        public static CameraSettings Default => new CameraSettings
        {
            LookSensitivity = 0.1f,
            AimSensitivityMultiplier = 0.6f,
            Fov = 60f,
            AimFov = 45f,
            AimBlendTime = 0.15f,
        };
    }
}
