using UnityEngine;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Client
{
    /// <summary>
    /// Fare girdisinden kamera açıları (saf hesap). Pitch Unity'nin euler X değeridir: negatif = yukarı bakış.
    /// </summary>
    public struct LookAngles
    {
        /// <summary>Yatay açı, [0, 360).</summary>
        public float Yaw;

        /// <summary>Dikey açı, [MinPitch, MaxPitch].</summary>
        public float Pitch;

        public LookAngles(float yaw, float pitch)
        {
            Yaw = yaw;
            Pitch = pitch;
        }

        /// <summary>
        /// Fare deltasını uygula; pitch sınırı geometry'den okunur (delta.y &gt; 0 yukarı bakar). Nişanda hassasiyet AimSensitivityMultiplier ile çarpılır.
        /// Sonlu olmayan delta yok sayılır; negatif hassasiyet 0 sayılır; Min &gt; Max (geometry) ise yer değiştirir.
        /// </summary>
        public static LookAngles Apply(LookAngles current, Vector2 delta, in CameraSettings settings, in CameraGeometrySettings geometry, bool aiming)
        {
            if (!IsFinite(delta.x) || !IsFinite(delta.y))
                return current;

            float multiplier = aiming ? Mathf.Max(0f, settings.AimSensitivityMultiplier) : 1f;
            float sensitivity = Mathf.Max(0f, settings.LookSensitivity) * multiplier;
            float minPitch = Mathf.Min(geometry.MinPitch, geometry.MaxPitch);
            float maxPitch = Mathf.Max(geometry.MinPitch, geometry.MaxPitch);

            float yaw = Wrap360(current.Yaw + delta.x * sensitivity);
            float pitch = Mathf.Clamp(current.Pitch - delta.y * sensitivity, minPitch, maxPitch);
            return new LookAngles(yaw, pitch);
        }

        static float Wrap360(float angle)
        {
            float wrapped = Mathf.Repeat(angle, 360f);
            // Çok küçük negatif girdide float yuvarlaması tam 360 verebilir.
            return wrapped >= 360f ? 0f : wrapped;
        }

        static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
