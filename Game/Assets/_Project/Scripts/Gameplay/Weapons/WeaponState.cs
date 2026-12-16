using System;

namespace WaterWar.Gameplay.Weapons
{
    /// <summary>
    /// Silah durumu (saf struct; reconcile'a girer). <c>default</c> = boş hazne, ateşe hazır:
    /// maç başında hazne boştur, ölünce su korunur ve yeniden doğuşta durum sıfırlanmaz (bkz. #18).
    /// </summary>
    [Serializable]
    public struct WeaponState
    {
        /// <summary>Haznedeki su (tam sayı birim, 0..Capacity).</summary>
        public int Water;

        /// <summary>Bir sonraki atışa kalan tick. Atışta FireIntervalTicks'e kurulur, her TryFire çağrısında 1 azalır; 0 iken ateş edilebilir.</summary>
        public int CooldownTicks;

        /// <summary>Şimdiye kadar atılan atış sayısı (saçılma tohumu ve görsel tekrar anahtarı). Taşarsa başa döner.</summary>
        public uint ShotIndex;
    }
}
