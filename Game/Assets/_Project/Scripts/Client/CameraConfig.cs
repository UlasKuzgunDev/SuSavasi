using UnityEngine;

namespace WaterWar.Client
{
    /// <summary>Kamera ayarlarını Inspector'dan düzenlemek için asset.</summary>
    [CreateAssetMenu(menuName = "WaterWar/Camera Config")]
    public class CameraConfig : ScriptableObject
    {
        public CameraSettings Settings = CameraSettings.Default;

        void OnValidate()
        {
            var s = Settings;
            s.LookSensitivity = Mathf.Max(0f, s.LookSensitivity);
            s.AimSensitivityMultiplier = Mathf.Max(0f, s.AimSensitivityMultiplier);
            if (s.MinPitch > s.MaxPitch)
                s.MinPitch = s.MaxPitch;
            Settings = s;
        }
    }
}
