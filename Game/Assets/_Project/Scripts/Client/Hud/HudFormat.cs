using UnityEngine;

namespace WaterWar.Client.Hud
{
    // Pure helpers for HUD numbers and texts. Inputs may be NaN, infinite or negative; results are always finite and in range.
    public static class HudFormat
    {
        public const string CannotRespawnText = "Yeniden doğamazsın";
        const string CountdownPrefix = "Yeniden doğuyorsun: ";
        const int MaxCountdownSeconds = 9999;
        const float MaxDisplayedHealth = 9999999f;

        public static float Clamp01(float value)
        {
            if (float.IsNaN(value))
                return 0f;
            return Mathf.Clamp01(value);
        }

        public static float Fraction(float current, float max)
        {
            if (float.IsNaN(current) || float.IsNaN(max) || float.IsInfinity(max) || max <= 0f)
                return 0f;
            return Mathf.Clamp01(current / max);
        }

        public static int ClampAmount(int current, int max)
        {
            return max <= 0 ? 0 : Mathf.Clamp(current, 0, max);
        }

        public static string WaterText(int current, int max)
        {
            int safeMax = Mathf.Max(0, max);
            return $"{ClampAmount(current, max)} / {safeMax}";
        }

        // Round health up so the text shows 0 only when health is really empty.
        public static string HealthText(float current, float max)
        {
            if (float.IsNaN(current) || float.IsNaN(max) || float.IsInfinity(max) || max <= 0f)
                return "0 / 0";
            float safeCurrent = Mathf.Clamp(current, 0f, max);
            return $"{CeilCapped(safeCurrent)} / {CeilCapped(max)}";
        }

        static int CeilCapped(float value)
        {
            return Mathf.CeilToInt(Mathf.Min(value, MaxDisplayedHealth));
        }

        // Round up so the countdown reaches 0 only when the time is really over.
        public static int CountdownSeconds(float secondsLeft)
        {
            if (float.IsNaN(secondsLeft) || secondsLeft <= 0f)
                return 0;
            if (secondsLeft >= MaxCountdownSeconds)
                return MaxCountdownSeconds;
            return Mathf.CeilToInt(secondsLeft);
        }

        public static string CountdownText(float secondsLeft)
        {
            return CountdownPrefix + CountdownSeconds(secondsLeft);
        }
    }
}
