using UnityEngine;

namespace WaterWar.Gameplay.Weapons
{
    /// <summary>
    /// Karakterden kamera ışını, çıkış noktası ve atış yönü (saf hesap). Client, sunucu ve çevrimdışı bileşen aynı fonksiyonları kullanır.
    /// Fizik raycast'i burada YOKTUR: nişan noktası için <see cref="CameraRay"/> boyunca raycast'i çağıran taraf yapar
    /// (sunucuda N2, çevrimdışı sahnede LocalWeaponShooter) ve isabet mesafesini <see cref="AimPoint"/>'e verir.
    /// Raycast kendi karakterin kapsülünü yok saymalıdır (kamera karakterin arkasında başlar).
    /// </summary>
    public static class AimGeometry
    {
        /// <summary>Kamera pivotu = rootPos + yukarı * PivotHeight.</summary>
        public static Vector3 Pivot(Vector3 rootPos, in CameraGeometrySettings g)
            => rootPos + Vector3.up * CameraGeometrySettings.Sanitize(g).PivotHeight;

        /// <summary>
        /// Açıları doğrula: yaw ve pitch sonlu değilse false. Pitch [MinPitch, MaxPitch] aralığına kırpılır (Min &gt; Max ise yer değiştirir),
        /// yaw [0, 360) aralığına getirilir.
        /// </summary>
        public static bool TrySanitizeAngles(float yaw, float pitch, in CameraGeometrySettings geometry, out float cleanYaw, out float cleanPitch)
        {
            var g = CameraGeometrySettings.Sanitize(geometry);
            cleanYaw = 0f;
            cleanPitch = 0f;
            if (!IsFinite(yaw) || !IsFinite(pitch))
                return false;

            float min = Mathf.Min(g.MinPitch, g.MaxPitch);
            float max = Mathf.Max(g.MinPitch, g.MaxPitch);
            cleanPitch = Mathf.Clamp(pitch, min, max);
            float wrapped = Mathf.Repeat(yaw, 360f);
            cleanYaw = wrapped >= 360f ? 0f : wrapped;
            return true;
        }

        /// <summary>
        /// Kameranın konumu ve bakış yönü; Cinemachine ThirdPersonFollow ile aynı geometri (VerticalArmLength 0, CameraSide 1):
        /// omuz = pivot + Euler(0, yaw, 0) * offset (sadece yaw), kamera = omuz - Euler(pitch, yaw, 0) * ileri * mesafe,
        /// bakış yönü = Euler(pitch, yaw, 0) * ileri. Nişanda Aim* değerleri kullanılır.
        /// Açılar geçersizse 0 kabul edilir, pitch kırpılır. Kameranın duvara yaklaşınca içeri itilmesini (çarpışma) hesaba katmaz.
        /// </summary>
        public static Ray CameraRay(Vector3 rootPos, float yaw, float pitch, bool aiming, in CameraGeometrySettings geometry)
        {
            var g = CameraGeometrySettings.Sanitize(geometry);
            if (!TrySanitizeAngles(yaw, pitch, g, out float y, out float p))
            {
                y = 0f;
                p = 0f;
            }

            var offset = aiming ? g.AimShoulderOffset : g.ShoulderOffset;
            float distance = aiming ? g.AimDistance : g.Distance;
            var heading = Quaternion.Euler(0f, y, 0f);
            var look = Quaternion.Euler(p, y, 0f);
            var forward = look * Vector3.forward;
            var shoulder = Pivot(rootPos, g) + heading * offset;
            return new Ray(shoulder - forward * distance, forward);
        }

        /// <summary>Namlu çıkışı: rootPos + Euler(0, yaw, 0) * (aiming ? AimMuzzleOffset : MuzzleOffset). Yaw geçersizse 0 kabul edilir.</summary>
        public static Vector3 MuzzlePosition(Vector3 rootPos, float yaw, bool aiming, in WeaponSettings settings)
        {
            var s = WeaponSettings.Sanitize(settings);
            return rootPos + Quaternion.Euler(0f, IsFinite(yaw) ? yaw : 0f, 0f) * (aiming ? s.AimMuzzleOffset : s.MuzzleOffset);
        }

