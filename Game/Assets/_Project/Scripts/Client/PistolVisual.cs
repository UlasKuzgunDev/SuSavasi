using Unity.Cinemachine;
using UnityEngine;

namespace WaterWar.Client
{
    /// <summary>SADECE GÖRSEL: tabancayı sağ ele takar, namluyu kamera yönüne çevirir. Mermi buradan değil <c>MuzzleOffset</c>'ten çıkar.</summary>
    [DefaultExecutionOrder(100)]
    public class PistolVisual : MonoBehaviour
    {
        [Tooltip("Humanoid karakterin Animator'ı (sağ el kemiği buradan alınır).")]
        [SerializeField] Animator animator;
        [Tooltip("Namlu ucundaki 'Muzzle' objesi; boşsa isimle aranır. Yerel +Z namlu yönüdür.")]
        [SerializeField] Transform muzzle;
        [Tooltip("Kabza pivotunun el kemiğine göre ek kayması (tabancanın yerel ekseninde).")]
        [SerializeField] Vector3 gripOffset;

        Vector3 barrelLocal = Vector3.forward;
        Transform hand;
        int lastEventFrame = -1;
        bool warned;

        /// <summary>Namlu ucunun dünya konumu (görsel).</summary>
        public Vector3 MuzzleWorld => muzzle != null ? muzzle.position : transform.position;

        /// <summary>
        /// Yerel barrelLocal yönünü dünyada aim yönüne çeviren dönüş; tabancanın yukarısı mümkün olduğunca dünya yukarısı kalır.
        /// Sıfır ya da geçersiz yönlerde ileri yön kullanılır; NaN üretmez.
        /// </summary>
        public static Quaternion AlignBarrel(Vector3 aim, Vector3 barrelLocal)
        {
            aim = Usable(aim) ? aim.normalized : Vector3.forward;
            barrelLocal = Usable(barrelLocal) ? barrelLocal.normalized : Vector3.forward;
            return Quaternion.LookRotation(aim, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(barrelLocal, Vector3.up));
        }

        static bool Usable(Vector3 v)
            => !float.IsNaN(v.x) && !float.IsInfinity(v.x) && !float.IsNaN(v.y) && !float.IsInfinity(v.y)
            && !float.IsNaN(v.z) && !float.IsInfinity(v.z) && v.sqrMagnitude > 1e-12f;

        void Awake()
        {
            if (muzzle == null)
            {
                foreach (var t in GetComponentsInChildren<Transform>(true))
                    if (t.name == "Muzzle")
                    {
                        muzzle = t;
                        break;
                    }
            }

            if (muzzle != null)
                barrelLocal = transform.InverseTransformDirection(muzzle.forward);
            else
                WarnOnce("Muzzle çocuğu bulunamadı; namlu +Z varsayıldı.");
        }

        // Kamera, Cinemachine güncellemesinden sonra okunsun ki namlu hızlı fare dönüşünde bir kare geç kalmasın.
        void OnEnable() => CinemachineCore.CameraUpdatedEvent.AddListener(OnCameraUpdated);

        void OnDisable() => CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCameraUpdated);

        void OnCameraUpdated(CinemachineBrain brain)
        {
            if (brain == null || brain.OutputCamera != Camera.main)
                return;
            lastEventFrame = Time.frameCount;
            Align();
        }

        /// <summary>Yedek hizalama gerekli mi: olay geçen kare de gelmediyse (brain yok ya da kapalı).</summary>
        public static bool NeedsFallbackAlign(int lastEventFrame, int frame) => lastEventFrame < frame - 1;

        // Olay her kare geliyorsa (brain sırası ne olursa olsun) burada tekrar hizalama.
        void LateUpdate()
        {
            if (NeedsFallbackAlign(lastEventFrame, Time.frameCount))
                Align();
        }

        void Align()
        {
            if (hand == null && animator != null)
                hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand == null)
            {
                WarnOnce("Animator ya da sağ el kemiği (Humanoid) bulunamadı; tabanca ele takılamıyor.");
                return;
            }

            var cam = Camera.main;
            var aim = cam != null ? cam.transform.forward : hand.forward;
            var rotation = AlignBarrel(aim, barrelLocal);
            transform.SetPositionAndRotation(hand.position + rotation * gripOffset, rotation);
        }

        void WarnOnce(string message)
        {
            if (warned)
                return;
            warned = true;
            Debug.LogWarning($"PistolVisual: {message}", this);
        }
    }
}
