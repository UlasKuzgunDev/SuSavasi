#if UNITY_EDITOR
using UnityEngine;

namespace WaterWar.Client.Hud
{
    /// <summary>
    /// SADECE ÖNİZLEME (çevrimdışı test sahnesi). Oynanış kodu değildir: ağ yok, hasar yok.
    /// PlayerHud'ı sahte değerlerle sürer.
    /// </summary>
    public class HudPreview : MonoBehaviour
    {
        public enum RespawnMode
        {
            None,
            Countdown,
            CannotRespawn
        }

        [SerializeField] PlayerHud hud;

        [Header("Health")]
        [SerializeField] float maxHealth = 100f;
        [SerializeField, Range(0f, 100f)] float health = 100f;

        [Header("Wetness")]
        [SerializeField, Range(0f, 1f)] float wetness = 0.3f;
        [SerializeField, Range(0f, 1f)] float sickThreshold = 0.7f;
        [Tooltip("Açıksa ıslaklık eşiği geçince hasta olur.")]
        [SerializeField] bool sickWhenAboveThreshold = true;
        [SerializeField] bool forceSick;

        [Header("Water")]
        [SerializeField] int maxWater = 30;
        [SerializeField] int water = 12;

        [Header("Respawn")]
        [SerializeField] RespawnMode respawnMode = RespawnMode.None;
        [SerializeField] float countdownStart = 5f;

        [Header("Animation")]
        [SerializeField] bool animate = true;
        [SerializeField] float animationSpeed = 0.15f;

        float countdown;
        RespawnMode lastMode;

        void Update()
        {
            if (hud == null)
                return;

            if (animate)
            {
                float t = Mathf.PingPong(Time.time * animationSpeed, 1f);
                wetness = t;
                health = maxHealth * (1f - 0.6f * Mathf.PingPong(Time.time * animationSpeed * 0.5f, 1f));
                water = Mathf.RoundToInt(maxWater * Mathf.PingPong(Time.time * animationSpeed * 0.7f, 1f));
            }

            if (respawnMode != lastMode)
            {
                lastMode = respawnMode;
                countdown = countdownStart;
            }

            hud.SetHealth(health, maxHealth);
            hud.SetSickThreshold(sickThreshold);
            hud.SetWetness(wetness);
            hud.SetSick(forceSick || (sickWhenAboveThreshold && wetness > sickThreshold));
            hud.SetWater(water, maxWater);

            switch (respawnMode)
            {
                case RespawnMode.Countdown:
                    countdown -= Time.deltaTime;
                    if (countdown < 0f)
                        countdown = countdownStart;
                    hud.ShowRespawnCountdown(countdown);
                    break;
                case RespawnMode.CannotRespawn:
                    hud.ShowCannotRespawn();
                    break;
                default:
                    hud.HideRespawn();
                    break;
            }
        }
    }
}
#endif
