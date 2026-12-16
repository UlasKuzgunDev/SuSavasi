using UnityEngine;

namespace WaterWar.Gameplay.Weapons
{
    /// <summary>
    /// Silah ayarlarını Inspector'dan düzenlemek için asset. Ağdan okunmaz.
    /// NOT: FireIntervalTicks ve LifetimeTicks 30 Hz ağ tick'ini varsayar.
    /// </summary>
    [CreateAssetMenu(menuName = "WaterWar/Weapon Config")]
    public class WeaponConfig : ScriptableObject
    {
        public WeaponSettings Settings = WeaponSettings.Default;

        void OnValidate()
        {
            Settings = WeaponSettings.Sanitize(Settings);
        }
    }
}
