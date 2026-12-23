#if !UNITY_SERVER
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using WaterWar.Client.Effects;

namespace WaterWar.Art.Editor
{
    // Build the stone and depot prefabs from the exported models. Never overwrite existing assets:
    // delete a prefab or material and run the menu again to rebuild it.
    public static class StoneDepotCreator
    {
        public const string StoneFolder = ArtPaths.ArtRoot + "/Props/Stone";
        public const string DepotFolder = ArtPaths.ArtRoot + "/Props/Depot";
        public const string StoneModelPath = StoneFolder + "/Stone.fbx";
        public const string DepotModelPath = DepotFolder + "/Depot.fbx";
        public const string StoneCollidersPath = StoneFolder + "/StoneColliders.prefab";
        public const string DepotCollidersPath = DepotFolder + "/DepotColliders.prefab";
        public const string StoneVisualPath = StoneFolder + "/StoneVisual.prefab";
        public const string DepotVisualPath = DepotFolder + "/DepotVisual.prefab";
        public const string HaloMaterialPath = WaterFxCreator.MaterialsFolder + "/M_StoneHalo.mat";
        public const string SparkMaterialPath = WaterFxCreator.MaterialsFolder + "/M_StoneSpark.mat";
        public const string PourMaterialPath = WaterFxCreator.MaterialsFolder + "/M_PourWater.mat";

        const string SpriteShaderName = "WaterWar/StoneGlowSprite";

        static readonly string[] IntactColliders =
        {
            "Collider_Base", "Collider_Stem", "Collider_Star",
            "Collider_Blade_1", "Collider_Blade_2", "Collider_Blade_3", "Collider_Blade_4",
            "Collider_BladeTip_1", "Collider_BladeTip_2", "Collider_BladeTip_3", "Collider_BladeTip_4"
        };

        static readonly string[] BrokenColliders =
        {
            "Collider_Base", "Collider_Stem", "Collider_Core", "Collider_Blade_2", "Collider_Blade_4"
        };

        [MenuItem("Tools/Art/Create Stone And Depot")]
        public static void Create()
        {
            var stoneModel = AssetDatabase.LoadAssetAtPath<GameObject>(StoneModelPath);
            var depotModel = AssetDatabase.LoadAssetAtPath<GameObject>(DepotModelPath);
            if (stoneModel == null || depotModel == null)
            {
                Debug.LogError($"Create Stone And Depot: {StoneModelPath} or {DepotModelPath} is missing.");
                return;
            }

            MaterialCreator.CreateMaterials();
            var halo = EnsureSpriteMaterial(HaloMaterialPath, diamond: false, billboard: true, falloff: 1.8f, whiteMix: 0f);
            var spark = EnsureSpriteMaterial(SparkMaterialPath, diamond: true, billboard: false, falloff: 0.8f, whiteMix: 0.15f);
            if (halo == null || spark == null)
                return;

            stoneModel = PrepareModel(StoneModelPath);
            depotModel = PrepareModel(DepotModelPath);

            EnsurePrefab(StoneCollidersPath, root => BuildStoneColliders(root, stoneModel));
            EnsurePrefab(DepotCollidersPath, root => BuildDepotColliders(root, depotModel));
            EnsurePrefab(StoneVisualPath, root => BuildStoneVisual(root, stoneModel, halo, spark));
            var pourWater = EnsurePourMaterial();
            EnsurePrefab(DepotVisualPath, root => BuildDepotVisual(root, depotModel, pourWater));

            SfxCreator.WireRefillClip();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Create Stone And Depot: done.");
        }

