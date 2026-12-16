namespace WaterWar.Gameplay.Weapons
{
    /// <summary>Bir <c>TryFire</c> çağrısının sonucu.</summary>
    public enum FireOutcome : byte
    {
        /// <summary>Ateş istenmedi (tuş bırakıldı ya da yaw/pitch geçersiz).</summary>
        NotRequested,

        /// <summary>Atış aralığı dolmadı.</summary>
        Cooldown,

        /// <summary>Hazne bir atışa yetmiyor.</summary>
        Empty,

        /// <summary>Ateş edildi.</summary>
        Fired,
    }

    /// <summary>Atış sonucu. Fired ise yeni mermi yaratılır.</summary>
    public struct FireResult
    {
        public FireOutcome Outcome;

        /// <summary>Atış gerçekleşti mi.</summary>
        public bool Fired => Outcome == FireOutcome.Fired;

        /// <summary>Harcanan su; Fired değilse 0.</summary>
        public int WaterSpent;

        /// <summary>Bu atışın sırası (TryFire öncesi sayaç değeri); <c>WeaponMath.ComputeSeed(playerId, ShotIndex)</c> ile tohum üretilir. Fired değilse 0.</summary>
        public uint ShotIndex;
    }
}
