#if !UNITY_SERVER
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using WaterWar.Client.LookDev;

namespace WaterWar.Art.Editor
{
    // Create look-dev Volume profiles and mood assets; keep existing ones.
    public static class LookDevMoodCreator
    {
        public const string NoonName = "Noon";
        public const string AfternoonName = "Afternoon";
        public const string OvercastName = "Overcast";
        public const string StylizedName = "Stylized";

        public static string ProfilePath(string mood) => ArtPaths.LookDevVolumesFolder + "/VP_LookDev_" + mood + ".asset";
        public static string MoodPath(string mood) => ArtPaths.LookDevMoodsFolder + "/Mood_" + mood + ".asset";

        struct PostSettings
        {
            public float BloomThreshold, BloomIntensity, BloomScatter;
            public Color BloomTint;
            public float Contrast, Saturation, PostExposure;
            public Color ColorFilter;
            public float Temperature, Tint;
            public float VignetteIntensity;
        }

        [MenuItem("Tools/Art/Create LookDev Moods")]
        static void CreateMenu()
        {
            CreateMoods();
        }

        public static void CreateMoods()
        {
            EnsureFolder(ArtPaths.LookDevRoot, "Volumes");
            EnsureFolder(ArtPaths.LookDevRoot, "Moods");

            CreateMood(NoonName,
                new PostSettings
                {
                    BloomThreshold = 0.95f, BloomIntensity = 0.55f, BloomScatter = 0.7f, BloomTint = new Color(0.85f, 0.97f, 1f),
                    Contrast = 12f, Saturation = 28f, PostExposure = 0.1f, ColorFilter = Color.white,
                    Temperature = 4f, Tint = 0f, VignetteIntensity = 0.18f,
                },
                mood =>
                {
                    mood.displayName = NoonName;
                    mood.sunEuler = new Vector3(52f, -30f, 0f);
                    mood.sunColor = new Color(1f, 0.96f, 0.88f);
                    mood.sunIntensity = 1.3f;
                    mood.ambientSky = new Color(0.55f, 0.75f, 1f);
                    mood.ambientEquator = new Color(0.75f, 0.80f, 0.85f);
                    mood.ambientGround = new Color(0.45f, 0.42f, 0.38f);
                    mood.fogColor = new Color(0.72f, 0.86f, 1f);
                    mood.fogDensity = 0.006f;
                    mood.skyTint = new Color(0.45f, 0.62f, 0.90f);
                    mood.skyExposure = 1.2f;
                });

            CreateMood(AfternoonName,
                new PostSettings
                {
                    BloomThreshold = 0.9f, BloomIntensity = 0.7f, BloomScatter = 0.75f, BloomTint = new Color(1f, 0.92f, 0.8f),
                    Contrast = 14f, Saturation = 24f, PostExposure = 0.15f, ColorFilter = new Color(1f, 0.97f, 0.92f),
                    Temperature = 20f, Tint = 4f, VignetteIntensity = 0.24f,
                },
                mood =>
                {
                    mood.displayName = AfternoonName;
                    mood.sunEuler = new Vector3(24f, -58f, 0f);
                    mood.sunColor = new Color(1f, 0.72f, 0.42f);
                    mood.sunIntensity = 1.5f;
                    mood.ambientSky = new Color(0.55f, 0.60f, 0.80f);
                    mood.ambientEquator = new Color(0.85f, 0.65f, 0.50f);
                    mood.ambientGround = new Color(0.40f, 0.30f, 0.25f);
                    mood.fogColor = new Color(1f, 0.78f, 0.60f);
                    mood.fogDensity = 0.010f;
                    mood.skyTint = new Color(0.80f, 0.55f, 0.40f);
                    mood.skyExposure = 1.1f;
                });

            CreateMood(OvercastName,
                new PostSettings
                {
                    BloomThreshold = 0.9f, BloomIntensity = 0.45f, BloomScatter = 0.8f, BloomTint = new Color(0.9f, 0.97f, 1f),
                    Contrast = 6f, Saturation = 18f, PostExposure = 0.2f, ColorFilter = Color.white,
                    Temperature = -8f, Tint = 0f, VignetteIntensity = 0.15f,
                },
                mood =>
                {
                    mood.displayName = OvercastName;
                    mood.sunEuler = new Vector3(65f, 20f, 0f);
                    mood.sunColor = new Color(0.85f, 0.90f, 1f);
                    mood.sunIntensity = 0.8f;
                    mood.ambientSky = new Color(0.70f, 0.76f, 0.85f);
                    mood.ambientEquator = new Color(0.68f, 0.72f, 0.78f);
                    mood.ambientGround = new Color(0.50f, 0.50f, 0.52f);
                    mood.fogColor = new Color(0.74f, 0.78f, 0.84f);
                    mood.fogDensity = 0.012f;
                    mood.skyTint = new Color(0.60f, 0.64f, 0.70f);
                    mood.skyExposure = 1.0f;
                });

            // Stylized: Neutral keeps hues (ACES shifts team pink/green/yellow); high bloom threshold limits glow to emissives and the sun.
            CreateMood(StylizedName,
                new PostSettings
                {
                    BloomThreshold = 1.15f, BloomIntensity = 0.35f, BloomScatter = 0.6f, BloomTint = new Color(0.95f, 0.98f, 1f),
                    Contrast = 10f, Saturation = 12f, PostExposure = 0f, ColorFilter = Color.white,
                    Temperature = 6f, Tint = 0f, VignetteIntensity = 0.2f,
                },
                mood =>
                {
                    mood.displayName = StylizedName;
                    mood.sunEuler = new Vector3(46f, -34f, 0f);
                    mood.sunColor = new Color(1f, 0.93f, 0.80f);
                    mood.sunIntensity = 1.7f;
                    mood.ambientSky = new Color(0.58f, 0.74f, 1f);
                    mood.ambientEquator = new Color(0.68f, 0.79f, 0.94f);
                    mood.ambientGround = new Color(0.44f, 0.47f, 0.42f);
                    mood.fogColor = new Color(0.74f, 0.88f, 1f);
                    mood.linearFog = true;
                    mood.fogStart = 30f;
                    mood.fogEnd = 170f;
                    mood.skyTint = new Color(0.17f, 0.42f, 0.95f);
                    mood.skyHorizon = new Color(0.74f, 0.88f, 1f);
                    mood.skyExposure = 1f;
                });

            AssetDatabase.SaveAssets();
            Debug.Log("Create LookDev Moods: done (existing assets are kept).");
        }

