using UnityEngine;
using WaterWar.Gameplay.Player;

namespace WaterWar.Client
{
    /// <summary>
    /// Yerel oyuncunun nişan girdisini (<c>MovementInput.Aim</c>) animasyon sürücüsüne iletir.
    /// Girdiyi örneklemez; <see cref="LocalPlayerMotor.LastMovementInput"/> değerini okur.
    /// Ağlı oyunda aynı işi sahip olunan karakter için netcode tarafı yapar.
    /// </summary>
    // Motor Update'te tick atar; bu bileşen LateUpdate'te okur ve sürücüden (sıra 0) önce çalışır.
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public class LocalPlayerAimAnimation : MonoBehaviour
    {
        [SerializeField] LocalPlayerMotor motor;
        [SerializeField] PlayerAnimationDriver driver;

        void Awake()
        {
            if (motor == null)
                motor = GetComponent<LocalPlayerMotor>();
            if (driver == null)
                driver = GetComponentInChildren<PlayerAnimationDriver>(true);
        }

        void LateUpdate()
        {
            if (motor != null && driver != null)
                driver.SetAiming(motor.LastMovementInput.Aim);
        }
    }
}
