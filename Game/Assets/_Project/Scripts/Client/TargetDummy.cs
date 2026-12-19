using UnityEngine;
using WaterWar.Gameplay.Health;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Client
{
    /// <summary>
    /// SADECE ÇEVRİMDIŞI DENEME: isabet alan su miktarını sayar, isabette renk değiştirir ve G3 can/ıslaklık/hastalık
    /// mantığını (HealthMath) 30 Hz'de çalıştırır. Ağ yok; gerçek oyunda karar sunucudadır.
    /// </summary>
    public class TargetDummy : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Tooltip("Takım kimliği. Ateş edenle aynıysa mermi içinden geçer (GDD: takım arkadaşı etkilenmez).")]
        [SerializeField] int teamId = 1;
        [SerializeField] Renderer targetRenderer;
        [SerializeField] Color idleColor = new Color(0.85f, 0.85f, 0.85f);
        [SerializeField] Color hitColor = new Color(0.2f, 0.6f, 1f);
        [SerializeField] float flashSeconds = 0.15f;
        [Tooltip("Boşsa HealthSettings.Default kullanılır.")]
        [SerializeField] HealthConfig healthConfig;
        [Tooltip("İsabette hasar/ıslaklık hesabı için. Boşsa WeaponSettings.Default kullanılır.")]
        [SerializeField] WeaponConfig weaponConfig;

        MaterialPropertyBlock block;
        float flashTimer;
        HealthSettings healthSettings;
        WeaponSettings weaponSettings;
        float tickAccumulator;

        public int TeamId => teamId;

        /// <summary>Alınan toplam su (birim).</summary>
        public int TotalWater { get; private set; }

        /// <summary>İsabet sayısı.</summary>
        public int HitCount { get; private set; }

        /// <summary>Güncel can/ıslaklık durumu.</summary>
        public HealthState Vitals { get; private set; }

        public bool IsDead => HealthMath.IsDead(Vitals);

        void Awake()
        {
            healthSettings = HealthSettings.Sanitize(healthConfig != null ? healthConfig.Settings : HealthSettings.Default);
            weaponSettings = WeaponSettings.Sanitize(weaponConfig != null ? weaponConfig.Settings : WeaponSettings.Default);
            Vitals = HealthMath.Spawn(healthSettings);
            if (targetRenderer == null)
                targetRenderer = GetComponentInChildren<Renderer>();
            block = new MaterialPropertyBlock();
            SetColor(idleColor);
        }

        /// <summary>İsabeti kaydet.</summary>
        public void ReceiveWater(int amount)
        {
            TotalWater += Mathf.Max(0, amount);
            HitCount++;
            flashTimer = flashSeconds;
            SetColor(hitColor);
        }

        /// <summary>Rakip isabetinin can ve ıslaklık etkisi. Takım arkadaşı etkilenmez.</summary>
        public void ApplyHit(int attackerTeamId)
        {
            Vitals = HealthMath.ApplyHit(Vitals, weaponSettings, attackerTeamId, teamId, healthSettings);
        }

        public void ResetCounters()
        {
            TotalWater = 0;
            HitCount = 0;
            Vitals = HealthMath.Spawn(healthSettings);
        }

        void Update()
        {
            // Sabit 30 Hz adım; gerçek oyunda tick sunucudan gelir.
            tickAccumulator = Mathf.Min(tickAccumulator + Time.deltaTime, 0.25f);
            float step = 1f / HealthSettings.TickRate;
            while (tickAccumulator >= step)
            {
                tickAccumulator -= step;
                Vitals = HealthMath.Tick(Vitals, healthSettings);
            }

            if (flashTimer <= 0f)
                return;
            flashTimer -= Time.deltaTime;
            if (flashTimer <= 0f)
                SetColor(idleColor);
        }

        void SetColor(Color color)
        {
            if (targetRenderer == null)
                return;
            targetRenderer.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            targetRenderer.SetPropertyBlock(block);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        string Label()
        {
            string head = $"team {teamId}\nwater {TotalWater} ({HitCount})";
            if (IsDead)
                return head + "\nDEAD";
            return head + $"\nhp {HealthMath.Health(Vitals)}  wet {Mathf.RoundToInt(HealthMath.WetnessExact(Vitals))}\n{HealthMath.StageName(Vitals, healthSettings)}";
        }

        void OnGUI()
        {
            var cam = Camera.main;
            if (cam == null)
                return;
            var screen = cam.WorldToScreenPoint(transform.position + Vector3.up * 1.4f);
            if (screen.z <= 0f)
                return;
            GUI.Label(new Rect(screen.x - 60f, Screen.height - screen.y - 40f, 140f, 80f), Label());
        }
#endif
    }
}
