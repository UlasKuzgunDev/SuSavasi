using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using WaterWar.Client.LookDev;

namespace WaterWar.Tests.EditMode
{
    public class StylizedLookDevTests
    {
        const int Size = 128;
        const string LookDevRoot = "Assets/_Project/Art/LookDev";

        static readonly StylizedTextureGenerator.Kind[] Kinds =
        {
            StylizedTextureGenerator.Kind.Grass,
            StylizedTextureGenerator.Kind.Stone,
            StylizedTextureGenerator.Kind.Wood,
        };

        [Test]
        public void Generate_ReturnsOpaqueSquareTexture([ValueSource(nameof(Kinds))] StylizedTextureGenerator.Kind kind)
        {
            var pixels = StylizedTextureGenerator.Generate(kind, Size);

            Assert.AreEqual(Size * Size, pixels.Length);
            foreach (var pixel in pixels)
                Assert.AreEqual(255, pixel.a);
        }

        [Test]
        public void Generate_IsDeterministic([ValueSource(nameof(Kinds))] StylizedTextureGenerator.Kind kind)
        {
            var first = StylizedTextureGenerator.Generate(kind, Size);
            var second = StylizedTextureGenerator.Generate(kind, Size);

            CollectionAssert.AreEqual(first, second);
        }

        [Test]
        public void Generate_HasColorVariation([ValueSource(nameof(Kinds))] StylizedTextureGenerator.Kind kind)
        {
            var pixels = StylizedTextureGenerator.Generate(kind, Size);

            float min = 1f, max = 0f;
            foreach (var pixel in pixels)
            {
                float luma = (pixel.r + pixel.g + pixel.b) / (3f * 255f);
                min = Mathf.Min(min, luma);
                max = Mathf.Max(max, luma);
            }
            Assert.Greater(max - min, 0.15f, "Texture is too flat.");
        }

        [Test]
        public void Generate_Tiles([ValueSource(nameof(Kinds))] StylizedTextureGenerator.Kind kind)
        {
            var pixels = StylizedTextureGenerator.Generate(kind, Size);

            // Seam difference must be no larger than the typical neighbor difference inside the image.
            float seam = 0f, inner = 0f;
            for (int i = 0; i < Size; i++)
            {
                seam += Diff(pixels[i * Size], pixels[i * Size + Size - 1]);
                seam += Diff(pixels[i], pixels[(Size - 1) * Size + i]);
            }
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size - 1; x++)
                {
                    inner += Diff(pixels[y * Size + x], pixels[y * Size + x + 1]);
                    inner += Diff(pixels[x * Size + y], pixels[(x + 1) * Size + y]);
                }
            }
            seam /= 2 * Size;
            inner /= 2 * Size * (Size - 1);

