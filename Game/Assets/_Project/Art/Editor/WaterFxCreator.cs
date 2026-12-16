#if !UNITY_SERVER
using System.IO;
using UnityEditor;
using UnityEngine;
using WaterWar.Client.Effects;

namespace WaterWar.Art.Editor
{
    // Create water FX textures, materials and prefabs. Never overwrite existing assets.
    public static class WaterFxCreator
    {
        public const string EffectsFolder = ArtPaths.ArtRoot + "/Effects";
        public const string TexturesFolder = EffectsFolder + "/Textures";
        public const string MaterialsFolder = EffectsFolder + "/Materials";
        public const string PrefabsFolder = EffectsFolder + "/Prefabs";

        public const string DropletTexturePath = TexturesFolder + "/T_WaterDroplet.png";
        public const string ParticleMaterialPath = MaterialsFolder + "/M_WaterParticle.mat";
        public const string FallbackMaterialPath = MaterialsFolder + "/M_WaterParticleFallback.mat";
        public const string TrailMaterialPath = MaterialsFolder + "/M_WaterTrail.mat";
        public const string MuzzlePrefabPath = PrefabsFolder + "/FX_WaterMuzzle.prefab";
        public const string ProjectilePrefabPath = PrefabsFolder + "/FX_WaterProjectile.prefab";
        public const string SplashPrefabPath = PrefabsFolder + "/FX_WaterSplash.prefab";
        public const string WetDripsPrefabPath = PrefabsFolder + "/FX_WetDrips.prefab";

        const string ParticleShaderName = "Universal Render Pipeline/Particles/Unlit";
        const int DropletSize = 64;

        static readonly Color LightCyan = new Color(0.75f, 0.95f, 1f, 1f);
        static readonly Color Whitish = new Color(0.92f, 0.99f, 1f, 1f);

        static int created, skipped, failed;

        [MenuItem("Tools/Art/Create Water FX")]
        public static void CreateWaterFx()
        {
            created = skipped = failed = 0;

            var shader = Shader.Find(ParticleShaderName);
            if (shader == null)
            {
                Debug.LogError($"Shader '{ParticleShaderName}' not found. No water FX were created.");
                return;
            }

            EnsureFolder(ArtPaths.ArtRoot, "Effects");
            EnsureFolder(EffectsFolder, "Textures");
            EnsureFolder(EffectsFolder, "Materials");
            EnsureFolder(EffectsFolder, "Prefabs");

            var texture = EnsureDropletTexture();
            var particleMaterial = ResolveParticleMaterial(shader, texture);
            var trailMaterial = EnsureMaterial(TrailMaterialPath, shader, null, new Color(0.75f, 0.95f, 1f, 0.7f));

            if (particleMaterial == null || trailMaterial == null)
            {
                Debug.LogError("Water FX materials are missing; prefabs were not created.");
                Report();
                return;
            }

            EnsurePrefab(MuzzlePrefabPath, () => BuildMuzzle(particleMaterial));
            EnsurePrefab(ProjectilePrefabPath, () => BuildProjectile(particleMaterial, trailMaterial));
            EnsurePrefab(SplashPrefabPath, () => BuildSplash(particleMaterial));
            EnsurePrefab(WetDripsPrefabPath, () => BuildWetDrips(particleMaterial));

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Report();
        }

        static void Report() => Debug.Log($"Create Water FX: {created} created, {skipped} skipped, {failed} failed.");

        // Textures

        static Texture2D EnsureDropletTexture()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(DropletTexturePath);
            if (existing != null)
            {
                skipped++;
                return existing;
            }

            var pixels = new Color32[DropletSize * DropletSize];
            float center = (DropletSize - 1) * 0.5f;
            for (int y = 0; y < DropletSize; y++)
            {
                for (int x = 0; x < DropletSize; x++)
                {
                    float distance = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center)) / center;
                    float alpha = 1f - Mathf.SmoothStep(0.35f, 1f, distance);
                    pixels[y * DropletSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            var generated = new Texture2D(DropletSize, DropletSize, TextureFormat.RGBA32, false);
            generated.SetPixels32(pixels);
            byte[] png = generated.EncodeToPNG();
            Object.DestroyImmediate(generated);

            try
            {
                File.WriteAllBytes(Path.GetFullPath(DropletTexturePath), png);
                AssetDatabase.ImportAsset(DropletTexturePath, ImportAssetOptions.ForceSynchronousImport);

                var importer = AssetImporter.GetAtPath(DropletTexturePath) as TextureImporter;
                if (importer == null)
                    throw new System.InvalidOperationException("TextureImporter not found.");
                importer.textureType = TextureImporterType.Default;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Failed to create {DropletTexturePath}: {e.Message}");
                failed++;
                return null;
            }

            Debug.Log($"Created: {DropletTexturePath}");
            created++;
            return AssetDatabase.LoadAssetAtPath<Texture2D>(DropletTexturePath);
        }

        // Materials

        static Material ResolveParticleMaterial(Shader shader, Texture2D texture)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(ParticleMaterialPath);
            if (existing == null)
                return EnsureMaterial(ParticleMaterialPath, shader, texture, LightCyan);

            skipped++;
            if (IsUsable(existing))
                return existing;

