using UnityEngine;
using UnityEngine.InputSystem;
using WaterWar.Gameplay.Movement;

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
        InputAction move, sprint, aim, jump;

        public Transform CameraTransform
        {
            get => cameraTransform;
            set => cameraTransform = value;
        }

        /// <summary>Nişan tuşu şu an basılı mı. Salt okunur; kamera zoom'u için (action'ı okuyucu yönetir).</summary>
        public bool IsAiming => aim != null && aim.IsPressed();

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
            move?.Enable();
            sprint?.Enable();
            aim?.Enable();
            jump?.Enable();
        }

        void OnDisable()
        {
            move?.Disable();
            sprint?.Disable();
            aim?.Disable();
            jump?.Disable();
            jumpLatch.Clear();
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
        }

        /// <summary>
        /// Girdiyi örnekle. Çağıran taraf (netcode ya da çevrimdışı <c>LocalPlayerMotor</c>) bunu
        /// tick başına tam bir kez çağırır: Jump son çağrıdan beri basıldı bilgisidir ve çağrıyla sıfırlanır.
        /// Bir basış en fazla bir kare geç iletilebilir; Yaw kameranın son LateUpdate'teki (bir kare eski) değeridir.
        /// Kamera bulunamazsa Yaw NaN olur (yön yok); <c>PlayerMovement.Step</c> bu durumda state.Yaw'ı korur.
        /// </summary>
        public MovementInput Sample()
        {
            return new MovementInput
            {
                Move = move != null ? move.ReadValue<Vector2>() : Vector2.zero,
                Sprint = sprint != null && sprint.IsPressed(),
                Aim = IsAiming,
                Jump = jumpLatch.Consume(),
                Yaw = ReadYaw(),
            };
        }

        /// <summary>Kameranın yatay açısı; kamera yoksa NaN (yön yok).</summary>
        float ReadYaw()
        {
            var cam = cameraTransform;
            if (cam == null && Camera.main != null)
                cam = Camera.main.transform;
            return cam != null ? cam.eulerAngles.y : float.NaN;
        }
    }
}
