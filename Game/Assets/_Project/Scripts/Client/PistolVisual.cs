using UnityEngine;

namespace WaterWar.Client
{
    /// <summary>
    /// SADECE GÖRSEL: tabanca <c>WeaponSocket</c> kemiğinin çocuğudur (yerel konum/dönüş sıfır); duruşu animasyon belirler.
    /// Mermi buradan değil <c>MuzzleOffset</c>'ten çıkar; bu bileşen sadece görsel namlu ucunu sunar (HUD karşılaştırması).
    /// <para>
    /// Namluyu kameraya hizalamak kaldırıldı: tabanca el kemiğine bağlı olduğu için elden bağımsız döndürmek
    /// kabzayı elden koparır ve Aim animasyonuyla çakışır.
    /// </para>
    /// </summary>
    public class PistolVisual : MonoBehaviour
    {
        [Tooltip("Namlu ucundaki 'Muzzle' objesi; boşsa isimle aranır.")]
        [SerializeField] Transform muzzle;

        bool warned;

        /// <summary>Namlu ucunun dünya konumu (görsel).</summary>
        public Vector3 MuzzleWorld => muzzle != null ? muzzle.position : transform.position;

        void Awake()
        {
            if (muzzle != null)
                return;

            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == "Muzzle")
                {
                    muzzle = t;
                    return;
                }

            if (!warned)
            {
                warned = true;
                Debug.LogWarning("PistolVisual: Muzzle çocuğu bulunamadı; HUD karşılaştırması tabanca köküne göre yapılır.", this);
            }
        }
    }
}
