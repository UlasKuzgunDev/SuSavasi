using System;

namespace WaterWar.Gameplay.Movement
{
    public static class PlayerMovement
    {
        /// <summary>
        /// Bir tick'lik hareketi hesapla. Saf ve deterministiktir: aynı girdi aynı sonucu verir.
        /// <para>
        /// deltaTime sabit ağ tick aralığıdır (client ve sunucuda aynı değer). Time.deltaTime verme;
        /// client'tan gelen değer verme (hız hilesi olur).
        /// </para>
        /// <para>
        /// Çağıran taraf her çağrıda (prediction replay ve reconcile tick'leri dahil)
        /// result.Velocity * deltaTime değerini CharacterController.Move ile uygular,
        /// sonra gerçek IsGrounded değerini sonuca yazıp bir sonraki Step'e verir.
        /// </para>
        /// <para>
        /// Girdi güvenilmezdir; Step temizler: NaN/Infinity sıfırlanır, Move uzunluğu en fazla 1'e kırpılır.
        /// Sonuçtaki Yaw, temizlenmiş input.Yaw değerinin [0, 360) aralığına normalize halidir.
        /// Nişan alırken koşma iptali burada uygulanır; çağıran taraf uygulamaz.
        /// </para>
        /// <para>
        /// Ayarlar da temizlenir: AirControl 0..1, AimSpeedMultiplier 0..1 aralığına kırpılır, negatif değerler 0 sayılır.
        /// InstantAcceleration false ise hızlanma ve yavaşlama için aynı Acceleration kullanılır.
        /// </para>
        /// </summary>
        public static MovementState Step(MovementState state, MovementInput input, in MovementSettings settings, float deltaTime)
        {
            throw new NotImplementedException();
        }
    }
}
