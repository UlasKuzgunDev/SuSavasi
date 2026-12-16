using UnityEngine;

namespace WaterWar.Gameplay.Weapons
{
    /// <summary>Kamera geometrisini Inspector'dan düzenlemek için asset. Hem <c>CameraConfig</c> hem netcode prefab'ı aynı asset'i gösterir; ağdan okunmaz.</summary>
    [CreateAssetMenu(menuName = "WaterWar/Camera Geometry Config")]
    public class CameraGeometryConfig : ScriptableObject
    {
        public CameraGeometrySettings Settings = CameraGeometrySettings.Default;

        void OnValidate()
        {
            Settings = CameraGeometrySettings.Sanitize(Settings);
        }
    }
}
