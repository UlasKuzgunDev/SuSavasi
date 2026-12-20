using UnityEngine;

namespace WaterWar.Gameplay.Health
{
    /// <summary>Can/ıslaklık/hastalık ayarlarını Inspector'dan düzenlemek için asset. Ağdan okunmaz.</summary>
    [CreateAssetMenu(menuName = "WaterWar/Health Config")]
    public class HealthConfig : ScriptableObject
    {
        public HealthSettings Settings = HealthSettings.Default;

        void OnValidate()
        {
            Settings = HealthSettings.Sanitize(Settings);
        }
    }
}
