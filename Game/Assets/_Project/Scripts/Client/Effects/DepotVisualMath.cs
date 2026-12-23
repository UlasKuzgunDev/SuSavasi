using UnityEngine;

namespace WaterWar.Client.Effects
{
    /// <summary>Keep the refill effect on across short gaps between per-tick pour calls.</summary>
    public struct PourHold
    {
        public const float HoldSeconds = 0.15f;

        const float Sliver = 0.0001f;

        float remaining;
        bool fresh;

        public bool IsPouring => remaining > 0f;

        public void Pour()
        {
            remaining = HoldSeconds;
            fresh = true;
        }

        /// <summary>The first call after a Pour keeps it alive, so one long frame cannot restart the effect.</summary>

        public void Advance(float deltaTime)
        {
            if (deltaTime <= 0f)
                return;
            float floor = fresh ? Sliver : 0f;
            fresh = false;
            if (remaining > 0f)
                remaining = Mathf.Max(floor, remaining - deltaTime);
        }
    }

    /// <summary>Pure fill level math for <see cref="DepotVisual"/>.</summary>
    public static class DepotVisualMath
    {
        /// <summary>Full tank travel takes 1 / FillSpeed seconds.</summary>
        public const float FillSpeed = 1.5f;
        public const float EmptyThreshold = 0.001f;

        public static float Step(float shown, float target, float deltaTime) =>
            Mathf.MoveTowards(shown, target, FillSpeed * Mathf.Max(0f, deltaTime));

        public static bool IsWaterVisible(float shown) => shown > EmptyThreshold;
    }
}
