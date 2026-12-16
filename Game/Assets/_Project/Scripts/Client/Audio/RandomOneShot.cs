using UnityEngine;

namespace WaterWar.Client.Audio
{
    // Play one random clip when the object is enabled. Do nothing when the clip list is empty.
    // The FX prefabs destroy themselves through their particle systems; this component takes over
    // the lifetime when it plays, so the sound is never cut. Objects without particles destroy
    // themselves after the sound (or immediately when nothing plays).
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public class RandomOneShot : MonoBehaviour
    {
        const float MinPitch = 0.1f;

        static readonly VoiceLimiter limiter = new VoiceLimiter();
        static readonly SfxVariation variation = new SfxVariation(() => Random.value);

        [SerializeField] AudioClip[] clips;
        [Tooltip("Sounds with the same key share one voice limit. Empty = object name.")]
        [SerializeField] string key;
        [SerializeField, Min(1)] int maxVoices = 4;
        [SerializeField, Min(MinPitch)] float pitchMin = 0.92f;
        [SerializeField, Min(MinPitch)] float pitchMax = 1.08f;
        [SerializeField, Range(0f, 0.5f)] float volumeJitter = 0.05f;

        AudioSource source;
        float baseVolume = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            limiter.Clear();
            variation.Clear();
        }

        void Awake()
        {
            source = GetComponent<AudioSource>();
        }

        void OnEnable()
        {
            if (!TryPlay())
                DestroyIfNoParticles(0f);
        }

        bool TryPlay()
        {
            if (clips == null || clips.Length == 0 || source == null)
                return false;

            string soundKey = ResolveKey();
            int index = variation.PickIndex(soundKey, clips.Length);
            var clip = index >= 0 ? clips[index] : null;
            if (clip == null)
                return false;

            if (baseVolume < 0f)
                baseVolume = source.volume;

            float pitch = Mathf.Max(MinPitch, variation.Range(Mathf.Max(MinPitch, pitchMin), Mathf.Max(MinPitch, pitchMax)));
            float duration = clip.length / pitch;
            if (!limiter.TryAcquire(soundKey, maxVoices, Time.time, duration))
                return false;

            source.pitch = pitch;
            source.volume = Mathf.Clamp01(baseVolume * (1f + variation.Range(-volumeJitter, volumeJitter)));
            source.clip = clip;
            source.Play();

            ExtendLifetime(duration);
            return true;
        }

        string ResolveKey() => string.IsNullOrEmpty(key) ? gameObject.name : key;

        void DestroyIfNoParticles(float delay)
        {
            if (GetComponentInChildren<ParticleSystem>(true) == null)
                Destroy(gameObject, delay);
        }

        // Looping systems never finish on their own, so the object is destroyed after the sound only.
        void ExtendLifetime(float soundDuration)
        {
            var systems = GetComponentsInChildren<ParticleSystem>(true);
            if (systems.Length == 0)
            {
                Destroy(gameObject, soundDuration + 0.1f);
                return;
            }

            bool looping = false;
            float lifetime = soundDuration;
            foreach (var ps in systems)
            {
                var main = ps.main;
                if (main.loop)
                    looping = true;
                main.stopAction = ParticleSystemStopAction.None;
                float systemLifetime = main.duration + MaxOf(main.startLifetime) + MaxOf(main.startDelay);
                lifetime = Mathf.Max(lifetime, systemLifetime / Mathf.Max(0.01f, main.simulationSpeed));
            }

            if (looping)
                lifetime = soundDuration;
            Destroy(gameObject, lifetime + 0.1f);
        }

        static float MaxOf(ParticleSystem.MinMaxCurve curve)
        {
            switch (curve.mode)
            {
                case ParticleSystemCurveMode.Constant:
                    return curve.constant;
                case ParticleSystemCurveMode.TwoConstants:
                    return curve.constantMax;
                default:
                    return curve.curveMultiplier;
            }
        }
    }
}
