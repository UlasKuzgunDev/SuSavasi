using UnityEngine;
using UnityEngine.UI;

namespace WaterWar.Client.Hud
{
    /// <summary>
    /// Client-only HUD for the local player. Knows nothing about gameplay types; callers push values in.
    /// The prefab starts empty (bars at 0, texts "0 / 0", respawn hidden): callers must push all values once on spawn.
    /// </summary>
    public class PlayerHud : MonoBehaviour
    {
        public static readonly Color DefaultWetnessColor = new Color(0.45f, 0.82f, 1f, 1f);
        public static readonly Color DefaultSickColor = new Color(0.62f, 0.85f, 0.2f, 1f);

        [Header("Health")]
        [SerializeField] Image healthFill;
        [SerializeField] Text healthText;

        [Header("Wetness")]
        [SerializeField] Image wetnessFill;
        [SerializeField] RectTransform sickThresholdMarker;
        [SerializeField] Color wetnessColor = DefaultWetnessColor;
        [SerializeField] Color sickColor = DefaultSickColor;

        [Header("Water")]
        [SerializeField] Image waterFill;
        [SerializeField] Text waterText;

        [Header("Respawn")]
        [SerializeField] GameObject respawnRoot;
        [SerializeField] Text respawnText;

        public void SetHealth(float current, float max)
        {
            if (healthFill != null)
                healthFill.fillAmount = HudFormat.Fraction(current, max);
            if (healthText != null)
                healthText.text = HudFormat.HealthText(current, max);
        }

        public void SetWetness(float normalized01)
        {
            if (wetnessFill != null)
                wetnessFill.fillAmount = HudFormat.Clamp01(normalized01);
        }

        public void SetSickThreshold(float normalized01)
        {
            if (sickThresholdMarker == null)
                return;
            float x = HudFormat.Clamp01(normalized01);
            sickThresholdMarker.anchorMin = new Vector2(x, sickThresholdMarker.anchorMin.y);
            sickThresholdMarker.anchorMax = new Vector2(x, sickThresholdMarker.anchorMax.y);
            sickThresholdMarker.anchoredPosition = new Vector2(0f, sickThresholdMarker.anchoredPosition.y);
        }

        public void SetSick(bool sick)
        {
            if (wetnessFill != null)
                wetnessFill.color = sick ? sickColor : wetnessColor;
        }

        public void SetWater(int current, int max)
        {
            if (waterFill != null)
                waterFill.fillAmount = HudFormat.Fraction(current, max);
            if (waterText != null)
                waterText.text = HudFormat.WaterText(current, max);
        }

        public void ShowRespawnCountdown(float secondsLeft)
        {
            ShowRespawn(HudFormat.CountdownText(secondsLeft));
        }

        public void ShowCannotRespawn()
        {
            ShowRespawn(HudFormat.CannotRespawnText);
        }

        public void HideRespawn()
        {
            if (respawnRoot != null)
                respawnRoot.SetActive(false);
        }

        void ShowRespawn(string message)
        {
            if (respawnText != null)
                respawnText.text = message;
            if (respawnRoot != null)
                respawnRoot.SetActive(true);
        }
    }
}
