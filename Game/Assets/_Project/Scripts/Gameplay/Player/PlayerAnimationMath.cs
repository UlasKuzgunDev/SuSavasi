using UnityEngine;

namespace WaterWar.Gameplay.Player
{
    /// <summary>
    /// <see cref="PlayerAnimationDriver"/> için saf hesaplar. Unity sahnesi, zaman ve Animator kullanmaz.
    /// </summary>
    public static class PlayerAnimationMath
    {
        /// <summary>İki konum arasındaki yatay (XZ) hız (m/s). <paramref name="deltaTime"/> sıfır veya negatifse 0 döner.</summary>
        public static float PlanarSpeed(Vector3 previous, Vector3 current, float deltaTime)
        {
            if (deltaTime <= 0f)
                return 0f;

            float dx = current.x - previous.x;
            float dz = current.z - previous.z;
            return Mathf.Sqrt(dx * dx + dz * dz) / deltaTime;
        }

        /// <summary>Hız, geçerli aralığın dışındaysa (ışınlanma, NaN) true döner; o kare ölçüme katılmaz.</summary>
        public static bool IsTeleport(float speed, float maxPlausibleSpeed)
        {
            return float.IsNaN(speed) || float.IsInfinity(speed) || speed > maxPlausibleSpeed;
        }

        /// <summary>Üstel yumuşatma; kare hızından bağımsızdır. <paramref name="timeConstant"/> sıfır veya negatifse hedefe atlar.</summary>
        public static float Smooth(float current, float target, float deltaTime, float timeConstant)
        {
            if (timeConstant <= 0f)
                return target;
            if (deltaTime <= 0f)
                return current;

            float t = 1f - Mathf.Exp(-deltaTime / timeConstant);
            return current + (target - current) * t;
        }

        /// <summary>Idle (0) ile Run (1) arası harman ağırlığı: hız <paramref name="runBlendSpeed"/> değerine ulaşınca 1.</summary>
        public static float RunBlend(float speed, float runBlendSpeed)
        {
            if (runBlendSpeed <= 0f)
                return speed > 0f ? 1f : 0f;
            return Mathf.Clamp01(speed / runBlendSpeed);
        }

        /// <summary>
        /// Run kliplerinin oynatma hızı çarpanı. Run ağırlığıyla Idle'ın 1 çarpanı arasında harmanlanır;
        /// böylece duran karakterin Idle'ı yavaşlamaz. Sonuç [minMultiplier, maxMultiplier] aralığına sıkıştırılır.
        /// </summary>
        public static float PlaybackMultiplier(float speed, float referenceRunSpeed, float runBlendSpeed,
            float minMultiplier, float maxMultiplier)
        {
            if (referenceRunSpeed <= 0f)
                return 1f;

            float runMultiplier = Mathf.Clamp(speed / referenceRunSpeed, minMultiplier, maxMultiplier);
            return Mathf.Lerp(1f, runMultiplier, RunBlend(speed, runBlendSpeed));
        }

        /// <summary>
        /// Nişan katmanı ağırlığını hedefe doğru doğrusal ilerletir (0..1). <paramref name="blendTime"/> 0 → 1 geçiş süresidir (sn);
        /// sıfır veya negatifse hedefe atlar. Negatif/NaN deltaTime ağırlığı değiştirmez.
        /// </summary>
        public static float AimWeightStep(float current, bool aiming, float deltaTime, float blendTime)
        {
            float target = aiming ? 1f : 0f;
            current = float.IsNaN(current) ? 0f : Mathf.Clamp01(current);

            if (blendTime <= 0f)
                return target;
            if (float.IsNaN(deltaTime) || deltaTime <= 0f)
                return current;

            return Mathf.MoveTowards(current, target, deltaTime / blendTime);
        }
    }
}
