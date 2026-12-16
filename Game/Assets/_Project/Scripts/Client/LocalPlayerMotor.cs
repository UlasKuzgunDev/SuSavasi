using System;
using UnityEngine;
using WaterWar.Gameplay.Movement;
using WaterWar.Gameplay.Player;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Client
{
    /// <summary>
    /// Sadece çevrimdışı deneme için: <see cref="PlayerMovement.Step"/> sabit tick ile çağırır ve
    /// CharacterController'ı hareket ettirir. Netcode (N1) bu rolü üstlenince bu bileşen kullanılmaz.
    /// <para>
    /// Görsel yumuşatma: mantık 30 Hz tick ile ilerler; <c>visual</c> her karede önceki ve şimdiki tick pozu
    /// arasında accumulator/tick oranıyla interpole edilir. Görsel, kök nesnenin çocuğu olabilir; yerel ofseti korunur.
    /// </para>
    /// <para>Dışarıdan ışınlama (teleport) desteklenmez; sadece çevrimdışı deneme içindir.</para>
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerInputReader))]
    public class LocalPlayerMotor : MonoBehaviour
    {
        const int MaxTicksPerFrame = 5;
        const float MinTickInterval = 0.005f;

        [SerializeField] MovementConfig config;
        [SerializeField] float tickInterval = 1f / 30f;
        float TickInterval => Mathf.Max(MinTickInterval, tickInterval);
        [SerializeField] Transform visual;

        CharacterController controller;
        PlayerInputReader reader;
        MovementSettings settings;
        MovementState state;
        float accumulator;
        Vector3 previousPosition, currentPosition;
        Quaternion previousRotation, currentRotation;
        Vector3 visualLocalPosition;
        Quaternion visualLocalRotation;

        /// <summary>Son tick'te örneklenen hareket girdisi. Girdiyi sadece bu bileşen örnekler (latch'ler tek yerde tükensin); diğer bileşenler buradan okur.</summary>
        public MovementInput LastMovementInput { get; private set; }

        /// <summary>Son tick'te örneklenen silah girdisi (bkz. <see cref="LastMovementInput"/>).</summary>
        public WeaponInput LastWeaponInput { get; private set; }

        /// <summary>Her tick'in sonunda (hareket uygulandıktan sonra) tetiklenir; silah gibi tick'e bağlı bileşenler buna abone olur.</summary>
        public event Action Ticked;

        /// <summary>Iki tick arasındaki ilerleme (0..1); görsel interpolasyon için.</summary>
        public float TickAlpha => Mathf.Clamp01(accumulator / TickInterval);

        /// <summary>Tick süresi (sn).</summary>
        public float TickDelta => TickInterval;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            reader = GetComponent<PlayerInputReader>();

            if (config != null)
            {
                settings = config.Settings;
            }
            else
            {
                Debug.LogWarning("LocalPlayerMotor: MovementConfig atanmamış, varsayılan ayarlar kullanılıyor.", this);
                settings = MovementSettings.Default;
            }

            if (visual != null)
            {
                visualLocalPosition = visual.localPosition;
                visualLocalRotation = visual.localRotation;
            }
        }

        // Kamera Visual'ı izler; yoksa kök nesneyi.
        Transform FollowTransform => visual != null ? visual : transform;

        void OnEnable()
        {
            LocalPlayer.Set(FollowTransform, reader);
        }

        void OnDisable()
        {
            LocalPlayer.Clear(FollowTransform);
        }

        void Start()
        {
            state.Yaw = transform.eulerAngles.y;
            previousPosition = currentPosition = transform.position;
            previousRotation = currentRotation = transform.rotation;
        }

        void Update()
        {
            accumulator += Time.deltaTime;

            int ticks = 0;
            while (accumulator >= TickInterval && ticks < MaxTicksPerFrame)
            {
                Tick();
                accumulator -= TickInterval;
                ticks++;
            }

            // Takılmadan sonra birikmiş süreyi at; yoksa sonraki karelerde de yakalamaya çalışır.
            if (accumulator >= TickInterval)
                accumulator %= TickInterval;

            ApplyVisual();
        }

        void Tick()
        {
            var input = reader.Sample(out var weaponInput);
            LastMovementInput = input;
            LastWeaponInput = weaponInput;
            state = PlayerMovement.Step(state, input, settings, TickInterval);
            controller.Move(state.Velocity * TickInterval);
            state.IsGrounded = controller.isGrounded;
            transform.rotation = Quaternion.Euler(0f, state.Yaw, 0f);

            previousPosition = currentPosition;
            previousRotation = currentRotation;
            currentPosition = transform.position;
            currentRotation = transform.rotation;

            Ticked?.Invoke();
        }

        void ApplyVisual()
        {
            if (visual == null)
                return;

            float alpha = Mathf.Clamp01(accumulator / TickInterval);
            var position = Vector3.Lerp(previousPosition, currentPosition, alpha);
            var rotation = Quaternion.Slerp(previousRotation, currentRotation, alpha);
            visual.SetPositionAndRotation(position + rotation * visualLocalPosition, rotation * visualLocalRotation);
        }
    }
}
