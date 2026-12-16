using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using WaterWar.Gameplay.Player;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Client
{
    /// <summary>
    /// Omuz üstü kamera düzeneği: fareyle yaw/pitch'i hesapla, kamera hedefini döndür; nişanda nişan kamerasına geç.
    /// Yaw, Main Camera'dan (bu hedefi izler) okunur. Ağdan habersizdir; nişanı okuyucudan okur, sadece Look action'ına sahiptir.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class PlayerCameraRig : MonoBehaviour
    {
        const int NormalPriority = 10;
        const int AimPriority = 20;
        const int InactivePriority = 0;

        [SerializeField] CameraConfig config;
        [SerializeField] InputActionAsset actions;
        [Tooltip("LocalPlayer.Target'ın zeminden yüksekliği (m). Visual için 0.9, kök için 0. Pivot = hedef - bu + PivotHeight.")]
        [SerializeField] float followTargetHeight = 0.9f;
        [SerializeField] Transform cameraTarget;
        [SerializeField] CinemachineCamera normalCamera;
        [SerializeField] CinemachineCamera aimCamera;
        [Tooltip("Geçiş süresi buradan ayarlanır (DefaultBlend). Boşsa Main Camera'daki brain aranır.")]
        [SerializeField] CinemachineBrain brain;

        InputAction look;
        CinemachineThirdPersonFollow normalFollow, aimFollow;
        CameraSettings settings;
        CameraGeometrySettings geometry;
        LookAngles angles;
        bool warnedMissingTarget;
        Transform followTarget;
        PlayerInputReader inputReader;

        void Reset()
        {
#if UNITY_EDITOR
            actions = UnityEditor.AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
#endif
        }

        void Awake()
        {
            if (normalCamera != null)
                normalFollow = normalCamera.GetComponent<CinemachineThirdPersonFollow>();
            if (aimCamera != null)
                aimFollow = aimCamera.GetComponent<CinemachineThirdPersonFollow>();
            if (normalFollow == null || aimFollow == null)
                Debug.LogError("PlayerCameraRig: Kameralarda CinemachineThirdPersonFollow yok.", this);
        }

        void OnEnable()
        {
            look = actions != null ? actions.FindAction("Player/Look") : null;
            if (look == null)
                Debug.LogError("PlayerCameraRig: 'Player/Look' action'ı bulunamadı.", this);
            look?.Enable();

            if (brain == null && Camera.main != null)
                brain = Camera.main.GetComponent<CinemachineBrain>();

            angles = new LookAngles(0f, 10f);
            SetCursorLocked(true);

            LocalPlayer.Changed += Bind;
            Bind();
        }

        void OnDisable()
        {
            LocalPlayer.Changed -= Bind;
            followTarget = null;
            if (inputReader != null)
                inputReader.FireEnabled = true;
            inputReader = null;
            look?.Disable();
            SetCursorLocked(false);
        }

        void Start()
        {
            ApplySettings();
        }

        // Yerel oyuncu değişince hedefi ve okuyucuyu güncelle; yaw yeni hedefe hizalanır.
        void Bind()
        {
            var target = LocalPlayer.Target;
            inputReader = LocalPlayer.Reader;

            if (inputReader != null && inputReader.CameraTransform == null && Camera.main != null)
                inputReader.CameraTransform = Camera.main.transform;

            if (target != followTarget && target != null)
                angles = new LookAngles(target.eulerAngles.y, angles.Pitch);
            followTarget = target;
        }

        void LateUpdate()
        {
            if (followTarget == null)
            {
                if (!warnedMissingTarget && Time.timeSinceLevelLoad > 1f)
                {
                    warnedMissingTarget = true;
                    Debug.LogWarning("PlayerCameraRig: Bir saniyedir yerel oyuncu kaydedilmedi; kamera hareket etmiyor.", this);
                }
                return;
            }
            if (cameraTarget == null || normalCamera == null || aimCamera == null)
                return;

            HandleCursor();

            // İmleç kilitli değilken (Esc) tık ateş sayılmasın.
            if (inputReader != null)
                inputReader.FireEnabled = Cursor.lockState == CursorLockMode.Locked;

#if UNITY_EDITOR
            // Editörde asset düzenlemesi Play modda hemen yansısın; build'de sadece Start'ta uygulanır.
            if (config != null && (!config.Settings.Equals(settings) || !config.GeometrySettings.Equals(geometry)))
                ApplySettings();
#endif

            bool aiming = inputReader != null && inputReader.IsAiming;
            if (look != null && Cursor.lockState == CursorLockMode.Locked)
                angles = LookAngles.Apply(angles, look.ReadValue<Vector2>(), settings, geometry, aiming);

            var pivot = followTarget.position + Vector3.up * (geometry.PivotHeight - followTargetHeight);
            cameraTarget.SetPositionAndRotation(pivot, Quaternion.Euler(angles.Pitch, angles.Yaw, 0f));

            // Priority bir struct alanı; int'ten örtük çevrim değeri etkinleştirir.
            normalCamera.Priority = NormalPriority;
            aimCamera.Priority = aiming ? AimPriority : InactivePriority;
        }

        void ApplySettings()
        {
            settings = config != null ? config.Settings : CameraSettings.Default;
            geometry = config != null ? config.GeometrySettings : CameraGeometrySettings.Default;

            Apply(normalCamera, normalFollow, geometry.ShoulderOffset, geometry.Distance, settings.Fov);
            Apply(aimCamera, aimFollow, geometry.AimShoulderOffset, geometry.AimDistance, settings.AimFov);

            if (brain != null)
                brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, settings.AimBlendTime);
        }

        static void Apply(CinemachineCamera camera, CinemachineThirdPersonFollow follow, Vector3 shoulderOffset, float distance, float fov)
        {
            if (camera == null || follow == null)
                return;

            follow.ShoulderOffset = shoulderOffset;
            follow.CameraDistance = distance;
            var lens = camera.Lens;
            lens.FieldOfView = fov;
            camera.Lens = lens;
        }

        void HandleCursor()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                SetCursorLocked(false);
            else if (Cursor.lockState != CursorLockMode.Locked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                SetCursorLocked(true);
        }

        static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