        /// <summary>
        /// Karar #26: mermi doğmadan önce taranacak çizgi. Başlangıç = karakterin dikey ekseninde, aktif namlu ofsetinin yüksekliğinde nokta
        /// (rootPos + yukarı * ofset.y; nişanda AimMuzzleOffset, değilse MuzzleOffset), bitiş = <see cref="MuzzlePosition"/> (merminin doğacağı nokta).
        /// Fizik çağrısı YOKTUR: raycast'i ve filtreyi (ateş eden ve takım arkadaşları yok sayılır, en yakın isabet kazanır) çağıran taraf uygular.
        /// Yaw, <see cref="TryBuildProjectile"/> ile aynı şekilde [0, 360) aralığına getirilir; sonlu değilse false döner ve çıkışlar rootPos olur.
        /// </summary>
        public static bool TryMuzzleSweep(Vector3 rootPos, float yaw, bool aiming, in WeaponSettings settings, out Vector3 from, out Vector3 to)
        {
            from = rootPos;
            to = rootPos;
            if (!IsFinite(yaw))
                return false;

            var s = WeaponSettings.Sanitize(settings);
            float wrapped = Mathf.Repeat(yaw, 360f);
            float cleanYaw = wrapped >= 360f ? 0f : wrapped;
            from = rootPos + Vector3.up * (aiming ? s.AimMuzzleOffset : s.MuzzleOffset).y;
            to = MuzzlePosition(rootPos, cleanYaw, aiming, s);
            return true;
        }

        /// <summary>
        /// Nişan noktası. hitDistance, <see cref="CameraRay"/> boyunca fizik raycast mesafesidir; NaN ya da negatif = isabet yok
        /// ve AimConvergenceDistance kullanılır. Mesafe MaxAimDistance'a kırpılır.
        /// </summary>
        public static Vector3 AimPoint(in Ray cameraRay, float hitDistance, in WeaponSettings settings)
        {
            var s = WeaponSettings.Sanitize(settings);
            float distance = IsFinite(hitDistance) && hitDistance >= 0f ? hitDistance : s.AimConvergenceDistance;
            distance = Mathf.Min(distance, s.MaxAimDistance);
            return cameraRay.origin + cameraRay.direction * distance;
        }

        /// <summary>
        /// Saçılmasız atış yönü: normalize(aimPoint - muzzle). Yerçekimi telafisi yoktur (GDD: uzağa ateşte yukarı nişan alınır).
        /// Nişan noktası namlunun arkasına ya da içine düşerse (duvara yapışık kamera) kamera ileri yönüne döner; asla sıfır vektör vermez.
        /// </summary>
        public static Vector3 ShotDirection(Vector3 muzzle, Vector3 aimPoint, Vector3 cameraForward)
        {
            var fallback = cameraForward.sqrMagnitude > 1e-12f ? cameraForward.normalized : Vector3.forward;
            var toPoint = aimPoint - muzzle;
            if (!IsFinite(toPoint.x) || !IsFinite(toPoint.y) || !IsFinite(toPoint.z) || toPoint.sqrMagnitude < 1e-4f)
                return fallback;
            var dir = toPoint.normalized;
            return Vector3.Dot(dir, fallback) <= 0f ? fallback : dir;
        }

        /// <summary>
        /// Tek adımda atış: kamera ışını, nişan noktası, yön, saçılma (nişanda AimSpreadDegrees, değilse Hip; tohum = playerId + shotIndex) ve mermi.
        /// Sunucu ve client aynı fonksiyonu çağırır. hitDistance çağıranın yaptığı raycast mesafesidir (NaN = isabet yok).
        /// Açılar geçersizse (TrySanitizeAngles false) mermi yaratılmaz, false döner; TryFire zaten bu durumda ateş etmez.
        /// </summary>
        public static bool TryBuildProjectile(
            Vector3 rootPos, float yaw, float pitch, bool aiming, float hitDistance,
            in CameraGeometrySettings geometry, in WeaponSettings settings,
            int ownerId, int teamId, uint shotIndex, out WaterProjectile projectile)
        {
            projectile = default;
            if (!TrySanitizeAngles(yaw, pitch, geometry, out float y, out float p))
                return false;

            var ray = CameraRay(rootPos, y, p, aiming, geometry);
            var muzzle = MuzzlePosition(rootPos, y, aiming, settings);
            var aimPoint = AimPoint(ray, hitDistance, settings);
            var direction = ShotDirection(muzzle, aimPoint, ray.direction);
            uint seed = WeaponMath.ComputeSeed(ownerId, shotIndex);
            direction = WeaponMath.ApplySpread(direction, WeaponMath.SpreadFor(aiming, settings), seed);
            projectile = WaterProjectiles.Create(muzzle, direction, settings, ownerId, teamId, shotIndex);
            return true;
        }

        static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
