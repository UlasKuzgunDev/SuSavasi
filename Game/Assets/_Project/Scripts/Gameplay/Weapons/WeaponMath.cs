using UnityEngine;
using WaterWar.Gameplay.Movement;

namespace WaterWar.Gameplay.Weapons
{
    /// <summary>Silah hesabı: atış izni, hazne, saçılma. Saf ve deterministiktir; Time, Random ve global durum kullanmaz.</summary>
    public static class WeaponMath
    {
        const int MaxSpreadSamples = 8;

        /// <summary>
        /// Bir tick'lik silah adımı; tick başına bir kez çağır. Önce CooldownTicks 1 azalır (0'ın altına inmez).
        /// Fire, Pitch ve movement.Yaw geçerliyse, CooldownTicks 0 ve Water >= WaterPerShot ise ateş eder:
        /// Water -= WaterPerShot, CooldownTicks = FireIntervalTicks, ShotIndex++. Tick numarası almaz (#18).
        /// Aim ve Yaw movement'tan okunur; sprint ateşi engellemez. State ve ayarlar temizlenir.
        /// </summary>
        public static WeaponState TryFire(WeaponState state, in WeaponInput weapon, in MovementInput movement, in WeaponSettings settings, out FireResult result)
        {
            var s = WeaponSettings.Sanitize(settings);
            state.Water = Mathf.Clamp(state.Water, 0, s.Capacity);
            state.CooldownTicks = Mathf.Clamp(state.CooldownTicks, 0, s.FireIntervalTicks);

            if (state.CooldownTicks > 0)
                state.CooldownTicks--;

            result = default;

            bool requested = weapon.Fire && IsFinite(weapon.Pitch) && IsFinite(movement.Yaw);
            if (!requested)
            {
                result.Outcome = FireOutcome.NotRequested;
                return state;
            }

            if (state.CooldownTicks > 0)
            {
                result.Outcome = FireOutcome.Cooldown;
                return state;
            }

            if (state.Water < s.WaterPerShot)
            {
                result.Outcome = FireOutcome.Empty;
                return state;
            }

            result.Outcome = FireOutcome.Fired;
            result.WaterSpent = s.WaterPerShot;
            result.ShotIndex = state.ShotIndex;

            state.Water -= s.WaterPerShot;
            state.CooldownTicks = s.FireIntervalTicks;
            state.ShotIndex = unchecked(state.ShotIndex + 1u);
            return state;
        }

        /// <summary>Depodan doldur; Capacity'ye kırpılır, amount &lt;= 0 yok sayılır. Sonuç her zaman 0..Capacity aralığındadır.</summary>
        public static WeaponState AddWater(WeaponState state, int amount, in WeaponSettings settings)
        {
            var s = WeaponSettings.Sanitize(settings);
            long water = Mathf.Clamp(state.Water, 0, s.Capacity);
            if (amount > 0)
                water += amount;
            state.Water = (int)System.Math.Min(water, s.Capacity);
            return state;
        }

        /// <summary>Bir tick'lik doldurma: RefillPerTick kadar su ekler, Capacity'ye kırpar. Doldurma tuşu basılıyken tick başına bir kez çağır.</summary>
        public static WeaponState Refill(WeaponState state, in WeaponSettings settings)
        {
            var s = WeaponSettings.Sanitize(settings);
            return AddWater(state, s.RefillPerTick, s);
        }

        /// <summary>Oyuncu id ve atış sırasından saçılma tohumu (tamsayı hash). Tick kullanılmaz (bkz. #18); iki oyuncu aynı sırada farklı sapar.</summary>
        public static uint ComputeSeed(int playerId, uint shotIndex)
        {
            unchecked
            {
                uint h = Mix((uint)playerId + 0x9E3779B9u);
                return Mix(h ^ (shotIndex * 0x85EBCA6Bu + 0xC2B2AE35u));
            }
        }

        /// <summary>Tohumdan birim disk içinde (x, y) ofseti. Trigonometri yok; sabit sayıda rejection denemesi, sonunda garantili geri dönüş.</summary>
        public static Vector2 SpreadOffset(uint seed)
        {
            uint stream = seed;
            float x = 0f, y = 0f;
            for (int i = 0; i < MaxSpreadSamples; i++)
            {
                x = ToSigned(NextRandom(ref stream));
                y = ToSigned(NextRandom(ref stream));
                if (x * x + y * y <= 1f)
                    return new Vector2(x, y);
            }
            // |x|,|y| <= 1 olduğundan bu ölçekle norm en fazla 1 olur.
            return new Vector2(x, y) * 0.70710678f;
        }

        /// <summary>direction'ı spreadDegrees yarı açılı koni içinde, tohuma göre saptır. spreadDegrees &lt;= 0 ya da geçersizse yön normalize edilip aynen döner.</summary>
        public static Vector3 ApplySpread(Vector3 direction, float spreadDegrees, uint seed)
        {
            if (!IsFinite(direction.x) || !IsFinite(direction.y) || !IsFinite(direction.z) || direction.sqrMagnitude < 1e-12f)
                return Vector3.forward;

            direction.Normalize();
            if (!IsFinite(spreadDegrees) || spreadDegrees <= 0f)
                return direction;

            var reference = Mathf.Abs(direction.y) > 0.999f ? Vector3.forward : Vector3.up;
            var right = Vector3.Cross(reference, direction).normalized;
            var up = Vector3.Cross(direction, right);
            var offset = SpreadOffset(seed);
            float tan = Mathf.Tan(Mathf.Min(spreadDegrees, 45f) * Mathf.Deg2Rad);
            return (direction + (right * offset.x + up * offset.y) * tan).normalized;
        }

        /// <summary>Nişan alırken AimSpreadDegrees, değilse HipSpreadDegrees.</summary>
        public static float SpreadFor(bool aiming, in WeaponSettings settings)
        {
            var s = WeaponSettings.Sanitize(settings);
            return aiming ? s.AimSpreadDegrees : s.HipSpreadDegrees;
        }

        static uint Mix(uint h)
        {
            unchecked
            {
                h ^= h >> 16;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return h;
            }
        }

        // SplitMix32 benzeri akış.
        static uint NextRandom(ref uint stream)
        {
            unchecked
            {
                stream += 0x9E3779B9u;
                return Mix(stream);
            }
        }

        // [0, 2^32) -> [-1, 1)
        static float ToSigned(uint value) => (value >> 8) * (1f / 8388608f) - 1f;

        static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
