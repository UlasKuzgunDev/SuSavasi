using UnityEngine;

namespace WaterWar.Gameplay.Player
{
    /// <summary>
    /// Model nesnesinin (görsel transform) üstüne konur. Kendi dünya konumunun kareler arası değişiminden
    /// yatay hızı ölçer, yumuşatır ve Animator'a verir. Kök nesneyi okumaz: kök 30 Hz tick'lerle ve
    /// reconcile'da sıçrar, görsel ise pürüzsüzdür. Ağdan, kameradan ve Client'tan bağımsızdır.
    /// <para>
    /// Animator Controller (AC_Player) beklentisi: <see cref="RunBlendParameter"/> 1D blend tree'yi (Idle=0, Run=1)
    /// sürer; <see cref="PlaybackSpeedParameter"/> blend tree state'inin Speed Multiplier parametresidir.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerAnimationDriver : MonoBehaviour
    {
        public const string RunBlendParameter = "RunBlend";
        public const string PlaybackSpeedParameter = "PlaybackSpeed";

        static readonly int RunBlendHash = Animator.StringToHash(RunBlendParameter);
        static readonly int PlaybackSpeedHash = Animator.StringToHash(PlaybackSpeedParameter);

        [Tooltip("Boşsa aynı nesnedeki Animator kullanılır.")]
        [SerializeField] Animator animator;

        [Tooltip("Hız yumuşatma zaman sabiti (sn). 0 ise yumuşatma yok.")]
        [SerializeField] float smoothingTime = 0.08f;

        [Tooltip("Run klibinin doğal hızı (m/s). Yürüme bundan yavaş, koşma hızlı oynar. Klip değişirse ayarla.")]
        [SerializeField] float referenceRunSpeed = 6f;

        [Tooltip("Bu hızda Run tam ağırlığa ulaşır (m/s).")]
        [SerializeField] float runBlendSpeed = 1.5f;

        [SerializeField] float minPlaybackSpeed = 0.5f;
        [SerializeField] float maxPlaybackSpeed = 1.5f;

        [Tooltip("Bundan hızlı ölçülen kare ışınlanma sayılır ve yok sayılır (m/s). Koşma hızının (7) yaklaşık 1,5 katı.")]
        [SerializeField] float maxPlausibleSpeed = 12f;

        Vector3 lastPosition;
        bool hasLastPosition;
        bool animatorUsable;

        /// <summary>Yumuşatılmış yatay hız (m/s).</summary>
        public float Speed { get; private set; }

        void Awake()
        {
            if (animator == null)
                animator = GetComponent<Animator>();

#if UNITY_SERVER
            // Headless sunucuda animasyon gerekmez; isabet kapsülle hesaplanır.
            if (animator != null)
                animator.enabled = false;
            enabled = false;
#else
            if (animator != null)
                animator.applyRootMotion = false;
#endif
        }

        void OnEnable()
        {
            animatorUsable = animator != null && animator.runtimeAnimatorController != null && animator.enabled;
            if (!animatorUsable)
                Debug.LogWarning($"PlayerAnimationDriver: Animator veya controller eksik/kapalı, animasyon çalışmayacak ({name}).", this);

            ResetTracking();
        }

        /// <summary>Hız ölçümünü sıfırla. Işınlanma veya yeniden doğma sonrası çağır.</summary>
        public void ResetTracking()
        {
            hasLastPosition = false;
            Speed = 0f;
            Apply();
        }

        void LateUpdate()
        {
            if (!animatorUsable)
                return;

            Vector3 position = transform.position;
            float deltaTime = Time.deltaTime;

            if (!hasLastPosition)
            {
                lastPosition = position;
                hasLastPosition = true;
                return;
            }

            if (deltaTime <= 0f)
                return;

            float measured = PlayerAnimationMath.PlanarSpeed(lastPosition, position, deltaTime);
            lastPosition = position;

            if (PlayerAnimationMath.IsTeleport(measured, maxPlausibleSpeed))
                return;

            Speed = PlayerAnimationMath.Smooth(Speed, measured, deltaTime, smoothingTime);
            Apply();
        }

        void Apply()
        {
            if (!animatorUsable)
                return;

            animator.SetFloat(RunBlendHash, PlayerAnimationMath.RunBlend(Speed, runBlendSpeed));
            animator.SetFloat(PlaybackSpeedHash, PlayerAnimationMath.PlaybackMultiplier(
                Speed, referenceRunSpeed, runBlendSpeed, minPlaybackSpeed, maxPlaybackSpeed));
        }
    }
}
