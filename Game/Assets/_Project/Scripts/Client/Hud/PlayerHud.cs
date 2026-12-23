using System.Collections.Generic;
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
        public static readonly Color DefaultSevereColor = new Color(1f, 0.58f, 0.1f, 1f);
        public static readonly Color DefaultCriticalColor = new Color(1f, 0.27f, 0.24f, 1f);
        public const int MaxThresholdMarkers = 16;

        [Header("Health")]
        [SerializeField] Image healthFill;
        [SerializeField] Text healthText;

        [Header("Wetness")]
        [SerializeField] Image wetnessFill;
        [Tooltip("Marker of the first sick stage; further markers are copies of it.")]
        [SerializeField] RectTransform sickThresholdMarker;
        [SerializeField] Color wetnessColor = DefaultWetnessColor;

        [Header("Sickness stage")]
        [SerializeField] Text stageText;
        [Tooltip("Color of the first sick stage.")]
        [SerializeField] Color sickColor = DefaultSickColor;
        [Tooltip("Colors of the second and later sick stages; the last one repeats.")]
        [SerializeField] Color[] worseStageColors = { DefaultSevereColor, DefaultCriticalColor };
        [SerializeField] float stagePopDuration = 0.25f;
        [SerializeField] float stagePopScale = 1.35f;

        [Header("Water")]
        [SerializeField] Image waterFill;
        [SerializeField] Text waterText;

        [Header("Respawn")]
        [SerializeField] GameObject respawnRoot;
        [SerializeField] Text respawnText;

        [Header("Stone alerts")]
        [SerializeField] GameObject alertRoot;
        [SerializeField] Text[] alertLines;
        [Tooltip("{0} is replaced by the team name drawn in the team color.")]
        [SerializeField] string alertFormat = StoneAlertFeed.DefaultFormat;

        readonly StoneAlertFeed alertFeed = new StoneAlertFeed();
        readonly List<RectTransform> thresholdMarkers = new List<RectTransform>();
        StagePopTracker popTracker;
        float popStartTime;
        bool popping;

        public bool IsStagePopping => popping;

        // Hide the marker until data arrives; its prefab position means nothing.
        void Awake()
        {
            if (sickThresholdMarker != null && thresholdMarkers.Count == 0)
                sickThresholdMarker.gameObject.SetActive(false);
        }

        void OnDisable()
        {
            StopPop();
        }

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

        // Pass one wetness threshold (0..1) per sick stage. Null or empty hides all markers.
        public void SetStageThresholds(IReadOnlyList<float> normalized)
        {
            if (sickThresholdMarker == null)
                return;
            if (thresholdMarkers.Count == 0)
                thresholdMarkers.Add(sickThresholdMarker);

            int count = normalized == null ? 0 : Mathf.Min(normalized.Count, MaxThresholdMarkers);
            while (thresholdMarkers.Count < count)
                thresholdMarkers.Add(Instantiate(sickThresholdMarker, sickThresholdMarker.parent, false));

            for (int i = 0; i < thresholdMarkers.Count; i++)
            {
                var marker = thresholdMarkers[i];
                if (marker == null)
                    continue;
                bool used = i < count;
                marker.gameObject.SetActive(used);
                if (used)
                    PlaceMarker(marker, HudFormat.Clamp01(normalized[i]));
            }
        }

        // Index 0 is healthy. The caller decides the stage; the HUD only shows it.
        public void SetSicknessStage(int index, string name)
        {
            index = HudStage.ClampIndex(index);
            var color = HudStage.ColorFor(index, wetnessColor, sickColor, worseStageColors);
            if (wetnessFill != null)
                wetnessFill.color = color;

            bool worse = popTracker.Observe(index);
            if (stageText == null)
                return;

            bool visible = index > 0 && !string.IsNullOrEmpty(name);
            stageText.gameObject.SetActive(visible);
            if (visible)
            {
                stageText.text = name;
                stageText.color = color;
            }

            if (worse && visible)
            {
                popping = true;
                popStartTime = Time.unscaledTime;
            }
            else if (!visible)
            {
                StopPop();
            }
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

        public void ShowStoneBroken(string teamName, Color teamColor)
        {
            alertFeed.Add(teamName, teamColor, Time.unscaledTime);
            RefreshAlerts(Time.unscaledTime);
        }

        void Update()
        {
            if (popping)
                UpdatePop(Time.unscaledTime);
            if (alertFeed.Count > 0)
                RefreshAlerts(Time.unscaledTime);
        }

        static void PlaceMarker(RectTransform marker, float x)
        {
            marker.anchorMin = new Vector2(x, marker.anchorMin.y);
            marker.anchorMax = new Vector2(x, marker.anchorMax.y);
            marker.anchoredPosition = new Vector2(0f, marker.anchoredPosition.y);
        }

        // Advance the pop animation to the given unscaled time.
        public void UpdatePop(float now)
        {
            if (!popping)
                return;
            float elapsed = now - popStartTime;
            if (stageText == null || !(elapsed < stagePopDuration))
            {
                StopPop();
                return;
            }
            float scale = HudStage.PopScale(elapsed, stagePopDuration, stagePopScale);
            stageText.rectTransform.localScale = new Vector3(scale, scale, 1f);
        }

        void StopPop()
        {
            popping = false;
            if (stageText != null)
                stageText.rectTransform.localScale = Vector3.one;
        }

        void RefreshAlerts(float now)
        {
            alertFeed.Prune(now);
            var entries = alertFeed.Entries;
            if (alertRoot != null)
                alertRoot.SetActive(entries.Count > 0);
            if (alertLines == null)
                return;
            for (int i = 0; i < alertLines.Length; i++)
            {
                var line = alertLines[i];
                if (line == null)
                    continue;
                bool used = i < entries.Count;
                line.gameObject.SetActive(used);
                if (!used)
                    continue;
                line.text = StoneAlertFeed.FormatLine(alertFormat, entries[i].TeamName, entries[i].Color);
                line.canvasRenderer.SetAlpha(alertFeed.Alpha(entries[i], now));
            }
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
