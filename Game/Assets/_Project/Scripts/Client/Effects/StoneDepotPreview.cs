#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;
using WaterWar.Client.Hud;

namespace WaterWar.Client.Effects
{
    /// <summary>
    /// Offline preview for the ArtStoneDepot scene only: no network, no gameplay rules. It attaches the client
    /// visuals to the World-side collider prefabs and drives them from the keyboard.
    /// </summary>
    public class StoneDepotPreview : MonoBehaviour
    {
        const float HealthStep = 0.05f;
        const float DepotStep = 0.1f;

        [SerializeField] StoneVisual stonePrefab;
        [SerializeField] DepotVisual depotPrefab;
        [SerializeField] Transform[] stoneAnchors;
        [SerializeField] Color[] teamColors;
        [SerializeField] string[] teamNames;
        [SerializeField] Transform depotAnchor;
        [SerializeField] PlayerHud hud;
        [SerializeField] GameObject stoneBreakSound;
        [SerializeField] Camera viewCamera;
        [SerializeField] GameObject bloomOn;
        [SerializeField] GameObject bloomOff;

        StoneVisual[] stones;
        float[] health;
        DepotVisual depot;
        float fill = 1f;
        int selected = -1;
        bool far;
        Vector3 nearPosition;

        public StoneVisual[] Stones => stones;
        public DepotVisual Depot => depot;

        void Start() => Setup();

        /// <summary>Attach the visuals. Safe to call more than once.</summary>
        public void Setup()
        {
            stones = new StoneVisual[stoneAnchors.Length];
            health = new float[stoneAnchors.Length];
            for (int i = 0; i < stoneAnchors.Length; i++)
            {
                stones[i] = StoneVisual.Attach(stonePrefab, stoneAnchors[i], teamColors[i]);
                SetHealth(i, 1f);
            }

            depot = DepotVisual.Attach(depotPrefab, depotAnchor, teamColors[Mathf.Min(2, teamColors.Length - 1)]);
            depot.SetFill(fill);

            if (viewCamera != null)
                nearPosition = viewCamera.transform.position;
            if (hud != null)
            {
                hud.SetHealth(100f, 100f);
                hud.SetWater(30, 30);
            }
        }

        /// <summary>Set one stone. Break visual, break sound and HUD alert fire in the same call (decision #21).</summary>
        public void SetHealth(int index, float value)
        {
            bool wasStanding = health[index] > 0f;
            health[index] = Mathf.Clamp01(value);
            stones[index].SetHealth(health[index]);
            ToggleColliders(stoneAnchors[index], StoneVisualMath.StageFor(health[index]));

            if (!wasStanding || health[index] > 0f)
                return;
            if (stoneBreakSound != null && Application.isPlaying)
                Instantiate(stoneBreakSound);
            if (hud != null)
                hud.ShowStoneBroken(teamNames[index], teamColors[index]);
        }

        static void ToggleColliders(Transform anchor, StoneStage stage)
        {
            bool intact = stage != StoneStage.Broken;
            var tip = anchor.Find("Intact/Collider_BladeTip_1");
            if (tip != null)
                tip.gameObject.SetActive(stage != StoneStage.Critical);
            var intactGroup = anchor.Find("Intact");
            var brokenGroup = anchor.Find("Broken");
            if (intactGroup != null)
                intactGroup.gameObject.SetActive(intact);
            if (brokenGroup != null)
                brokenGroup.gameObject.SetActive(!intact);
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || stones == null)
                return;

            if (keyboard.digit0Key.wasPressedThisFrame)
                selected = -1;
            for (int i = 0; i < stones.Length && i < 9; i++)
                if (keyboard[Key.Digit1 + i].wasPressedThisFrame)
                    selected = i;

            for (int i = 0; i < stones.Length; i++)
            {
                if (selected >= 0 && selected != i)
                    continue;
                if (keyboard.upArrowKey.wasPressedThisFrame)
                    SetHealth(i, health[i] + HealthStep);
                if (keyboard.downArrowKey.wasPressedThisFrame)
                    SetHealth(i, health[i] - HealthStep);
                if (keyboard.bKey.wasPressedThisFrame)
                    SetHealth(i, 0f);
                if (keyboard.rKey.wasPressedThisFrame)
                    SetHealth(i, 1f);
            }

            float change = 0f;
            if (keyboard.rightArrowKey.wasPressedThisFrame)
                change += DepotStep;
            if (keyboard.leftArrowKey.wasPressedThisFrame)
                change -= DepotStep;
            if (change != 0f)
            {
                fill = Mathf.Clamp01(fill + change);
                depot.SetFill(fill);
            }
            if (keyboard.spaceKey.isPressed)
                depot.Pour();

            if (keyboard.vKey.wasPressedThisFrame && bloomOn != null && bloomOff != null)
            {
                bool on = !bloomOn.activeSelf;
                bloomOn.SetActive(on);
                bloomOff.SetActive(!on);
            }
            if (keyboard.fKey.wasPressedThisFrame && viewCamera != null)
            {
                far = !far;
                var back = viewCamera.transform.forward * -14f;
                viewCamera.transform.position = far ? nearPosition + back : nearPosition;
            }
        }

        void OnGUI()
        {
            string target = selected < 0 ? "all" : teamNames[selected];
            GUI.Label(new Rect(10f, 10f, 520f, 120f),
                $"1-5 select stone, 0 all (now: {target})\n" +
                "Up/Down health, B break, R reset\n" +
                "Left/Right depot level, hold Space to pour\n" +
                "V bloom on/off, F near/far camera");
        }
    }
}
#endif
