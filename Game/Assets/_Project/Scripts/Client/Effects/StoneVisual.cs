using System.Collections.Generic;
using UnityEngine;

namespace WaterWar.Client.Effects
{
    /// <summary>
    /// Client-only visual of a team stone. It has no colliders; add it on top of a World-side StoneColliders
    /// instance with <see cref="Attach"/> and push the replicated health with <see cref="SetHealth"/>.
    /// It plays no sound and raises no alert: the event that sets health to 0 triggers those (decision #21).
    /// </summary>
    public class StoneVisual : MonoBehaviour
    {
        static readonly int TeamColorId = Shader.PropertyToID("_TeamColor");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");

        const float LargeRingSpeed = 22f;
        const float SmallRingSpeed = -31f;
        const float ShardSeconds = 1.4f;
        const float ShardGravity = 6f;
        const float FlashSeconds = 0.35f;
        const float HaloStrength = 0.42f;
        const float SparkStrength = 2.2f;
        const float ShardStrength = 0.9f;

        [Header("Model parts")]
        [SerializeField] GameObject[] structure;
        [SerializeField] GameObject blade;
        [SerializeField] GameObject bladeStump;
        [SerializeField] GameObject baseBroken;
        [Tooltip("Bobbing pivot at the star centre.")]
        [SerializeField] Transform starPivot;
        [Tooltip("Ordered Intact, Cracked, Damaged, Critical.")]
        [SerializeField] GameObject[] stars;
        [SerializeField] Transform largeRing;
        [SerializeField] Transform smallRing;
        [SerializeField] Transform[] shards;

        [Header("Effects")]
        [SerializeField] Renderer halo;
        [SerializeField] ParticleSystem sparks;
        [SerializeField] Renderer flash;
        [SerializeField] ParticleSystem burst;
        [SerializeField] Light glowLight;
        [SerializeField] float lightIntensity = 1.6f;

        [SerializeField] Color teamColor = new Color(0.3f, 0.65f, 0.4f);

        struct Slot
        {
            public Renderer Renderer;
            public int Index;
        }

        struct ShardRest
        {
            public Vector3 Position, Velocity, SpinAxis;
            public Quaternion Rotation;
            public Vector3 Scale;
        }

        StoneStageTracker tracker;
        MaterialPropertyBlock block;
        Slot[] starSlots, glowSlots, shardSlots;
        ShardRest[] shardRest;
        Quaternion largeRingRest, smallRingRest;
        Vector3 starRest;
        Vector4 glowColor;
        float haloScale = 1f;
        float time;
        float burstTime = -1f;
        Renderer sparksRenderer, burstRenderer;

        public StoneStage Stage => tracker.Stage;
        public bool IsBroken => tracker.Stage == StoneStage.Broken;
        public bool IsBursting => burstTime >= 0f;
        bool CanAnimate => enabled && gameObject.activeInHierarchy;
        public Color TeamColor => teamColor;

        /// <summary>
        /// Instantiate the visual under <paramref name="anchor"/> (one stone). Return the existing visual when one
        /// is already attached, or null when an argument is missing.
        /// </summary>
        public static StoneVisual Attach(StoneVisual prefab, Transform anchor, Color teamColor)
        {
            if (prefab == null || anchor == null)
                return null;

            var visual = anchor.GetComponentInChildren<StoneVisual>(true);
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
            teamColor = color;
            glowColor = StoneVisualMath.GlowColor(color);
            haloScale = StoneVisualMath.HaloScale(glowColor);
            if (glowLight != null)
                glowLight.color = new Color(glowColor.x, glowColor.y, glowColor.z).gamma;
            ApplyGlow();
        }

        /// <summary>Show the stage for a health fraction. Safe to call every tick.</summary>
        public void SetHealth(float normalized)
        {
            Initialize();
            if (!tracker.Apply(normalized, out bool startBurst))
                return;

            ApplyStage();
            if (startBurst && CanAnimate)
                StartBurst();
            else
                StopBurst();
            ApplyGlow();
        }

        void Awake() => Initialize();

        // Restore what disabling lost: particle playback and an interrupted burst.
        void OnEnable()
        {
            Initialize();
            StopBurst();
            ApplyStage();
            ApplyGlow();
        }

        // Children cannot be toggled here; OnEnable finishes the cleanup.
        void OnDisable() => burstTime = -1f;

        void Update() => Advance(Time.deltaTime);

