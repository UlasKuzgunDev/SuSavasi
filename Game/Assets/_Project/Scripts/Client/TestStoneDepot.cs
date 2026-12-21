using UnityEngine;
using WaterWar.Gameplay.Base;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Client
{
    /// <summary>
    /// SADECE ÇEVRİMDIŞI DENEME: bir takımın taşını ve deposunu (G4, #25) 30 Hz'de çalıştırır.
    /// Ağ yok; gerçek oyunda karar sunucudadır (N3). Taş küpünün collider'ı isabet alır; depo küpü görsel, doluluğa göre alçalır.
    /// </summary>
    public class TestStoneDepot : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Tooltip("Takım kimliği. Ateş edenle aynıysa mermi taşın içinden geçer, depodan sadece kendi takımı doldurur.")]
        [SerializeField] int teamId = 0;
        [SerializeField] Renderer stoneRenderer;
        [Tooltip("Doluluğa göre yüksekliği değişen depo görseli (yerden başlayan küp; boyutu başlangıç yüksekliğidir).")]
        [SerializeField] Transform depotVisual;
        [SerializeField] Color stoneColor = new Color(0.2f, 0.8f, 0.3f);
        [SerializeField] Color brokenColor = new Color(0.15f, 0.15f, 0.15f);
        [SerializeField] Color depotColor = new Color(0.3f, 0.6f, 1f);
        [Tooltip("Boşsa StoneDepotSettings.Default kullanılır.")]
        [SerializeField] StoneDepotConfig stoneDepotConfig;
        [Tooltip("İsabette taş hasarı için. Boşsa WeaponSettings.Default kullanılır.")]
        [SerializeField] WeaponConfig weaponConfig;

        MaterialPropertyBlock block;
        Renderer depotRenderer;
        StoneDepotSettings settings;
        WeaponSettings weaponSettings;
        float tickAccumulator;
        float depotBaseHeight = 1f;
        Vector3 interactionPoint;
        int shownState = -1;

        public int TeamId => teamId;

        public StoneState Stone { get; private set; }

        public DepotState Depot { get; private set; }

        public bool IsBroken => StoneDepotMath.IsBroken(Stone);

        void Awake()
        {
            settings = StoneDepotSettings.Sanitize(stoneDepotConfig != null ? stoneDepotConfig.Settings : StoneDepotSettings.Default);
            weaponSettings = WeaponSettings.Sanitize(weaponConfig != null ? weaponConfig.Settings : WeaponSettings.Default);
            if (stoneRenderer == null)
                stoneRenderer = GetComponentInChildren<Renderer>();
            interactionPoint = transform.position;
            if (depotVisual != null)
            {
                // Menzil noktası Awake'te sabitlenir; doluluğa göre ölçeklenen görsel menzili kaydırmasın.
                interactionPoint = depotVisual.position;
                depotBaseHeight = depotVisual.localScale.y;
                depotRenderer = depotVisual.GetComponent<Renderer>();
            }
            block = new MaterialPropertyBlock();
            ResetBase();
        }

        /// <summary>Taşı ve depoyu başlangıç durumuna döndür (dolu depo, tam can).</summary>
        public void ResetBase()
        {
            Stone = StoneDepotMath.SpawnStone(settings);
            Depot = StoneDepotMath.SpawnDepot(settings);
            tickAccumulator = 0f;
            RefreshVisuals();
        }

        /// <summary>İsabet: rakip suyu taşa hasar verir, kendi takımınki vermez.</summary>
        public void ApplyHit(int attackerTeamId)
        {
            Stone = StoneDepotMath.ApplyHit(Stone, weaponSettings, attackerTeamId, teamId, settings);
        }

        /// <summary>Oyuncunun tüpünü bu depodan bir tick doldur; konum ile depo arası mesafe burada hesaplanır. Dönüş: aktarılan su.</summary>
        public int TryRefill(ref WeaponState tank, in WeaponSettings weapon, int playerTeamId, Vector3 playerPosition)
        {
            var depot = Depot;
            float distanceSqr = (playerPosition - interactionPoint).sqrMagnitude;
            int moved = StoneDepotMath.Refill(ref tank, ref depot, weapon, settings, teamId, playerTeamId, distanceSqr, true);
            Depot = depot;
            return moved;
        }

        void Update()
        {
            // Sabit 30 Hz adım; gerçek oyunda tick sunucudan gelir.
            tickAccumulator = Mathf.Min(tickAccumulator + Time.deltaTime, 0.25f);
            float step = 1f / StoneDepotSettings.TickRate;
            while (tickAccumulator >= step)
            {
                tickAccumulator -= step;
                Depot = StoneDepotMath.Tick(Depot, Stone, settings);
            }
            RefreshVisuals();
        }

        void RefreshVisuals()
        {
            if (depotVisual != null)
            {
                float height = depotBaseHeight * Mathf.Max(0.02f, StoneDepotMath.DepotFillNormalized(Depot, settings));
                var scale = depotVisual.localScale;
                scale.y = height;
                depotVisual.localScale = scale;
                var pos = depotVisual.localPosition;
                pos.y = height * 0.5f;
                depotVisual.localPosition = pos;
            }

            if (block != null && (stoneRenderer != null || depotRenderer != null))
            {
                bool broken = IsBroken;
                int state = broken ? 1 : 0;
                if (state == shownState)
                    return;
                shownState = state;
                SetColor(stoneRenderer, broken ? brokenColor : stoneColor);
                SetColor(depotRenderer, depotColor);
            }
        }

        void SetColor(Renderer target, Color color)
        {
            if (target == null)
                return;
            target.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            target.SetPropertyBlock(block);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        string Label()
        {
            string stone = IsBroken ? "BROKEN" : $"hp {Stone.Health}/{settings.StoneMaxHealth}";
            return $"team {teamId} stone {stone}\ndepot {Depot.Water}/{settings.DepotCapacity}";
        }

        void OnGUI()
        {
            var cam = Camera.main;
            if (cam == null)
                return;
            var screen = cam.WorldToScreenPoint(transform.position + Vector3.up * 2.2f);
            if (screen.z <= 0f)
                return;
            GUI.Label(new Rect(screen.x - 80f, Screen.height - screen.y - 30f, 200f, 60f), Label());
        }
#endif
    }
}
