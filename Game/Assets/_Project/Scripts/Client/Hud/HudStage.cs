using UnityEngine;

namespace WaterWar.Client.Hud
{
    // Pure helpers for the sickness stage display. Stage 0 is healthy; negative indices count as healthy.
    public static class HudStage
    {
        public static int ClampIndex(int index)
        {
            return index < 0 ? 0 : index;
        }

        // Use the last colour for stages beyond the list.
        public static Color ColorFor(int index, Color healthy, Color firstSick, Color[] worseStages)
        {
            index = ClampIndex(index);
            if (index == 0)
                return healthy;
            if (index == 1 || worseStages == null || worseStages.Length == 0)
                return firstSick;
            return worseStages[Mathf.Min(index - 2, worseStages.Length - 1)];
        }

        // Grow from 1 to peak and back over the duration. Return 1 outside it or on bad input.
        public static float PopScale(float elapsed, float duration, float peak)
        {
            if (!(elapsed > 0f) || !(duration > 0f) || !(elapsed < duration) || float.IsNaN(peak) || float.IsInfinity(peak))
                return 1f;
            return 1f + (peak - 1f) * Mathf.Sin(Mathf.PI * (elapsed / duration));
        }
    }

    // Remember the last stage to tell whether it got worse. The first value never counts as worse.
    public struct StagePopTracker
    {
        bool hasValue;
        int lastIndex;

        public bool Observe(int index)
        {
            index = HudStage.ClampIndex(index);
            bool worse = hasValue && index > lastIndex;
            hasValue = true;
            lastIndex = index;
            return worse;
        }
    }
}