        static void CreateMood(string name, PostSettings post, System.Action<LookDevMood> fill)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath(name));
            if (profile == null)
                profile = CreateProfile(ProfilePath(name), post);

            if (AssetDatabase.LoadAssetAtPath<LookDevMood>(MoodPath(name)) != null)
                return;

            var mood = ScriptableObject.CreateInstance<LookDevMood>();
            fill(mood);
            mood.profile = profile;
            AssetDatabase.CreateAsset(mood, MoodPath(name));
            Debug.Log($"Created: {MoodPath(name)}");
        }

        static VolumeProfile CreateProfile(string path, PostSettings s)
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(s.BloomThreshold);
            bloom.intensity.Override(s.BloomIntensity);
            bloom.scatter.Override(s.BloomScatter);
            bloom.tint.Override(s.BloomTint);

            // Use Neutral: ACES shifts team and water hues.
            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.Neutral);

            var colorAdjustments = profile.Add<ColorAdjustments>(true);
            colorAdjustments.postExposure.Override(s.PostExposure);
            colorAdjustments.contrast.Override(s.Contrast);
            colorAdjustments.saturation.Override(s.Saturation);
            colorAdjustments.colorFilter.Override(s.ColorFilter);

            var whiteBalance = profile.Add<WhiteBalance>(true);
            whiteBalance.temperature.Override(s.Temperature);
            whiteBalance.tint.Override(s.Tint);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(s.VignetteIntensity);
            vignette.smoothness.Override(0.4f);

            foreach (var component in profile.components)
                AssetDatabase.AddObjectToAsset(component, profile);

            EditorUtility.SetDirty(profile);
            Debug.Log($"Created: {path}");
            return profile;
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
                AssetDatabase.CreateFolder(parent, name);
        }
    }
}
#endif