        // Keep the meshes readable so that convex collision can be cooked in a player build.
        static GameObject PrepareModel(string path)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (!importer.isReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        static void EnsurePrefab(string path, System.Action<GameObject> build)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                return;

            // Own the root here, so that a failed build leaves nothing in the open scene.
            var root = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path));
            try
            {
                build(root);
                if (PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                    Debug.LogError($"Failed to create {path}.");
                else
                    Debug.Log($"Created: {path}");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static Transform Find(GameObject model, string name)
        {
            var found = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
            if (found == null)
                throw new System.InvalidOperationException($"'{name}' not found in {model.name}.");
            return found;
        }

        // Copy a model node's transform relative to the model root.
        static Transform Node(string name, Transform parent, GameObject model, Transform source)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var toRoot = model.transform.worldToLocalMatrix * source.localToWorldMatrix;
            go.transform.position = toRoot.GetPosition();
            go.transform.rotation = toRoot.rotation;
            go.transform.localScale = toRoot.lossyScale;
            return go.transform;
        }

        // Colliders

        static void AddCollider(Transform parent, GameObject model, string name)
        {
            var source = Find(model, name);
            var node = Node(name, parent, model, source);
            var collider = node.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            collider.convex = true;
        }

        static void BuildStoneColliders(GameObject root, GameObject model)
        {
            var intact = new GameObject("Intact").transform;
            intact.SetParent(root.transform, false);
            var broken = new GameObject("Broken").transform;
            broken.SetParent(root.transform, false);
            foreach (var name in IntactColliders)
                AddCollider(intact, model, name);
            foreach (var name in BrokenColliders)
                AddCollider(broken, model, name);
            broken.gameObject.SetActive(false);
        }

        static void BuildDepotColliders(GameObject root, GameObject model)
        {
            AddCollider(root.transform, model, "Collider");
        }

        // Visuals

        static Renderer AddPart(Transform parent, GameObject model, string name, bool shadows = true)
        {
            var source = Find(model, name);
            var node = Node(name, parent, model, source);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            var renderer = node.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials.Select(slot =>
            {
                var mapped = AssetDatabase.LoadAssetAtPath<Material>(ArtPaths.MaterialPath(slot.name));
                if (mapped == null)
                    throw new System.InvalidOperationException($"Material '{slot.name}' is missing.");
                return mapped;
            }).ToArray();
            if (!shadows)
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        static void BuildStoneVisual(GameObject root, GameObject model, Material haloMaterial, Material sparkMaterial)
        {
            var visual = root.AddComponent<StoneVisual>();
            var parts = root.transform;
            Vector3 centre = model.transform.InverseTransformPoint(Find(model, "StarCenter").position);

            var structure = new[] { "Base", "Blade_2", "Blade_3", "Blade_4" }
                .Select(n => AddPart(parts, model, n).gameObject).ToArray();
            var blade = AddPart(parts, model, "Blade_1").gameObject;
            var stump = AddPart(parts, model, "Blade_1_Broken").gameObject;
            var baseBroken = AddPart(parts, model, "Base_Broken").gameObject;

            var pivot = new GameObject("StarPivot").transform;
            pivot.SetParent(parts, false);
            pivot.localPosition = centre;
            var stars = new[] { "Star_100", "Star_75", "Star_50", "Star_25" }
                .Select(n => AddPart(pivot, model, n, false).gameObject).ToArray();
            var largeRing = AddPart(pivot, model, "Ring_1", false).transform;
            var smallRing = AddPart(pivot, model, "Ring_2", false).transform;

            var shardRoot = new GameObject("Shards").transform;
            shardRoot.SetParent(parts, false);
            shardRoot.localPosition = centre;
            var shards = Enumerable.Range(1, 10).Select(i => AddPart(shardRoot, model, $"Shard_{i:00}", false).transform).ToArray();

            foreach (var part in stars.Skip(1).Concat(shards.Select(s => s.gameObject)))
                part.SetActive(false);
            stump.SetActive(false);
            baseBroken.SetActive(false);

            var halo = AddQuad("Halo", pivot, haloMaterial, 1.7f);
            var flash = AddQuad("Flash", shardRoot, haloMaterial, 1f);
            flash.enabled = false;
            var sparks = BuildSparks(pivot, sparkMaterial);
            var burst = BuildBurst(shardRoot, sparkMaterial);

            var lightObject = new GameObject("GlowLight");
            lightObject.transform.SetParent(pivot, false);
            lightObject.transform.localPosition = new Vector3(0f, -0.45f, 0f);
            var glow = lightObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.range = 3f;
            glow.intensity = 1.6f;
            glow.shadows = LightShadows.None;
            glow.color = new Color(0.2f, 1f, 0.4f);

            var so = new SerializedObject(visual);
            SetArray(so, "structure", structure);
            SetObject(so, "blade", blade);
            SetObject(so, "bladeStump", stump);
            SetObject(so, "baseBroken", baseBroken);
            SetObject(so, "starPivot", pivot);
            SetArray(so, "stars", stars);
            SetObject(so, "largeRing", largeRing);
            SetObject(so, "smallRing", smallRing);
            SetArray(so, "shards", shards);
            SetObject(so, "halo", halo);
            SetObject(so, "sparks", sparks);
            SetObject(so, "flash", flash);
            SetObject(so, "burst", burst);
            SetObject(so, "glowLight", glow);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetObject(SerializedObject so, string property, Object value) =>
            so.FindProperty(property).objectReferenceValue = value;

        static void SetArray(SerializedObject so, string property, IReadOnlyList<Object> values)
        {
            var array = so.FindProperty(property);
            array.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        // The sprite shader turns the built-in quad towards the camera and takes its size from the scale.
        static MeshRenderer AddQuad(string name, Transform parent, Material material, float size)
        {
            var quad = new GameObject(name);
            quad.transform.SetParent(parent, false);
            quad.transform.localScale = Vector3.one * size;
            quad.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var renderer = quad.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        static ParticleSystem NewParticles(string name, Transform parent, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        static void Fade(ParticleSystem system)
        {
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.65f), new GradientAlphaKey(0f, 1f) });
            var color = system.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(fade);
        }

        static ParticleSystem BuildSparks(Transform parent, Material material)
        {
            var system = NewParticles("Sparks", parent, material);
            var main = system.main;
            main.duration = 2.4f;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
            main.startSpeed = 0.03f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.075f);
            main.maxParticles = 48;

            var emission = system.emission;
            emission.rateOverTime = 14f;

            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.78f;
            shape.radiusThickness = 0.35f;

            var orbit = system.velocityOverLifetime;
            orbit.enabled = true;
            orbit.space = ParticleSystemSimulationSpace.Local;
            orbit.orbitalY = 0.25f;

            Fade(system);
            return system;
        }

        static ParticleSystem BuildBurst(Transform parent, Material material)
        {
            var system = NewParticles("Burst", parent, material);
            var main = system.main;
            main.duration = 0.2f;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.gravityModifier = 0.5f;
            main.maxParticles = 80;

            var emission = system.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 70) });

            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f;

