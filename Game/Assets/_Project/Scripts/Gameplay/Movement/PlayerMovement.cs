using UnityEngine;

namespace WaterWar.Gameplay.Movement
{
    public static class PlayerMovement
    {
        /// <summary>
        /// Bir tick'lik hareketi hesapla. Saf ve deterministiktir: aynı girdi aynı sonucu verir.
        /// <para>
        /// deltaTime sabit ağ tick aralığıdır (client ve sunucuda aynı değer). Time.deltaTime verme;
        /// client'tan gelen değer verme (hız hilesi olur). deltaTime sıfır, negatif, NaN ya da Infinity ise
        /// state değiştirilmeden döndürülür.
        /// </para>
        /// <para>
        /// Çağıran taraf her çağrıda (prediction replay ve reconcile tick'leri dahil)
        /// result.Velocity * deltaTime değerini CharacterController.Move ile uygular,
        /// sonra gerçek IsGrounded değerini sonuca yazıp bir sonraki Step'e verir.
        /// </para>
        /// <para>
        /// Girdi güvenilmezdir; Step temizler: Move içinde NaN/Infinity varsa Move sıfırlanır, Move uzunluğu en fazla 1'e kırpılır.
        /// input.Yaw NaN/Infinity ise state.Yaw kullanılır (o da geçersizse 0).
        /// Sonuçtaki Yaw, temizlenmiş yaw değerinin [0, 360) aralığına normalize halidir.
        /// Zıplama sadece state.IsGrounded true iken başlar; havadaki Jump yok sayılır.
        /// state.Velocity içinde NaN/Infinity varsa sıfır sayılır.
        /// Sonuç aynı platformda birebir aynıdır; Mathf.Sin/Cos Windows client ile Linux sunucu arasında ~1 ulp fark edebilir.
        /// Netcode reconcile karşılaştırmasında eşitlik değil tolerans kullanmalıdır.
        /// Nişan alırken koşma iptali burada uygulanır; çağıran taraf uygulamaz.
        /// </para>
        /// <para>
        /// Ayarlar da temizlenir: AirControl 0..1, AimSpeedMultiplier 0..1 aralığına kırpılır, negatif değerler 0 sayılır.
        /// InstantAcceleration false ise hızlanma ve yavaşlama için aynı Acceleration kullanılır.
        /// </para>
        /// </summary>
        public static MovementState Step(MovementState state, MovementInput input, in MovementSettings settings, float deltaTime)
        {
            if (!IsFinite(deltaTime) || deltaTime <= 0f)
                return state;

            var s = SanitizeSettings(settings);

            if (!IsFinite(state.Velocity.x) || !IsFinite(state.Velocity.y) || !IsFinite(state.Velocity.z))
                state.Velocity = Vector3.zero;

            var move = input.Move;
            if (!IsFinite(move.x) || !IsFinite(move.y))
                move = Vector2.zero;
            else if (move.sqrMagnitude > 1f)
                move = move.normalized;

            float yaw = IsFinite(input.Yaw) ? input.Yaw : (IsFinite(state.Yaw) ? state.Yaw : 0f);
            yaw = NormalizeYaw(yaw);

            float speed = input.Aim ? s.WalkSpeed * s.AimSpeedMultiplier
                : input.Sprint ? s.SprintSpeed
                : s.WalkSpeed;

            float rad = yaw * Mathf.Deg2Rad;
            float sin = Mathf.Sin(rad);
            float cos = Mathf.Cos(rad);
            var desired = new Vector2(
                (cos * move.x + sin * move.y) * speed,
                (-sin * move.x + cos * move.y) * speed);

            var current = new Vector2(state.Velocity.x, state.Velocity.z);
            Vector2 horizontal;
            if (state.IsGrounded)
            {
                horizontal = s.InstantAcceleration
                    ? desired
                    : Vector2.MoveTowards(current, desired, s.Acceleration * deltaTime);
            }
            else
            {
                // Karışım tick başınadır, deltaTime ile ölçeklenmez; sabit tick hızı varsayılır.
                horizontal = s.InstantAcceleration
                    ? Vector2.Lerp(current, desired, s.AirControl)
                    : Vector2.MoveTowards(current, desired, s.Acceleration * s.AirControl * deltaTime);
            }

            float vy;
            if (state.IsGrounded)
            {
                float jumpSquared = 2f * s.Gravity * s.JumpHeight;
                vy = input.Jump && jumpSquared > 0f
                    ? Mathf.Sqrt(jumpSquared)
                    : -s.GroundedStickVelocity;
            }
            else
            {
                vy = state.Velocity.y - s.Gravity * deltaTime;
            }

            if (!IsFinite(horizontal.x) || !IsFinite(horizontal.y) || !IsFinite(vy))
                return state;

            return new MovementState
            {
                Velocity = new Vector3(horizontal.x, vy, horizontal.y),
                Yaw = yaw,
                IsGrounded = state.IsGrounded,
            };
        }

        static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        static float Positive(float value) => IsFinite(value) && value > 0f ? value : 0f;

        static MovementSettings SanitizeSettings(in MovementSettings raw)
        {
            return new MovementSettings
            {
                WalkSpeed = Positive(raw.WalkSpeed),
                SprintSpeed = Positive(raw.SprintSpeed),
                AimSpeedMultiplier = Mathf.Min(Positive(raw.AimSpeedMultiplier), 1f),
                JumpHeight = Positive(raw.JumpHeight),
                Gravity = Positive(raw.Gravity),
                Acceleration = Positive(raw.Acceleration),
                InstantAcceleration = raw.InstantAcceleration,
                GroundedStickVelocity = Positive(raw.GroundedStickVelocity),
                AirControl = Mathf.Min(Positive(raw.AirControl), 1f),
            };
        }

        static float NormalizeYaw(float yaw)
        {
            float result = yaw % 360f;
            if (result < 0f) result += 360f;
            // -1e-7 gibi değerlerde toplamın 360'a yuvarlanmasına karşı 0'a çek; -0'ı da +0 yap.
            return result >= 360f || result == 0f ? 0f : result;
        }
    }
}
