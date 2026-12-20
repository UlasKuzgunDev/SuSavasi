using System;

namespace WaterWar.Gameplay.Health
{
    /// <summary>Bir hastalık evresinin ayarı. Evreler ıslaklığa göre seçilir; liste HealthSettings.Stages içindedir.</summary>
    [Serializable]
    public struct SicknessStage
    {
        /// <summary>Gösterim adı (HUD). Mantık adı kullanmaz, indeks kullanır.</summary>
        public string Name;

        /// <summary>Bu evrenin başladığı en düşük ıslaklık (tam sayı, dahil). İlk evrede 0.</summary>
        public int MinWetness;

        /// <summary>Saniyedeki can kaybı (tam sayı). 0 = hastalık yok.</summary>
        public int DamagePerSecond;

        /// <summary>Hastalığın canı indirebileceği alt sınır. Can zaten altındaysa hastalık hiçbir şey yapmaz.</summary>
        public int HealthFloor;

        /// <summary>Son isabetten kaç (tam) saniye sonra ıslaklık boşalmaya başlar.</summary>
        public int DryDelaySeconds;
    }
}
