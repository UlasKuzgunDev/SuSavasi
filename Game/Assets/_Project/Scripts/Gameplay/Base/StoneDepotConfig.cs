using UnityEngine;

namespace WaterWar.Gameplay.Base
{
    /// <summary>Taş/depo/yeniden doğma ayarlarını Inspector'dan düzenlemek için asset. Ağdan okunmaz.</summary>
    [CreateAssetMenu(menuName = "WaterWar/Stone Depot Config")]
    public class StoneDepotConfig : ScriptableObject
    {
        public StoneDepotSettings Settings = StoneDepotSettings.Default;

        void OnValidate()
        {
            Settings = StoneDepotSettings.Sanitize(Settings);
        }
    }
}