        /// <summary>Advance bobbing, spinning, flicker and the break burst.</summary>
        public void Advance(float deltaTime)
        {
            Initialize();
            time += deltaTime;

            if (starPivot != null)
                starPivot.localPosition = starRest + Vector3.up * StoneVisualMath.Bob(time);
            if (largeRing != null)
                largeRing.localRotation = Quaternion.AngleAxis(time * LargeRingSpeed, Vector3.up) * largeRingRest;
            if (smallRing != null)
                smallRing.localRotation = Quaternion.AngleAxis(time * SmallRingSpeed, Vector3.up) * smallRingRest;

            if (burstTime >= 0f)
                AdvanceBurst(deltaTime);
            else if (!IsBroken)
                ApplyGlow();
        }

        void Initialize()
        {
            if (block != null)
                return;

            block = new MaterialPropertyBlock();
            glowColor = StoneVisualMath.GlowColor(teamColor);
            haloScale = StoneVisualMath.HaloScale(glowColor);
            if (starPivot != null)
                starRest = starPivot.localPosition;
            if (largeRing != null)
                largeRingRest = largeRing.localRotation;
            if (smallRing != null)
                smallRingRest = smallRing.localRotation;

            starSlots = CollectSlots(stars);
            var lit = new List<GameObject>();
            if (structure != null)
                lit.AddRange(structure);
            lit.Add(blade);
            lit.Add(bladeStump);
            if (largeRing != null)
                lit.Add(largeRing.gameObject);
            if (smallRing != null)
                lit.Add(smallRing.gameObject);
            glowSlots = CollectSlots(lit.ToArray());

            int count = shards != null ? shards.Length : 0;
            shardRest = new ShardRest[count];
            var shardObjects = new GameObject[count];
            for (int i = 0; i < count; i++)
            {
                var shard = shards[i];
                if (shard == null)
                    continue;
                shardObjects[i] = shard.gameObject;
                Vector3 outward = shard.localPosition.sqrMagnitude > 0f ? shard.localPosition.normalized : Vector3.up;
                shardRest[i] = new ShardRest
                {
                    Position = shard.localPosition,
                    Rotation = shard.localRotation,
                    Scale = shard.localScale,
                    Velocity = outward * (2f + 0.35f * (i % 4)) + Vector3.up * 1.6f,
                    SpinAxis = Vector3.Cross(outward, Vector3.up).sqrMagnitude > 0.001f
                        ? Vector3.Cross(outward, Vector3.up).normalized
                        : Vector3.right
                };
            }
            shardSlots = CollectSlots(shardObjects);
            sparksRenderer = sparks != null ? sparks.GetComponent<Renderer>() : null;
            burstRenderer = burst != null ? burst.GetComponent<Renderer>() : null;
            ApplyStage();
        }

        // Collect the material slots that use a team tinted shader.
        static Slot[] CollectSlots(GameObject[] roots)
        {
            var slots = new List<Slot>();
            var materials = new List<Material>();
            if (roots != null)
            {
                foreach (var root in roots)
                {
                    if (root == null)
                        continue;
                    foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                    {
                        renderer.GetSharedMaterials(materials);
                        for (int i = 0; i < materials.Count; i++)
                            if (materials[i] != null && materials[i].HasProperty(TeamColorId))
                                slots.Add(new Slot { Renderer = renderer, Index = i });
                    }
                }
            }
            return slots.ToArray();
        }

        void ApplyStage()
        {
            var stage = tracker.Stage;
            if (structure != null)
                foreach (var part in structure)
                    Show(part, StoneVisualMath.IsVisible(StonePart.Structure, stage));
            Show(blade, StoneVisualMath.IsVisible(StonePart.Blade, stage));
            Show(bladeStump, StoneVisualMath.IsVisible(StonePart.BladeStump, stage));
            Show(baseBroken, StoneVisualMath.IsVisible(StonePart.BaseBroken, stage));
            if (largeRing != null)
                Show(largeRing.gameObject, StoneVisualMath.IsVisible(StonePart.RingLarge, stage));
            if (smallRing != null)
                Show(smallRing.gameObject, StoneVisualMath.IsVisible(StonePart.RingSmall, stage));
            if (stars != null)
                for (int i = 0; i < stars.Length; i++)
                    Show(stars[i], i == (int)stage);

            bool alive = stage != StoneStage.Broken;
            if (halo != null)
                halo.enabled = alive;
            if (glowLight != null)
                glowLight.enabled = alive;
            if (sparks != null)
            {
                var emission = sparks.emission;
                emission.rateOverTimeMultiplier = 14f * StoneVisualMath.GlowDim(stage);
                if (!alive)
                    sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                else if (!sparks.isPlaying)
                    sparks.Play();
            }
        }