            Debug.LogWarning($"{ParticleMaterialPath} has a missing or error shader. Newly created prefabs reference {FallbackMaterialPath} instead. " +
                $"To switch: fix the shader on {ParticleMaterialPath} and assign it to the prefabs in {PrefabsFolder}, or change the shader of the fallback material.");
            return EnsureMaterial(FallbackMaterialPath, shader, texture, LightCyan);
        }

        static bool IsUsable(Material material)
        {
            var shader = material.shader;
            return shader != null && shader.name != "Hidden/InternalErrorShader" && shader.isSupported
                && !ShaderUtil.ShaderHasError(shader);
        }

        static Material EnsureMaterial(string path, Shader shader, Texture2D texture, Color color)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                skipped++;
                return existing;
            }

            var material = new Material(shader);
            material.SetColor("_BaseColor", color);
            if (texture != null)
                material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            BaseShaderGUI.SetupMaterialBlendMode(material);

            try
            {
                AssetDatabase.CreateAsset(material, path);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Failed to create {path}: {e.Message}");
                failed++;
                return null;
            }

            Debug.Log($"Created: {path}");
            created++;
            return material;
        }

        // Prefabs

        static void EnsurePrefab(string path, System.Func<GameObject> build)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
            {
                skipped++;
                return;
            }

            GameObject root = null;
            GameObject saved;
            try
            {
                root = build();
                saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Failed to create {path}: {e.Message}");
                failed++;
                return;
            }
            finally
            {
                if (root != null)
                    Object.DestroyImmediate(root);
            }

            if (saved == null)
            {
                Debug.LogError($"Failed to create {path}: SaveAsPrefabAsset returned null.");
                failed++;
                return;
            }

            Debug.Log($"Created: {path}");
            created++;
        }

        // Emits along local +Z. One-shot burst at the nozzle.
        static GameObject BuildMuzzle(Material material)
        {
            var go = new GameObject("FX_WaterMuzzle");
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 0.3f;
            main.loop = false;
            main.playOnAwake = true;
            main.stopAction = ParticleSystemStopAction.Destroy;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient(LightCyan, Whitish);
            main.gravityModifier = 0.3f;
            main.maxParticles = 16;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 10f;
            shape.radius = 0.01f;

            AddFade(ps, shrink: true);
            Style(go, material, ParticleSystemRenderMode.Billboard);
            return go;
        }

        // Moving water bullet. The owner moves and destroys it; contains only built-in components.
        static GameObject BuildProjectile(Material particleMaterial, Material trailMaterial)
        {
            var go = new GameObject("FX_WaterProjectile");
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 1f;
            main.loop = true;
            main.playOnAwake = true;
            main.stopAction = ParticleSystemStopAction.None;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.35f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
            main.startColor = new ParticleSystem.MinMaxGradient(LightCyan, Whitish);
            main.gravityModifier = 0.5f;
            main.maxParticles = 64;

            var emission = ps.emission;
            emission.rateOverTime = 80f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.02f;

            AddFade(ps, shrink: true);
            Style(go, particleMaterial, ParticleSystemRenderMode.Billboard);

            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = trailMaterial;
            // Stream: trail length (time * speed = 0.2 * 20 = 4 m) must exceed shot spacing (20 m/s / 8 per s = 2.5 m).
            trail.time = 0.2f;
            trail.minVertexDistance = 0.05f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.07f), new Keyframe(1f, 0.04f));
            trail.alignment = LineAlignment.View;
            trail.autodestruct = false;
            trail.emitting = true;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(LightCyan, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.8f, 0.8f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
            return go;
        }

        // Local +Z is the surface normal. One-shot burst with gravity.
        static GameObject BuildSplash(Material material)
        {
            var go = new GameObject("FX_WaterSplash");
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 0.5f;
            main.loop = false;
            main.playOnAwake = true;
            main.stopAction = ParticleSystemStopAction.Destroy;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.startColor = new ParticleSystem.MinMaxGradient(LightCyan, Whitish);
            main.gravityModifier = 1f;
            main.maxParticles = 32;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 55f;
            shape.radius = 0.05f;

            AddFade(ps, shrink: true);
            Style(go, material, ParticleSystemRenderMode.Billboard);
            return go;
        }

        // Character pivot is on the ground between the feet; box covers torso and head (about 0.7 to 1.5 m).
        static GameObject BuildWetDrips(Material material)
        {
            var go = new GameObject("FX_WetDrips");
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 1f;
            main.loop = true;
            main.playOnAwake = true;
            main.stopAction = ParticleSystemStopAction.None;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.04f);
            main.startColor = new ParticleSystem.MinMaxGradient(LightCyan, Whitish);
            main.gravityModifier = 1f;
            main.maxParticles = 64;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = new Vector3(0f, 1.1f, 0f);
            shape.scale = new Vector3(0.45f, 0.8f, 0.3f);

            AddFade(ps, shrink: false);
            Style(go, material, ParticleSystemRenderMode.Stretch);
            go.AddComponent<WetnessDrips>();
            return go;
        }

        static void AddFade(ParticleSystem ps, bool shrink)
        {
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(fade);

            if (!shrink)
                return;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
        }

        static void Style(GameObject go, Material material, ParticleSystemRenderMode mode)
        {
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = mode;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (mode == ParticleSystemRenderMode.Stretch)
            {
                renderer.lengthScale = 2f;
                renderer.velocityScale = 0.05f;
            }
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
                AssetDatabase.CreateFolder(parent, name);
        }
    }
}
#endif
