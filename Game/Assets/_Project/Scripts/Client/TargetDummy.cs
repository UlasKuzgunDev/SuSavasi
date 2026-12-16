using UnityEngine;

namespace WaterWar.Client
{
    /// <summary>
    /// SADECE ÇEVRİMDIŞI DENEME: isabet alan su miktarını sayar ve isabette renk değiştirir. Oynanış kodu değildir
    /// (ıslaklık G3, taş hasarı G4). Ağ yok; karar sunucudadır.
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

        MaterialPropertyBlock block;
        float flashTimer;

        public int TeamId => teamId;

        /// <summary>Alınan toplam su (birim).</summary>
        public int TotalWater { get; private set; }

        /// <summary>İsabet sayısı.</summary>
        public int HitCount { get; private set; }

        void Awake()
        {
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

        public void ResetCounters()
        {
            TotalWater = 0;
            HitCount = 0;
        }

        void Update()
        {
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
        void OnGUI()
        {
            var cam = Camera.main;
            if (cam == null)
                return;
            var screen = cam.WorldToScreenPoint(transform.position + Vector3.up * 1.4f);
            if (screen.z <= 0f)
                return;
            GUI.Label(new Rect(screen.x - 50f, Screen.height - screen.y - 20f, 120f, 40f), $"team {teamId}\nwater {TotalWater} ({HitCount})");
        }
#endif
    }
}
