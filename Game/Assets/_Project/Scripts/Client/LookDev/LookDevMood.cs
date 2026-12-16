using UnityEngine;
using UnityEngine.Rendering;

namespace WaterWar.Client.LookDev
{
    /// <summary>Look-dev mood settings; art tool data, not gameplay data.</summary>
    [CreateAssetMenu(menuName = "WaterWar/LookDev Mood", fileName = "Mood_New")]
    public class LookDevMood : ScriptableObject
    {
        public string displayName = "Mood";

        [Header("Sun")]
        public Vector3 sunEuler = new Vector3(50f, -30f, 0f);
        public Color sunColor = Color.white;
        public float sunIntensity = 1.2f;

        [Header("Ambient (trilight)")]
        public Color ambientSky = new Color(0.55f, 0.75f, 1f);
        public Color ambientEquator = new Color(0.75f, 0.8f, 0.85f);
        public Color ambientGround = new Color(0.45f, 0.42f, 0.38f);

        [Header("Fog (exponential squared)")]
        public Color fogColor = new Color(0.72f, 0.86f, 1f);
        public float fogDensity = 0.006f;

        [Header("Skybox (procedural)")]
        public Color skyTint = new Color(0.5f, 0.62f, 0.85f);
        public float skyExposure = 1.2f;

        [Header("Post-processing")]
        public VolumeProfile profile;

        public void Apply(Light sun, Volume volume, Material sky)
        {
            if (sun != null)
            {
                sun.type = LightType.Directional;
                sun.transform.rotation = Quaternion.Euler(sunEuler);
                sun.color = sunColor;
                sun.intensity = sunIntensity;
                sun.shadows = LightShadows.Soft;
                RenderSettings.sun = sun;
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;

            if (sky != null)
            {
                RenderSettings.skybox = sky;
                if (sky.HasProperty("_SkyTint"))
                    sky.SetColor("_SkyTint", skyTint);
                if (sky.HasProperty("_Exposure"))
                    sky.SetFloat("_Exposure", skyExposure);
            }

            if (volume != null && profile != null)
                volume.sharedProfile = profile;

            DynamicGI.UpdateEnvironment();
        }
    }
}
