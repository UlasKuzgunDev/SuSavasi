#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;
using WaterWar.Gameplay.Health;

namespace WaterWar.Client.Hud
{
    /// <summary>
    /// SADECE ÖNİZLEME (çevrimdışı test sahnesi). Oynanış kodu değildir: ağ yok, hasar yok.
    /// PlayerHud'ı sahte değerlerle sürer.
    /// </summary>
    public class HudPreview : MonoBehaviour
    {
        public enum RespawnMode
        {
            None,
            Countdown,
            CannotRespawn
        }

        [SerializeField] PlayerHud hud;

        [Header("Health")]
        [SerializeField] float maxHealth = 100f;
        [SerializeField, Range(0f, 100f)] float health = 100f;

        [Header("Wetness")]
        [SerializeField, Range(0f, 1f)] float wetness = 0.3f;

        [Header("Water")]
        [SerializeField] int maxWater = 30;
        [SerializeField] int water = 12;

        [Header("Respawn")]
        [SerializeField] RespawnMode respawnMode = RespawnMode.None;
        [SerializeField] float countdownStart = 5f;

        [Header("Animation")]
        [SerializeField] bool animate = true;
        [SerializeField] float animationSpeed = 0.15f;

        static readonly string[] SampleNames = { "Pembe", "Yeşil", "Sarı", "Mavi", "Turuncu" };
        static readonly Color[] SampleColors =
        {
            new Color(1f, 0.4f, 0.7f), new Color(0.3f, 0.85f, 0.3f), new Color(1f, 0.9f, 0.2f),
            new Color(0.3f, 0.55f, 1f), new Color(1f, 0.6f, 0.15f)
        };

        float countdown;
        RespawnMode lastMode;
        HealthSettings settings;
        float[] thresholds;

        void Awake()
        {
            settings = HealthSettings.Default;
            thresholds = new float[settings.Stages.Length - 1];
            for (int i = 0; i < thresholds.Length; i++)
                thresholds[i] = settings.Stages[i + 1].MinWetness / (float)settings.MaxWetness;
        }

        void Update()
        {
            if (hud == null)
                return;

            if (animate)
            {
                float t = Mathf.PingPong(Time.time * animationSpeed, 1f);
                wetness = t;
                health = maxHealth * (1f - 0.6f * Mathf.PingPong(Time.time * animationSpeed * 0.5f, 1f));
                water = Mathf.RoundToInt(maxWater * Mathf.PingPong(Time.time * animationSpeed * 0.7f, 1f));
            }

            if (respawnMode != lastMode)
            {
                lastMode = respawnMode;
                countdown = countdownStart;
            }

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit3Key.wasPressedThisFrame)
                    StepStage();
                if (kb.digit4Key.wasPressedThisFrame)
                    animate = !animate;
                if (kb.digit1Key.wasPressedThisFrame)
                    FireAlert(Random.Range(0, SampleNames.Length));
                if (kb.digit2Key.wasPressedThisFrame)
                    for (int i = 0; i < SampleNames.Length; i++)
                        FireAlert(i);
            }

            hud.SetHealth(health, maxHealth);
            hud.SetStageThresholds(thresholds);
            hud.SetWetness(wetness);
            var state = CurrentState();
            hud.SetSicknessStage(HealthMath.StageIndex(state, settings), HealthMath.StageName(state, settings));
            hud.SetWater(water, maxWater);

            switch (respawnMode)
            {
                case RespawnMode.Countdown:
                    countdown -= Time.deltaTime;
                    if (countdown < 0f)
                        countdown = countdownStart;
                    hud.ShowRespawnCountdown(countdown);
                    break;
                case RespawnMode.CannotRespawn:
                    hud.ShowCannotRespawn();
                    break;
                default:
                    hud.HideRespawn();
                    break;
            }
        }

        HealthState CurrentState()
        {
            return new HealthState { WetnessUnits = Mathf.RoundToInt(wetness * settings.MaxWetness * HealthSettings.TickRate) };
        }

        // Stop the animation and jump to the start of the next stage; wrap to healthy.
        void StepStage()
        {
            animate = false;
            int next = (HealthMath.StageIndex(CurrentState(), settings) + 1) % settings.Stages.Length;
            wetness = settings.Stages[next].MinWetness / (float)settings.MaxWetness;
        }

        void FireAlert(int index)
        {
            hud.ShowStoneBroken(SampleNames[index], SampleColors[index]);
        }

        void OnGUI()
        {
            GUI.Box(new Rect(10, 10, 330, 110), "HUD test");
            GUI.Label(new Rect(20, 34, 310, 22), "1: stone alert (random team)");
            GUI.Label(new Rect(20, 54, 310, 22), "2: five alerts at once");
            GUI.Label(new Rect(20, 74, 310, 22), "3: next sickness stage");
            GUI.Label(new Rect(20, 94, 310, 22), "4: toggle animation");
        }
    }
}
#endif