            Fade(system);
            return system;
        }

        static void BuildDepotVisual(GameObject root, GameObject model, Material pourMaterial)
        {
            var visual = root.AddComponent<DepotVisual>();
            var parts = root.transform;
            AddPart(parts, model, "Frame");
            var water = AddPart(parts, model, "Water", false).transform;
            AddPart(parts, model, "Tank", false);

            var refillSource = Find(model, "RefillPoint");
            var refill = Node("RefillPoint", parts, model, refillSource);
            refill.localRotation = Quaternion.identity;
            var waterMaterial = AssetDatabase.LoadAssetAtPath<Material>(WaterFxCreator.ParticleMaterialPath);
            if (waterMaterial == null)
                waterMaterial = AssetDatabase.LoadAssetAtPath<Material>(ArtPaths.MaterialPath("M_DepotWater"));

            var jet = BuildJet(refill, pourMaterial);
            var splash = BuildSplash(refill, waterMaterial);

            var audio = refill.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.loop = true;
            audio.spatialBlend = 1f;
            audio.rolloffMode = AudioRolloffMode.Logarithmic;
            audio.minDistance = 1.5f;
            audio.maxDistance = 25f;
            audio.dopplerLevel = 0f;
            audio.volume = 0.7f;

            var so = new SerializedObject(visual);
            SetObject(so, "water", water);
            SetObject(so, "jet", jet);
            SetObject(so, "splash", splash);
            SetObject(so, "pourAudio", audio);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        const float JetReach = 0.2f;

        // An arc from the spout to the ground in front of the plinth.
        static LineRenderer BuildJet(Transform parent, Material material)
        {
            var go = new GameObject("Jet");
            go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.sharedMaterial = material;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.numCapVertices = 4;

            float drop = parent.position.y - 0.01f;
            line.positionCount = 10;
            for (int i = 0; i < line.positionCount; i++)
            {
                float t = i / (line.positionCount - 1f);
                line.SetPosition(i, new Vector3(0f, -drop * (0.3f * t + 0.7f * t * t), JetReach * t));
            }
            line.widthCurve = AnimationCurve.Linear(0f, 0.8f, 1f, 1.25f);
            line.widthMultiplier = 0.085f;
            line.enabled = false;
            return line;
        }

        // Droplets bouncing where the jet lands.
        static ParticleSystem BuildSplash(Transform parent, Material material)
        {
            var system = NewParticles("Splash", parent, material);
            system.transform.position = new Vector3(parent.position.x, 0.04f, parent.position.z + JetReach);
            system.transform.rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            var main = system.main;
            main.duration = 1f;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0.88f, 1f), Color.white);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.065f);
            main.gravityModifier = 0.8f;
            main.maxParticles = 80;

            var emission = system.emission;
            emission.rateOverTime = 170f;

            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 65f;
            shape.radius = 0.08f;
            return system;
        }

        static Material EnsurePourMaterial()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(PourMaterialPath);
            if (existing != null)
                return existing;

            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", new Color(0.36f, 0.84f, 1f, 0.92f));
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_QueueOffset", 20f);
            BaseShaderGUI.SetupMaterialBlendMode(material);
            material.renderQueue = (int)RenderQueue.Transparent + 20;
            AssetDatabase.CreateAsset(material, PourMaterialPath);
            Debug.Log($"Created: {PourMaterialPath}");
            return material;
        }

        static Material EnsureSpriteMaterial(string path, bool diamond, bool billboard, float falloff, float whiteMix)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;

            var shader = Shader.Find(SpriteShaderName);
            if (shader == null)
            {
                Debug.LogError($"Shader '{SpriteShaderName}' not found. No prefabs were created.");
                return null;
            }

            var material = new Material(shader);
            material.SetFloat("_Diamond", diamond ? 1f : 0f);
            material.SetFloat("_Billboard", billboard ? 1f : 0f);
            material.SetFloat("_Falloff", falloff);
            material.SetFloat("_WhiteMix", whiteMix);
            AssetDatabase.CreateAsset(material, path);
            Debug.Log($"Created: {path}");
            return material;
        }
    }
}
#endif
