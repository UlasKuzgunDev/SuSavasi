using System;
using UnityEngine;

namespace WaterWar.Client
{
    /// <summary>
    /// Kamera ayarları. Bütün sayıları buradan oku; kodda sabit sayı kullanma.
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

        /// <summary>En düşük pitch (derece). Negatif = yukarı bakış sınırı.</summary>
        public float MinPitch;

        /// <summary>En yüksek pitch (derece). Pozitif = aşağı bakış sınırı.</summary>
        public float MaxPitch;

        /// <summary>Omuz ofseti (hedef yerel uzayı; x = sağ). Normal kamera.</summary>
        public Vector3 ShoulderOffset;

        /// <summary>Kamera pivotunun oyuncu kökünden (ayak) yüksekliği (m).</summary>
        public float PivotHeight;

        /// <summary>Kameranın omuzun arkasındaki mesafesi (m). Normal kamera.</summary>
        public float Distance;

        /// <summary>Dikey görüş açısı (derece). Normal kamera.</summary>
        public float Fov;

        /// <summary>Nişan alırken kamera mesafesi (m).</summary>
        public float AimDistance;

        /// <summary>Nişan alırken omuz ofseti.</summary>
        public Vector3 AimShoulderOffset;

        /// <summary>Nişan alırken görüş açısı (derece).</summary>
        public float AimFov;

        /// <summary>Normal ile nişan kamerası arasındaki geçiş süresi (sn).</summary>
        public float AimBlendTime;

        public static CameraSettings Default => new CameraSettings
        {
            LookSensitivity = 0.1f,
            AimSensitivityMultiplier = 0.6f,
            MinPitch = -40f,
            MaxPitch = 70f,
            ShoulderOffset = new Vector3(0.6f, 0f, 0f),
            PivotHeight = 1.6f,
            Distance = 3.5f,
            Fov = 60f,
            AimDistance = 1.6f,
            AimShoulderOffset = new Vector3(0.7f, 0f, 0f),
            AimFov = 45f,
            AimBlendTime = 0.15f,
        };
    }
}
