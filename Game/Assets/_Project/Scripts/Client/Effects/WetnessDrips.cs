using UnityEngine;

namespace WaterWar.Client.Effects
{
    /// <summary>
    /// Islak karakterin üzerinden damlayan su efekti. Islaklığı (0..1) parçacık yayma hızına çevirir.
    /// Gameplay tiplerine bağımlı değildir; çağıran taraf <see cref="SetWetness"/> ile değer verir.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class WetnessDrips : MonoBehaviour
    {
        [SerializeField] float maxRate = 30f;

        ParticleSystem system;
        float appliedRate = -1f;

        /// <summary>
        /// Islaklıktan saniyedeki damla sayısını hesaplar. Karesel eğri: hafif ıslaklıkta seyrek damlar,
        /// sırılsıklamda yoğunlaşır.
        /// </summary>
        public static float EmissionRateFor(float wetness, float maxRate)
        {
            if (float.IsNaN(wetness) || float.IsNaN(maxRate) || maxRate <= 0f)
                return 0f;

            float w = Mathf.Clamp01(wetness);
            return maxRate * w * w;
        }

        public void SetWetness(float normalized01)
        {
            if (system == null)
                system = GetComponent<ParticleSystem>();

            float rate = EmissionRateFor(normalized01, maxRate);
            if (Mathf.Approximately(rate, appliedRate))
                return;

            appliedRate = rate;
            var emission = system.emission;
            emission.rateOverTime = rate;
        }
    }
}
