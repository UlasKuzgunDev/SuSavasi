using UnityEngine;

namespace WaterWar.Gameplay.Weapons
{
    /// <summary>Mermi hesabı (saf, deterministik).</summary>
    public static class WaterProjectiles
    {
        /// <summary>Tek Step'te kabul edilen en büyük deltaTime (sn); daha büyük değerler buna kırpılır.</summary>
        public const float MaxStepSeconds = 0.25f;

        /// <summary>
        /// Mermiyi yarat. direction normalize edilir (sıfır/NaN ise ileri yön kullanılır; çağıran zaten geçerli yön vermelidir).
        /// Hız = direction * ProjectileSpeed, Water = WaterPerProjectile, RemainingTicks = LifetimeTicks. Konum geçersizse mermi ölü doğar.
        /// </summary>
        public static WaterProjectile Create(Vector3 origin, Vector3 direction, in WeaponSettings settings, int ownerId, int teamId, uint shotIndex)
        {
            var s = WeaponSettings.Sanitize(settings);
            var dir = direction.sqrMagnitude > 1e-12f && !HasNonFinite(direction) ? direction.normalized : Vector3.forward;
            return new WaterProjectile
            {
                Position = origin,
                Velocity = dir * s.ProjectileSpeed,
                RemainingTicks = s.LifetimeTicks,
                Water = s.WaterPerProjectile,
                OwnerId = ownerId,
                TeamId = teamId,
                ShotIndex = shotIndex,
            };
        }

        /// <summary>
        /// Bir tick ilerlet: önce hız (v.y -= Gravity * dt), sonra konum (p += v * dt), RemainingTicks 1 azalır (semi-implicit Euler).
        /// deltaTime sabit tick aralığıdır; <see cref="MaxStepSeconds"/> üstü kırpılır. Sıfır/negatif/NaN ise ya da mermi ölüyse değişmeden döner.
        /// Çarpışmayı N2 eski ve yeni Position arasını tarayarak yapar; catch-up için Step birkaç kez çağrılır.
        /// </summary>
        public static WaterProjectile Step(WaterProjectile p, in WeaponSettings settings, float deltaTime)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime <= 0f || !p.IsAlive)
                return p;

            deltaTime = Mathf.Min(deltaTime, MaxStepSeconds);
            var s = WeaponSettings.Sanitize(settings);
            p.Velocity.y -= s.Gravity * deltaTime;
            p.Position += p.Velocity * deltaTime;
            p.RemainingTicks--;
            return p;
        }

        static bool HasNonFinite(Vector3 v)
            => float.IsNaN(v.x) || float.IsInfinity(v.x)
            || float.IsNaN(v.y) || float.IsInfinity(v.y)
            || float.IsNaN(v.z) || float.IsInfinity(v.z);
    }
}
