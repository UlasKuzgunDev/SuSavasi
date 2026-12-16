using System;
using UnityEngine;

namespace WaterWar.Gameplay.Player
{
    /// <summary>
    /// Yerel oyuncunun buluşma noktası. Netcode, sahibi olduğu karakter client'ta oluşunca <see cref="Set"/>,
    /// yok olunca <see cref="Clear"/> çağırır; çevrimdışı <c>LocalPlayerMotor</c> aynısını yapar.
    /// Client kodu (kamera) <see cref="Changed"/> olayını dinler. Ağ kodu içermez.
    /// </summary>
    public static class LocalPlayer
    {
        public static Transform Target { get; private set; }
        public static PlayerInputReader Reader { get; private set; }

        public static event Action Changed;

        static bool registered;

        /// <summary>Yerel oyuncuyu kaydet. <paramref name="target"/> null ise kaydı temizler.</summary>
        public static void Set(Transform target, PlayerInputReader reader)
        {
            if (target == null)
            {
                ClearAll();
                return;
            }

            Target = target;
            Reader = reader;
            registered = true;
            Changed?.Invoke();
        }

        /// <summary>Kayıtlı hedef <paramref name="target"/> ise ya da zaten yok edilmişse temizle; eski bir despawn yeni kaydı silmesin.</summary>
        public static void Clear(Transform target)
        {
            if (!registered)
                return;
            if (Target != null && Target != target)
                return;

            ClearAll();
        }

        static void ClearAll()
        {
            Target = null;
            Reader = null;
            registered = false;
            Changed?.Invoke();
        }

        // Domain reload kapalıyken statik durum Play'ler arasında kalır; başlangıçta sıfırla.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetState()
        {
            Target = null;
            Reader = null;
            registered = false;
            Changed = null;
        }
    }
}
