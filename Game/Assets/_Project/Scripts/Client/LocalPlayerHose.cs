using UnityEngine;
using WaterWar.Client.Effects;

namespace WaterWar.Client
{
    /// <summary>
    /// SADECE GÖRSEL: yerel oyuncunun modeline su hortumunu bağlar (karar #22). Sunucu bilmez; Client asmdef'i
    /// sunucu derlemesinde yoktur. Hortum Animator'ın bulunduğu model kökünün çocuğu olur.
    /// </summary>
    [DisallowMultipleComponent]
    public class LocalPlayerHose : MonoBehaviour
    {
        [Tooltip("FX_WaterHose prefab'ındaki WaterHose bileşeni.")]
        [SerializeField] WaterHose hosePrefab;

        public WaterHose HosePrefab => hosePrefab;
        public WaterHose Hose { get; private set; }

        void Start()
        {
            var animator = GetComponentInChildren<Animator>(true);
            if (hosePrefab == null || animator == null)
            {
                Debug.LogWarning("LocalPlayerHose: hortum prefab'ı veya model bulunamadı; hortum bağlanmadı.", this);
                return;
            }

            Hose = WaterHose.Attach(hosePrefab, animator.transform);
        }
    }
}
