using System;
using UnityEngine;

namespace WaterWar.Gameplay.Weapons
{
    /// <summary>
    /// Kamera geometrisi: hem kamera düzeneği (client) hem sunucu aynı değerleri okur (bkz. #17).
    /// <c>default</c> hep sıfırdır: <see cref="Default"/> veya bir <see cref="CameraGeometryConfig"/> asset'i kullan.
    /// </summary>
    [Serializable]
    public struct CameraGeometrySettings
    {
        /// <summary>Kamera pivotunun oyuncu kökünden (ayak) yüksekliği (m).</summary>
        public float PivotHeight;

        /// <summary>Omuz ofseti (yaw'a göre yerel; x = sağ). Normal kamera.</summary>
        public Vector3 ShoulderOffset;

        /// <summary>Kameranın omuzun arkasındaki mesafesi (m). Normal kamera.</summary>
        public float Distance;

        /// <summary>Nişan alırken omuz ofseti.</summary>
        public Vector3 AimShoulderOffset;

        /// <summary>Nişan alırken kamera mesafesi (m).</summary>
        public float AimDistance;

        /// <summary>En düşük pitch (derece). Negatif = yukarı bakış sınırı.</summary>
        public float MinPitch;

        /// <summary>En yüksek pitch (derece). Pozitif = aşağı bakış sınırı.</summary>
        public float MaxPitch;

        /// <summary>
        /// Geçersiz değerleri temizle: sonlu olmayan alanlar <see cref="Default"/> değerine döner,
        /// Distance ve AimDistance en az 0 olur, Min &gt; Max ise pitch sınırları yer değiştirir (LookAngles gibi).
        /// </summary>
        public static CameraGeometrySettings Sanitize(in CameraGeometrySettings s)
        {
            var d = Default;
            var r = new CameraGeometrySettings
            {
                PivotHeight = Finite(s.PivotHeight, d.PivotHeight),
                ShoulderOffset = Finite(s.ShoulderOffset, d.ShoulderOffset),
                Distance = Mathf.Max(0f, Finite(s.Distance, d.Distance)),
                AimShoulderOffset = Finite(s.AimShoulderOffset, d.AimShoulderOffset),
                AimDistance = Mathf.Max(0f, Finite(s.AimDistance, d.AimDistance)),
                MinPitch = Finite(s.MinPitch, d.MinPitch),
                MaxPitch = Finite(s.MaxPitch, d.MaxPitch),
            };
            if (r.MinPitch > r.MaxPitch)
                (r.MinPitch, r.MaxPitch) = (r.MaxPitch, r.MinPitch);
            return r;
        }

        static float Finite(float v, float fallback) => float.IsNaN(v) || float.IsInfinity(v) ? fallback : v;

        static Vector3 Finite(Vector3 v, Vector3 fallback)
            => float.IsNaN(v.x) || float.IsInfinity(v.x) || float.IsNaN(v.y) || float.IsInfinity(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.z) ? fallback : v;

        public static CameraGeometrySettings Default => new CameraGeometrySettings
        {
            PivotHeight = 1.6f,
            ShoulderOffset = new Vector3(0.6f, 0f, 0f),
            Distance = 3.5f,
            AimShoulderOffset = new Vector3(0.7f, 0f, 0f),
            AimDistance = 1.6f,
            MinPitch = -40f,
            MaxPitch = 70f,
        };
    }
}
