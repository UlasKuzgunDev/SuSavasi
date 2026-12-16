using UnityEngine;
using UnityEngine.InputSystem;

namespace WaterWar.Gameplay.Player
{
    /// <summary>
    /// Geçici; G1 kamera görevinde Cinemachine ile değiştir.
    /// Omuz üstü takip kamerası: fare ile yaw/pitch, imleci kilitler (Escape bırakır, tıklama tekrar kilitler).
    /// </summary>
    public class SimpleOrbitCamera : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] InputActionAsset actions;
        [SerializeField] float sensitivity = 0.1f;
        [SerializeField] float minPitch = -40f;
        [SerializeField] float maxPitch = 70f;
        [Tooltip("x = sağ, y = yukarı (hedefin merkezinden; Visual merkezi ~0.9 m, pivot baş hizası), z = hedefin arkasındaki mesafe.")]
        [SerializeField] Vector3 shoulderOffset = new Vector3(0.6f, 0.7f, 3.5f);

        InputAction look;
        float yaw, pitch = 10f;

        void Reset()
        {
#if UNITY_EDITOR
            actions = UnityEditor.AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
#endif
        }

        void OnEnable()
        {
            look = actions != null ? actions.FindAction("Player/Look") : null;
            if (look == null)
                Debug.LogError("SimpleOrbitCamera: 'Player/Look' action'ı bulunamadı.", this);
            look?.Enable();
            yaw = transform.eulerAngles.y;
            SetCursorLocked(true);
        }

        void OnDisable()
        {
            look?.Disable();
            SetCursorLocked(false);
        }

        void LateUpdate()
        {
            if (target == null)
                return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                SetCursorLocked(false);
            else if (Cursor.lockState != CursorLockMode.Locked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                SetCursorLocked(true);

            if (look != null && Cursor.lockState == CursorLockMode.Locked)
            {
                var delta = look.ReadValue<Vector2>();
                yaw += delta.x * sensitivity;
                pitch = Mathf.Clamp(pitch - delta.y * sensitivity, minPitch, maxPitch);
            }

            var rotation = Quaternion.Euler(pitch, yaw, 0f);
            var pivot = target.position + Vector3.up * shoulderOffset.y;
            var position = pivot + rotation * new Vector3(shoulderOffset.x, 0f, -shoulderOffset.z);
            transform.SetPositionAndRotation(position, rotation);
        }

        static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