            Assert.LessOrEqual(seam, inner * 1.5f + 0.01f, $"Seam {seam:F4} vs inner {inner:F4}");
        }

        [Test]
        public void MaterialPair_Get_ReturnsModeMaterial()
        {
            var original = AssetDatabase.LoadAssetAtPath<Material>(LookDevRoot + "/Materials/M_LookDev_Grass_Lit.mat");
            var toon = AssetDatabase.LoadAssetAtPath<Material>(LookDevRoot + "/Materials/M_LookDev_Grass_Toon.mat");
            Assert.IsNotNull(original);
            Assert.IsNotNull(toon);

            var pair = new LookDevPreview.MaterialPair { original = original, toon = toon };

            Assert.AreSame(original, pair.Get(0));
            Assert.AreSame(toon, pair.Get(1));
            Assert.IsNull(pair.Get(2));
        }

        [Test]
        public void StylizedMood_HasWarmSunAndReadableSettings()
        {
            var mood = AssetDatabase.LoadAssetAtPath<LookDevMood>(LookDevRoot + "/Moods/Mood_Stylized.asset");
            Assert.IsNotNull(mood, "Run Tools/Art/Create Stylized LookDev Scene.");

            Assert.That(mood.sunIntensity, Is.InRange(1.6f, 2.0f));
            Assert.Greater(mood.sunColor.r, mood.sunColor.b, "Sun should be warm.");
            Assert.Greater(mood.ambientSky.b, mood.ambientSky.r, "Ambient should be bluish.");
            Assert.IsTrue(mood.linearFog);
            Assert.GreaterOrEqual(mood.fogStart, 20f);
            Assert.Greater(mood.fogEnd, mood.fogStart);
            Assert.IsNotNull(mood.profile);

            Assert.IsTrue(mood.profile.TryGet(out Tonemapping tonemapping));
            Assert.AreEqual(TonemappingMode.Neutral, tonemapping.mode.value);
            Assert.IsTrue(mood.profile.TryGet(out ColorAdjustments adjustments));
            Assert.Greater(adjustments.saturation.value, 0f);
            Assert.IsTrue(mood.profile.TryGet(out Bloom bloom));
            Assert.Greater(bloom.threshold.value, 1f, "Bloom should only catch emissives.");
            Assert.IsTrue(mood.profile.TryGet(out Vignette _));
            Assert.IsTrue(mood.profile.TryGet(out WhiteBalance balance));
            Assert.Greater(balance.temperature.value, 0f);
        }

        [Test]
        public void MoodApply_UsesLinearFogAndConfiguresStylizedSky()
        {
            var mood = AssetDatabase.LoadAssetAtPath<LookDevMood>(LookDevRoot + "/Moods/Mood_Stylized.asset");
            var skyShader = AssetDatabase.LoadAssetAtPath<Shader>(LookDevRoot + "/Shaders/LookDevSky.shader");
            Assert.IsNotNull(mood);
            Assert.IsNotNull(skyShader);

            var sunGo = new GameObject("TestSun");
            var sky = new Material(skyShader);
            var previousFog = RenderSettings.fogMode;
            var previousSkybox = RenderSettings.skybox;
            var previousSun = RenderSettings.sun;
            try
            {
                var sun = sunGo.AddComponent<Light>();
                mood.Apply(sun, null, sky);

                Assert.AreEqual(FogMode.Linear, RenderSettings.fogMode);
                Assert.AreEqual(mood.fogStart, RenderSettings.fogStartDistance);
                Assert.Less(Vector4.Distance(mood.skyTint, sky.GetColor("_ZenithColor")), 1e-3f);
                Assert.Less(Vector4.Distance(mood.skyHorizon, sky.GetColor("_HorizonColor")), 1e-3f);

                Vector4 sunDirection = sky.GetVector("_SunDirection");
                Assert.AreEqual(-sunGo.transform.forward.y, sunDirection.y, 1e-4f);
                Assert.Greater(sunDirection.y, 0f, "Sun disc should be above the horizon.");
            }
            finally
            {
                RenderSettings.fogMode = previousFog;
                RenderSettings.skybox = previousSkybox;
                RenderSettings.sun = previousSun;
                Object.DestroyImmediate(sky);
                Object.DestroyImmediate(sunGo);
            }
        }

        [Test]
        public void LegacyMoods_KeepExponentialFog()
        {
            var mood = AssetDatabase.LoadAssetAtPath<LookDevMood>(LookDevRoot + "/Moods/Mood_Noon.asset");
            Assert.IsNotNull(mood);
            Assert.IsFalse(mood.linearFog);
        }

        [Test]
        public void Textures_AreImportedAsTilingSrgbWithMipmaps([Values("T_LookDev_Grass", "T_LookDev_Stone", "T_LookDev_Wood")] string name)
        {
            string path = $"{LookDevRoot}/Textures/{name}.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            Assert.IsNotNull(importer, $"{path} is missing.");

            Assert.IsTrue(importer.sRGBTexture);
            Assert.IsTrue(importer.mipmapEnabled);
            Assert.AreEqual(TextureWrapMode.Repeat, importer.wrapMode);
        }

        [Test]
        public void StylizedMaterials_UseStylizedShaderAndTextures()
        {
            var grass = AssetDatabase.LoadAssetAtPath<Material>(LookDevRoot + "/Materials/M_LookDev_Grass_Stylized.mat");
            var stone = AssetDatabase.LoadAssetAtPath<Material>(LookDevRoot + "/Materials/M_LookDev_Stone_Stylized.mat");
            var crystal = AssetDatabase.LoadAssetAtPath<Material>(LookDevRoot + "/Materials/M_LookDev_Crystal_Stylized.mat");
            var team = AssetDatabase.LoadAssetAtPath<Material>(LookDevRoot + "/Materials/M_TeamPink_Stylized.mat");
            Assert.IsNotNull(grass);
            Assert.IsNotNull(stone);
            Assert.IsNotNull(crystal);
            Assert.IsNotNull(team);

            Assert.AreEqual("WaterWar/LookDevStylized", grass.shader.name);
            Assert.IsNotNull(grass.GetTexture("_BaseMap"));
            Assert.IsTrue(grass.IsKeywordEnabled("_WORLDUV"));
            Assert.IsNotNull(stone.GetTexture("_BaseMap"));
            Assert.Greater(crystal.GetColor("_EmissionColor").maxColorComponent, 1f);
            Assert.Greater(team.GetColor("_BaseColor").maxColorComponent, 0.5f);
        }

        [Test]
        public void SkyMaterial_UsesStylizedSkyShader()
        {
            var sky = AssetDatabase.LoadAssetAtPath<Material>(LookDevRoot + "/Materials/M_LookDevSkyStylized.mat");
            Assert.IsNotNull(sky);
            Assert.AreEqual("WaterWar/LookDevSky", sky.shader.name);
        }

        static float Diff(Color32 a, Color32 b)
        {
            return (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b)) / (3f * 255f);
        }
    }
}
