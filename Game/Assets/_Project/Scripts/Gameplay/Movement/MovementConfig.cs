using UnityEngine;

namespace WaterWar.Gameplay.Movement
{
    /// <summary>Hareket ayarlarını Inspector'dan düzenlemek için asset.</summary>
    [CreateAssetMenu(menuName = "WaterWar/Movement Config")]
    public class MovementConfig : ScriptableObject
    {
        public MovementSettings Settings = MovementSettings.Default;
    }
}
