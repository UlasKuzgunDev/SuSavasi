using UnityEngine;

namespace WaterWar.Client.Effects
{
    public enum StoneStage
    {
        Intact,   // health > 0.75
        Cracked,  // 0.50 < health <= 0.75
        Damaged,  // 0.25 < health <= 0.50
        Critical, // 0 < health <= 0.25
        Broken    // health <= 0
    }

    public enum StonePart
    {
        Structure,   // base and the blades that never break before the end
        Blade,       // Blade_1
        BladeStump,  // Blade_1_Broken
        BaseBroken,
        RingLarge,
        RingSmall
    }

    /// <summary>Pure stage, visibility and animation math for <see cref="StoneVisual"/>.</summary>
    public static class StoneVisualMath
    {
        public const float BobAmplitude = 0.025f;
        public const float FlickerFloor = 0.65f;

        const float BobPeriod = 3.2f;
        const float PulsePeriod = 2.4f;
        const float PulseDepth = 0.08f;

        /// <summary>Clamp the input to 0..1. Treat NaN as intact, so a bad value never shows a broken stone.</summary>
        public static StoneStage StageFor(float healthNormalized)
        {
            if (float.IsNaN(healthNormalized) || healthNormalized > 0.75f)
                return StoneStage.Intact;
            if (healthNormalized > 0.5f)
                return StoneStage.Cracked;
            if (healthNormalized > 0.25f)
                return StoneStage.Damaged;
            return healthNormalized > 0f ? StoneStage.Critical : StoneStage.Broken;
        }

        public static float GlowDim(StoneStage stage)
        {
            switch (stage)
            {
                case StoneStage.Intact: return 1f;
                case StoneStage.Cracked: return 0.62f;
                case StoneStage.Damaged: return 0.44f;
                case StoneStage.Critical: return 0.3f;
                default: return 0f;
            }
        }

        public static bool IsVisible(StonePart part, StoneStage stage)
        {
            switch (part)
            {
                case StonePart.Structure: return stage != StoneStage.Broken;
                case StonePart.Blade: return stage < StoneStage.Critical;
                case StonePart.BladeStump: return stage == StoneStage.Critical;
                case StonePart.BaseBroken: return stage == StoneStage.Broken;
                case StonePart.RingLarge: return stage <= StoneStage.Damaged;
                default: return stage <= StoneStage.Cracked;
            }
        }

        /// <summary>Dim the halo of pale teams, which would otherwise wash the facets out.</summary>
        public static float HaloScale(Vector4 glow)
        {
            float peak = Mathf.Max(0.0001f, Mathf.Max(glow.x, Mathf.Max(glow.y, glow.z)));
            float saturation = (peak - Mathf.Min(glow.x, Mathf.Min(glow.y, glow.z))) / peak;
            return Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(saturation * 1.5f));
        }

        public static float Bob(float time) => BobAmplitude * Mathf.Sin(time * 2f * Mathf.PI / BobPeriod);

        public static float Pulse(float time) => 1f + PulseDepth * Mathf.Sin(time * 2f * Mathf.PI / PulsePeriod);

        /// <summary>Brightness factor in FlickerFloor..1, irregular but deterministic.</summary>
        public static float Flicker(float time)
        {
            float wave = Mathf.Sin(time * 11f) + Mathf.Sin(time * 17.3f) + Mathf.Sin(time * 29.1f);
            return Mathf.Lerp(FlickerFloor, 1f, Mathf.Clamp01(wave * 0.5f + 0.75f));
        }

        /// <summary>
        /// Turn a team material colour (sRGB) into a saturated linear glow colour, so that the emissive parts
        /// read as the team colour. White stays white. Matches the approved preview renders.
        /// </summary>
        public static Vector4 GlowColor(Color teamColor)
        {
            Color linear = teamColor.linear;
            float peak = Mathf.Max(0.0001f, Mathf.Max(linear.r, Mathf.Max(linear.g, linear.b)));
            float r = linear.r / peak, g = linear.g / peak, b = linear.b / peak;
            float low = Mathf.Min(r, Mathf.Min(g, b));
            if (low < 0.8f)
            {
                float cut = low * 0.6f;
                r = Mathf.Max(0f, (r - cut) / (1f - cut));
                g = Mathf.Max(0f, (g - cut) / (1f - cut));
                b = Mathf.Max(0f, (b - cut) / (1f - cut));
            }
            return new Vector4(Mathf.Pow(r, 1.7f), Mathf.Pow(g, 1.7f), Mathf.Pow(b, 1.7f), 1f);
        }
    }

    /// <summary>Track the shown stage and decide when the break burst must play.</summary>
    public struct StoneStageTracker
    {
        bool hasValue;

        public StoneStage Stage { get; private set; }

        /// <summary>
        /// Apply a health value. Return true when the stage changed. Set <paramref name="burst"/> only when a stone
        /// that was already shown as standing breaks; a first value of 0 (late join) does not burst.
        /// </summary>
        public bool Apply(float healthNormalized, out bool burst)
        {
            burst = false;
            if (float.IsNaN(healthNormalized))
                return false;

            var next = StoneVisualMath.StageFor(healthNormalized);
            bool changed = next != Stage;
            burst = hasValue && changed && next == StoneStage.Broken;
            hasValue = true;
            Stage = next;
            return changed;
        }
    }
}