        static void Show(GameObject target, bool visible)
        {
            if (target != null && target.activeSelf != visible)
                target.SetActive(visible);
        }

        void ApplyGlow()
        {
            var stage = tracker.Stage;
            if (stage == StoneStage.Broken)
                return;

            float dim = StoneVisualMath.GlowDim(stage);
            float flicker = stage == StoneStage.Critical ? StoneVisualMath.Flicker(time) : 1f;
            float pulse = StoneVisualMath.Pulse(time);
            float level = dim * flicker;

            Tint(starSlots, (1.05f * level + 0.05f) * pulse);
            Tint(glowSlots, 1f * level + 0.08f);
            Tint(halo, HaloStrength * haloScale * level * pulse);
            Tint(sparksRenderer, SparkStrength * level);
            if (glowLight != null)
                glowLight.intensity = lightIntensity * level * pulse;
        }

        void Tint(Slot[] slots, float intensity)
        {
            block.SetVector(TeamColorId, glowColor);
            block.SetFloat(IntensityId, intensity);
            foreach (var slot in slots)
                slot.Renderer.SetPropertyBlock(block, slot.Index);
        }

        void Tint(Renderer target, float intensity)
        {
            if (target == null)
                return;
            block.SetVector(TeamColorId, glowColor);
            block.SetFloat(IntensityId, intensity);
            target.SetPropertyBlock(block);
        }

        void StartBurst()
        {
            burstTime = 0f;
            for (int i = 0; i < shardRest.Length; i++)
                Show(shards[i] != null ? shards[i].gameObject : null, true);
            if (flash != null)
                flash.enabled = true;
            if (glowLight != null)
                glowLight.enabled = true;
            if (burst != null)
            {
                Tint(burstRenderer, 2.5f);
                burst.Clear(true);
                burst.Play(true);
            }
            AdvanceBurst(0f);
        }

        void StopBurst()
        {
            burstTime = -1f;
            for (int i = 0; i < shardRest.Length; i++)
            {
                var shard = shards[i];
                if (shard == null)
                    continue;
                shard.localPosition = shardRest[i].Position;
                shard.localRotation = shardRest[i].Rotation;
                shard.localScale = shardRest[i].Scale;
                Show(shard.gameObject, false);
            }
            if (flash != null)
                flash.enabled = false;
            if (burst != null)
                burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void AdvanceBurst(float deltaTime)
        {
            burstTime += deltaTime;
            if (burstTime >= ShardSeconds)
            {
                // Leave the particles to finish on their own.
                burstTime = -1f;
                for (int i = 0; i < shardRest.Length; i++)
                    Show(shards[i] != null ? shards[i].gameObject : null, false);
                if (flash != null)
                    flash.enabled = false;
                if (glowLight != null)
                    glowLight.enabled = false;
                return;
            }

            float t = burstTime;
            float shrink = 1f - Mathf.SmoothStep(0f, 1f, (t - 0.85f) / (ShardSeconds - 0.85f));
            for (int i = 0; i < shardRest.Length; i++)
            {
                var shard = shards[i];
                if (shard == null)
                    continue;
                var rest = shardRest[i];
                Vector3 position = rest.Position + rest.Velocity * t + Vector3.down * (0.5f * ShardGravity * t * t);
                if (starPivot != null)
                    position.y = Mathf.Max(position.y, 0.08f - starRest.y);
                shard.localPosition = position;
                shard.localRotation = Quaternion.AngleAxis(t * (240f + 40f * i), rest.SpinAxis) * rest.Rotation;
                shard.localScale = rest.Scale * shrink;
            }
            Tint(shardSlots, ShardStrength * (1f - 0.6f * t / ShardSeconds));

            float flashLeft = Mathf.Clamp01(1f - t / FlashSeconds);
            if (flash != null)
            {
                flash.enabled = flashLeft > 0f;
                flash.transform.localScale = Vector3.one * Mathf.Lerp(3.6f, 0.8f, flashLeft);
                Tint(flash, 2.2f * flashLeft);
            }
            if (glowLight != null)
                glowLight.intensity = lightIntensity * 4f * flashLeft;
        }
    }
}
