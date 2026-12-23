using System.Collections.Generic;
using UnityEngine;

namespace WaterWar.Client.Effects
{
    /// <summary>
    /// Client-only visual of a water depot. It has no colliders; add it on top of a World-side DepotColliders
    /// instance with <see cref="Attach"/>.
    /// </summary>
    public class DepotVisual : MonoBehaviour
    {
        public const string TeamSlotName = "M_TeamColor";

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] Transform water;
        [Tooltip("Arc of water from the tap to the ground.")]
        [SerializeField] LineRenderer jet;
        [SerializeField] ParticleSystem splash;
        [Tooltip("Looping 3D source at RefillPoint. It stays silent while it has no clip.")]
        [SerializeField] AudioSource pourAudio;

        MaterialPropertyBlock block;
        Renderer waterRenderer;
        Vector3 waterScale;
        PourHold pour;
        float targetFill = 1f;
        float shownFill = 1f;
        bool hasFill;
        bool effectsOn;
        float jetWidth;
        float time;

        public float TargetFill => targetFill;
        public float ShownFill => shownFill;
        public bool IsPouring => pour.IsPouring;

        /// <summary>
        /// Instantiate the visual under <paramref name="anchor"/> (one depot). Return the existing visual when one
        /// is already attached, or null when an argument is missing.
        /// </summary>
        public static DepotVisual Attach(DepotVisual prefab, Transform anchor, Color teamColor)
        {
            if (prefab == null || anchor == null)
                return null;

            var visual = anchor.GetComponentInChildren<DepotVisual>(true);
            if (visual == null)
            {
                visual = Instantiate(prefab, anchor, false);
                visual.name = prefab.name;
            }
            visual.SetTeamColor(teamColor);
            return visual;
        }

        public void SetTeamColor(Color color)
        {
            Initialize();
            var materials = new List<Material>();
            block.SetColor(BaseColorId, color);
            foreach (var target in GetComponentsInChildren<Renderer>(true))
            {
                target.GetSharedMaterials(materials);
                for (int i = 0; i < materials.Count; i++)
                    if (materials[i] != null && materials[i].name == TeamSlotName)
                        target.SetPropertyBlock(block, i);
            }
        }

        /// <summary>Set the water level 0..1. The first value applies at once; later values move smoothly.</summary>
        public void SetFill(float normalized)
        {
            Initialize();
            if (float.IsNaN(normalized))
                return;

            targetFill = Mathf.Clamp01(normalized);
            if (hasFill)
                return;
            hasFill = true;
            shownFill = targetFill;
            ApplyFill();
        }

        /// <summary>
        /// Show the refill stream and sound. Call on every tick that moves water; the effect stops by itself
        /// <see cref="PourHold.HoldSeconds"/> after the last call.
        /// </summary>
        public void Pour()
        {
            Initialize();
            if (!enabled || !gameObject.activeInHierarchy)
                return;
            pour.Pour();
            SetEffects(true);
        }

        void Awake() => Initialize();

        void Update() => Advance(Time.deltaTime);

        void OnDisable()
        {
            pour = default;
            SetEffects(false);
            if (splash != null)
                splash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        /// <summary>Advance the water level and the pour hold timer.</summary>
        public void Advance(float deltaTime)
        {
            Initialize();
            if (shownFill != targetFill)
            {
                shownFill = DepotVisualMath.Step(shownFill, targetFill, deltaTime);
                ApplyFill();
            }

            time += deltaTime;
            if (effectsOn && jet != null)
                jet.widthMultiplier = jetWidth * (1f + 0.12f * Mathf.Sin(time * 23f));

            pour.Advance(deltaTime);
            if (effectsOn && !pour.IsPouring)
                SetEffects(false);
        }

        void Initialize()
        {
            if (block != null)
                return;

            block = new MaterialPropertyBlock();
            if (water != null)
            {
                waterScale = water.localScale;
                waterRenderer = water.GetComponent<Renderer>();
            }
            if (jet != null)
            {
                jetWidth = jet.widthMultiplier;
                jet.enabled = false;
            }
        }

        void ApplyFill()
        {
            if (water == null)
                return;
            var scale = waterScale;
            scale.y *= shownFill;
            water.localScale = scale;
            if (waterRenderer != null)
                waterRenderer.enabled = DepotVisualMath.IsWaterVisible(shownFill);
        }

        void SetEffects(bool on)
        {
            if (effectsOn == on)
                return;
            effectsOn = on;
            if (jet != null)
                jet.enabled = on;
            SetEmitting(splash, on);

            if (pourAudio == null || pourAudio.clip == null)
                return;
            if (on && pourAudio.isActiveAndEnabled)
                pourAudio.Play();
            else
                pourAudio.Stop();
        }

        static void SetEmitting(ParticleSystem system, bool on)
        {
            if (system == null)
                return;
            if (on)
                system.Play(true);
            else
                system.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
