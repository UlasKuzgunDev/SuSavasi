using UnityEngine;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Client
{
    /// <summary>Kamera ayarlarını Inspector'dan düzenlemek için asset.</summary>
    [CreateAssetMenu(menuName = "WaterWar/Camera Config")]
    public class CameraConfig : ScriptableObject
    {
        public CameraSettings Settings = CameraSettings.Default;

        [Tooltip("Kamera geometrisi (pivot, omuz, mesafe, pitch sınırı). Sunucu da aynı asset'i okur. Boşsa CameraGeometrySettings.Default kullanılır.")]
        public CameraGeometryConfig Geometry;

        /// <summary>Geometri asset'i atanmamışsa varsayılan değerleri ver.</summary>
        public CameraGeometrySettings GeometrySettings => CameraGeometrySettings.Sanitize(Geometry != null ? Geometry.Settings : CameraGeometrySettings.Default);

        void OnValidate()
        {
            var s = Settings;
            s.LookSensitivity = Mathf.Max(0f, s.LookSensitivity);
            s.AimSensitivityMultiplier = Mathf.Max(0f, s.AimSensitivityMultiplier);
            Settings = s;
        }
    }
}
