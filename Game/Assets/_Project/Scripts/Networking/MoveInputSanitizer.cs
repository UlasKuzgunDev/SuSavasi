using UnityEngine;

namespace WaterWar.Networking
{
    /// <summary>
    /// Validate client-supplied movement input. Pure logic with no Fish-Net dependency.
    /// </summary>
    public static class MoveInputSanitizer
    {
        /// <summary>
        /// Return a safe move direction: NaN or Infinity becomes zero, magnitude is clamped to 1.
        /// </summary>
        public static Vector2 Sanitize(Vector2 raw)
        {
            if (float.IsNaN(raw.x) || float.IsNaN(raw.y) || float.IsInfinity(raw.x) || float.IsInfinity(raw.y))
                return Vector2.zero;

            return Vector2.ClampMagnitude(raw, 1f);
        }
    }
}
