using UnityEngine;
using UnityEngine.InputSystem;
using WaterWar.Gameplay.Movement;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Gameplay.Player
{
    /// <summary>
    /// Klavye/fare/gamepad girdisini <see cref="MovementInput"/> olarak ver (bkz. docs/decisions.md #15).
    /// Karakteri hareket ettirmez, Step'i çağırmaz, ağdan ve IsOwner'dan habersizdir.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerInputReader : MonoBehaviour
    {
        [SerializeField] InputActionAsset actions;
        [Tooltip("Yaw bu kameradan okunur. Boşsa Camera.main kullanılır.")]
        [SerializeField] Transform cameraTransform;

        readonly ButtonPressLatch jumpLatch = new ButtonPressLatch();
        readonly ButtonPressLatch fireLatch = new ButtonPressLatch();
        readonly FireGate fireGate = new FireGate();
        InputAction move, sprint, aim, jump, attack, interact;

        public Transform CameraTransform
        {
            get => cameraTransform;
            set => cameraTransform = value;
        }

        /// <summary>Nişan tuşu şu an basılı mı. Salt okunur; kamera zoom'u için (action'ı okuyucu yönetir).</summary>
        public bool IsAiming => aim != null && aim.IsPressed();

        /// <summary>
        /// Etkileşim tuşu (E) şu an basılı mı. Salt okunur, latch'siz; WeaponInput'a girmez (ağ yapısı değişmesin).
        /// Doldurma gibi "basılı tut" eylemleri için; tick başına bir kez oku.
        /// </summary>
        public bool InteractHeld => interact != null && interact.IsPressed();

        void Reset()
        {
#if UNITY_EDITOR
            actions = UnityEditor.AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
#endif
        }

        void OnEnable()
        {
            if (actions == null)
            {
                Debug.LogError("PlayerInputReader: InputActionAsset atanmamış.", this);
                return;
            }

            move = Find("Player/Move");
            sprint = Find("Player/Sprint");
            aim = Find("Player/Aim");
            jump = Find("Player/Jump");
            attack = Find("Player/Attack");
            interact = Find("Player/Interact");
            move?.Enable();
            sprint?.Enable();
            aim?.Enable();
            jump?.Enable();
            attack?.Enable();
            interact?.Enable();
        }

        void OnDisable()
        {
            move?.Disable();
            sprint?.Disable();
            aim?.Disable();
            jump?.Disable();
            attack?.Disable();
            interact?.Disable();
            jumpLatch.Clear();
            fireLatch.Clear();
            fireGate.Reset();
        }

        InputAction Find(string path)
        {
            var action = actions.FindAction(path);
            if (action == null)
                Debug.LogError($"PlayerInputReader: '{path}' action'ı bulunamadı.", this);
            return action;
        }

        void Update()
        {
            if (jump != null && jump.WasPressedThisFrame())
                jumpLatch.RegisterPress();
            if (!FireEnabled)
            {
                // Kapalıyken başlayan tık (ör. imleci kilitleyen) ateş sayılmaz.
                fireLatch.Clear();
                fireGate.Suppress();
            }
            else if (attack != null && attack.WasPressedThisFrame())
            {
                fireLatch.RegisterPress();
            }
        }

        /// <summary>
        /// Ateşi kapat (ör. imleç kilidi açıkken). False iken Fire hep false olur; kapalıyken başlayan tık, tuş bırakılana kadar ateş sayılmaz (<see cref="FireGate"/>).
        /// Varsayılan true; kamera/imleç kodu yönetir.
        /// </summary>
        public bool FireEnabled { get; set; } = true;

        /// <summary>
        /// Hareket ve silah girdisini tek çağrıyla örnekle (#15, #18); tick başına bir kez çağır.
        /// Jump ve kısa Fire tıkı son çağrıdan beri basıldı bilgisidir ve çağrıyla sıfırlanır.
        /// Yaw/Pitch kameradan okunur (Pitch işaretli, negatif = yukarı); kamera yoksa ikisi NaN olur.
        /// </summary>
        public MovementInput Sample(out WeaponInput weapon)
        {
            bool latchedFire = fireLatch.Consume();
            bool pressed = attack != null && attack.IsPressed();
            ReadCameraAngles(out float yaw, out float pitch);

            weapon = new WeaponInput
            {
                Fire = fireGate.Allow(FireEnabled, pressed, latchedFire),
                Pitch = pitch,
            };

            return new MovementInput
            {
                Move = move != null ? move.ReadValue<Vector2>() : Vector2.zero,
                Sprint = sprint != null && sprint.IsPressed(),
                Aim = IsAiming,
                Jump = jumpLatch.Consume(),
                Yaw = yaw,
            };
        }

        /// <summary>
        /// Sadece hareket girdisi; silah girdisini atar ve Fire latch'ini yine tüketir.
        /// ESKİ imza: netcode N2'de <see cref="Sample(out WeaponInput)"/> aşırı yüklemesine geçer, sonra bu sarmalayıcı kalkabilir.
        /// </summary>
        public MovementInput Sample()
        {
            return Sample(out _);
        }

        /// <summary>Kameranın yatay (yaw) ve işaretli dikey (pitch, negatif = yukarı) açısı; kamera yoksa ikisi de NaN.</summary>
        void ReadCameraAngles(out float yaw, out float pitch)
        {
            var cam = cameraTransform;
            if (cam == null && Camera.main != null)
                cam = Camera.main.transform;

            if (cam == null)
            {
                yaw = float.NaN;
                pitch = float.NaN;
                return;
            }

            var euler = cam.eulerAngles;
            yaw = euler.y;
            pitch = euler.x > 180f ? euler.x - 360f : euler.x;
        }
    }
}
