using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using WaterWar.Gameplay.Base;
using WaterWar.Gameplay.Player;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Client
{
    /// <summary>
    /// SADECE ÇEVRİMDIŞI DENEME: su tabancası mantığını (<see cref="WeaponMath"/>, <see cref="AimGeometry"/>, <see cref="WaterProjectiles"/>)
    /// yerel olarak çalıştırır. Netcode (N2) bu rolü üstlenince kullanılmaz.
    /// <para>
    /// Örnekleme: girdiyi sadece <see cref="LocalPlayerMotor"/> örnekler (tick başına tek <c>Sample(out weapon)</c>; latch'ler tek yerde tükenir);
    /// bu bileşen motorun <see cref="LocalPlayerMotor.Ticked"/> olayına abone olur ve girdiyi motordan okur. Kendi biriktirici tick'i yoktur.
    /// </para>
    /// <para>Nişan raycast'ini ve mermi çarpışma taramasını bu bileşen yapar (sunucuda bunlar N2'nindir). Görsel olarak iki tick arası interpolasyon yapar.</para>
    /// </summary>
    [RequireComponent(typeof(LocalPlayerMotor))]
    public class LocalWeaponShooter : MonoBehaviour
    {
        class Live
        {
            public WaterProjectile Projectile;
            public Vector3 Previous;
            public GameObject Visual;
        }

        const int RaycastBufferSize = 16;

        [SerializeField] WeaponConfig weaponConfig;
        [SerializeField] CameraGeometryConfig geometryConfig;
        [SerializeField] int playerId = 1;
        [SerializeField] int teamId = 0;
        [SerializeField] LayerMask rayMask = ~0;

        [Header("Efektler (opsiyonel)")]
        [SerializeField] GameObject muzzleFxPrefab;
        [SerializeField] GameObject projectileFxPrefab;
        [SerializeField] GameObject splashFxPrefab;

        [Header("Görsel (opsiyonel)")]
        [Tooltip("Verilirse HUD'da görsel namlu ile mantık namlusu arasındaki mesafe gösterilir.")]
        [SerializeField] PistolVisual pistolVisual;

        readonly List<Live> live = new List<Live>();
        readonly RaycastHit[] hitBuffer = new RaycastHit[RaycastBufferSize];

        LocalPlayerMotor motor;
        PlayerInputReader inputReader;
        TestStoneDepot[] testBases = System.Array.Empty<TestStoneDepot>();
        WeaponSettings settings;
        CameraGeometrySettings geometry;
        WeaponState state;
        FireResult lastResult;

        // Hata ayıklama: hesaplanan kamera ışını ile gerçek kamera farkı.
        Ray debugRay;
        float debugPositionError;
        float debugAngleError;
        Vector3 logicMuzzle;
        bool hasLogicMuzzle;

        /// <summary>Şu anki silah durumu (HUD ve test için).</summary>
        public WeaponState State => state;

        public FireResult LastResult => lastResult;

        void Awake()
        {
            motor = GetComponent<LocalPlayerMotor>();
            inputReader = GetComponent<PlayerInputReader>();
            if (pistolVisual == null)
                pistolVisual = GetComponentInChildren<PistolVisual>(true);
            settings = WeaponSettings.Sanitize(weaponConfig != null ? weaponConfig.Settings : WeaponSettings.Default);
            geometry = geometryConfig != null ? geometryConfig.Settings : CameraGeometrySettings.Default;
            if (weaponConfig == null)
                Debug.LogWarning("LocalWeaponShooter: WeaponConfig atanmamış, varsayılan ayarlar kullanılıyor.", this);
        }

        void OnEnable() => motor.Ticked += OnTick;

        void Start() => testBases = FindObjectsByType<TestStoneDepot>();

        void OnDisable()
        {
            motor.Ticked -= OnTick;
            foreach (var l in live)
                if (l.Visual != null)
                    Destroy(l.Visual);
            live.Clear();
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.backspaceKey.wasPressedThisFrame)
            {
                state = default;
                foreach (var dummy in FindObjectsByType<TargetDummy>())
                    dummy.ResetCounters();
                foreach (var testBase in testBases)
                    testBase.ResetBase();
            }
        }

        void OnTick()
        {
            if (inputReader != null && inputReader.InteractHeld)
                RefillFromDepots();

            StepProjectiles();

            var movement = motor.LastMovementInput;
            var weapon = motor.LastWeaponInput;
            state = WeaponMath.TryFire(state, weapon, movement, settings, out lastResult);

            if (lastResult.Fired)
                Fire(movement.Yaw, weapon.Pitch, movement.Aim);

            UpdateDebugComparison(movement.Yaw, weapon.Pitch, movement.Aim);
            logicMuzzle = AimGeometry.MuzzlePosition(transform.position, movement.Yaw, movement.Aim, settings);
            hasLogicMuzzle = true;
        }

        // Etkileşim tuşu basılıyken menzildeki kendi takımının test deposundan doldur (G4, #25).
        // Tick başına en fazla bir depodan doldur (#24: tick başına tek girdi). Sunucu da N3'te tek bir depo seçmeli.
        void RefillFromDepots()
        {
            foreach (var testBase in testBases)
                if (testBase.TryRefill(ref state, settings, teamId, transform.position) > 0)
                    break;
        }

        /// <summary>Görsel tabanca namlusu ile mantık namlusu arasındaki mesafe (m); görsel yoksa ya da henüz tick olmadıysa NaN.</summary>
        public float PistolMuzzleGap => pistolVisual != null && hasLogicMuzzle ? Vector3.Distance(pistolVisual.MuzzleWorld, logicMuzzle) : float.NaN;

        void Fire(float yaw, float pitch, bool aiming)
        {
            var root = transform.position;
            if (!AimGeometry.TrySanitizeAngles(yaw, pitch, geometry, out float y, out float p))
                return;

            var ray = AimGeometry.CameraRay(root, y, p, aiming, geometry);
            float hitDistance = RaycastDistance(ray, settings.MaxAimDistance);

            if (!AimGeometry.TryBuildProjectile(root, y, p, aiming, hitDistance, geometry, settings, playerId, teamId, lastResult.ShotIndex, out var projectile))
                return;

            // Karar #26: doğmadan önce gövdeden namluya tara; isabet varsa mermi hiç doğmaz.
            if (AimGeometry.TryMuzzleSweep(root, y, aiming, settings, out var sweepFrom, out var sweepTo)
                && SweepHit(sweepFrom, sweepTo, projectile, out var muzzleHit))
            {
                // Namlu efekti duvarın ya da rakibin arkasında değil, isabet noktasının biraz önünde çıkar.
                if (muzzleFxPrefab != null)
                {
                    var sweepDir = (sweepTo - sweepFrom).normalized;
                    var fxPos = muzzleHit.point - sweepDir * 0.05f;
                    Instantiate(muzzleFxPrefab, fxPos, Quaternion.LookRotation(projectile.Velocity));
                }
                ApplyProjectileHit(muzzleHit, projectile);
                return;
            }

            if (muzzleFxPrefab != null)
                Instantiate(muzzleFxPrefab, projectile.Position, Quaternion.LookRotation(projectile.Velocity));

            var visual = CreateVisual(projectile);
            live.Add(new Live { Projectile = projectile, Previous = projectile.Position, Visual = visual });
        }

        void StepProjectiles()
        {
            float dt = motor.TickDelta;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var l = live[i];
                var before = l.Projectile.Position;
                var next = WaterProjectiles.Step(l.Projectile, settings, dt);
                l.Previous = before;
                l.Projectile = next;

                if (SweepHit(before, next.Position, next, out var hit))
                {
                    ApplyProjectileHit(hit, next);
                    // İsabette damlalar sönsün diye gecikmeli yok et.
                    if (l.Visual != null)
                        l.Visual.transform.position = hit.point;
                    EndVisual(l.Visual);
                    live.RemoveAt(i);
                    continue;
                }

                if (!l.Projectile.IsAlive)
                {
                    // Ömrü bitti, isabet yok: görsel hemen kaybolur.
                    if (l.Visual != null)
                        Destroy(l.Visual);
                    live.RemoveAt(i);
                }
            }
        }

        // Uçuştaki ve doğma anındaki (#26) isabetin ortak sonucu: hedefe su ve hasar, sıçrama efekti.
        void ApplyProjectileHit(in RaycastHit hit, in WaterProjectile projectile)
        {
            var dummy = hit.collider.GetComponentInParent<TargetDummy>();
            if (dummy != null)
            {
                dummy.ReceiveWater(projectile.Water);
                dummy.ApplyHit(projectile.TeamId);
            }
            var testBase = hit.collider.GetComponentInParent<TestStoneDepot>();
            if (testBase != null)
                testBase.ApplyHit(projectile.TeamId);
            if (splashFxPrefab != null)
                Instantiate(splashFxPrefab, hit.point, Quaternion.LookRotation(hit.normal));
        }

        // Eski ve yeni konum arasını tara; ateş edenin kendi collider'ları ve takım arkadaşı dummy'ler yok sayılır (#17).
        bool SweepHit(Vector3 from, Vector3 to, in WaterProjectile projectile, out RaycastHit best)
        {
            best = default;
            var delta = to - from;
            float length = delta.magnitude;
            if (length < 1e-5f)
                return false;

            int count = Physics.RaycastNonAlloc(from, delta / length, hitBuffer, length, rayMask, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var hit = hitBuffer[i];
                if (hit.collider.transform.IsChildOf(transform))
                    continue;
                var dummy = hit.collider.GetComponentInParent<TargetDummy>();
                if (dummy != null && dummy.TeamId == projectile.TeamId)
                    continue;
                var testBase = hit.collider.GetComponentInParent<TestStoneDepot>();
                if (testBase != null && testBase.TeamId == projectile.TeamId)
                    continue;
                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                    best = hit;
                    found = true;
                }
            }
            return found;
        }

        // Nişan raycast'i: kendi collider'larını atla. Isabet yoksa NaN.
        float RaycastDistance(in Ray ray, float maxDistance)
        {
            int count = Physics.RaycastNonAlloc(ray, hitBuffer, maxDistance, rayMask, QueryTriggerInteraction.Ignore);
            float nearest = float.NaN;
            for (int i = 0; i < count; i++)
            {
                var hit = hitBuffer[i];
                if (hit.collider.transform.IsChildOf(transform))
                    continue;
                if (float.IsNaN(nearest) || hit.distance < nearest)
                    nearest = hit.distance;
            }
            return nearest;
        }

        GameObject CreateVisual(in WaterProjectile projectile)
        {
            GameObject visual;
            if (projectileFxPrefab != null)
            {
                visual = Instantiate(projectileFxPrefab, projectile.Position, Quaternion.LookRotation(projectile.Velocity));
            }
            else
            {
                visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(visual.GetComponent<Collider>());
                visual.transform.localScale = Vector3.one * 0.12f;
                visual.transform.position = projectile.Position;
            }
            return visual;
        }

        // Efekt anında kesilmesin: damlalar sönsün, sonra yok et (docs/assets.md).
        static void EndVisual(GameObject visual)
        {
            if (visual == null)
                return;
            foreach (var ps in visual.GetComponentsInChildren<ParticleSystem>())
                ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            Destroy(visual, 0.6f);
        }

        void LateUpdate()
        {
            float alpha = motor.TickAlpha;
            foreach (var l in live)
            {
                if (l.Visual == null)
                    continue;
                l.Visual.transform.position = Vector3.Lerp(l.Previous, l.Projectile.Position, alpha);
                if (l.Projectile.Velocity.sqrMagnitude > 1e-6f)
                    l.Visual.transform.rotation = Quaternion.LookRotation(l.Projectile.Velocity);
            }
        }

        void UpdateDebugComparison(float yaw, float pitch, bool aiming)
        {
            debugRay = AimGeometry.CameraRay(transform.position, yaw, pitch, aiming, geometry);
            var cam = Camera.main;
            if (cam == null)
                return;
            debugPositionError = Vector3.Distance(debugRay.origin, cam.transform.position);
            debugAngleError = Vector3.Angle(debugRay.direction, cam.transform.forward);
            Debug.DrawRay(debugRay.origin, debugRay.direction * 5f, Color.magenta);
        }

        void OnDrawGizmos()
        {
            if (!Application.isPlaying)
                return;
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(debugRay.origin, 0.1f);
            Gizmos.DrawRay(debugRay.origin, debugRay.direction * 5f);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        void OnGUI()
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = 16 };
            style.normal.textColor = Color.white;
            GUI.Label(new Rect(16f, 16f, 700f, 120f),
                $"Water {state.Water}/{settings.Capacity}   Cooldown {state.CooldownTicks}   Shots {state.ShotIndex}\n" +
                $"Last: {lastResult.Outcome}   Projectiles {live.Count}\n" +
                "LMB fire (hold), RMB aim, hold E near own depot to refill, Backspace reset",
                style);
            GUI.Label(new Rect(16f, Screen.height - 76f, 800f, 60f),
                $"Camera ray vs real camera: position {debugPositionError:F3} m, direction {debugAngleError:F2} deg (magenta gizmo)" +
                (pistolVisual != null ? $"\nPistol visual muzzle vs logic muzzle: {(float.IsNaN(PistolMuzzleGap) ? "-" : PistolMuzzleGap.ToString("F2"))} m" : ""),
                style);
        }
#endif
    }
}
