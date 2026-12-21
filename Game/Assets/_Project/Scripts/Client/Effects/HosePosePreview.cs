#if UNITY_EDITOR
using UnityEngine;
using WaterWar.Gameplay.Player;

namespace WaterWar.Client.Effects
{
    /// <summary>
    /// Preview only (hose test scene, editor only). Not gameplay code: lock the Animator to a fixed pose (Idle, Run or Aim).
    /// </summary>
    public class HosePosePreview : MonoBehaviour
    {
        public enum Pose { Idle, Run, Aim }

        [SerializeField] Pose pose;
        [SerializeField] Animator animator;

        void Start() => Apply();

        /// <summary>Set the Animator parameters of the chosen pose. Also called from edit-mode capture tools.</summary>
        public void Apply()
        {
            if (animator == null)
                animator = GetComponentInChildren<Animator>();
            if (animator == null)
                return;

            animator.SetFloat(PlayerAnimationDriver.RunBlendParameter, pose == Pose.Run ? 1f : 0f);
            animator.SetFloat(PlayerAnimationDriver.PlaybackSpeedParameter, 1f);
            int aimLayer = animator.GetLayerIndex(PlayerAnimationDriver.AimLayerName);
            if (aimLayer >= 0)
                animator.SetLayerWeight(aimLayer, pose == Pose.Aim ? 1f : 0f);
        }
    }
}
#endif
