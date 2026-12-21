#if !UNITY_SERVER
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WaterWar.Client.Effects;

namespace WaterWar.Art.Editor
{
    // Look-dev experiment: the HQ water hose (variant A: tank bottom -> lower back -> right hip -> grip butt) for the HQ kids.
    // FX_WaterHoseHQ is its own prefab; the shared FX_WaterHose and WaterHose.cs are not touched. Team colour comes from one
    // material per team (M_HQ_Hose_<Team>) assigned to the hose renderer of each kid. Re-runnable.
    public static class LookDevCharacterHQHoseCreator
    {
        public const string PrefabPath = LookDevCharacterHQCreator.Root + "/FX_WaterHoseHQ.prefab";
        public const string HoseMaterialPrefix = "M_HQ_Hose_";
        public const string KidPrefix = "SplashKid_";

        public const float Radius = 0.013f;
        public const float FittingRadius = 0.021f;
        public const float FittingLength = 0.045f;
        public const int Sides = 12;

        // Hose rubber: a bit darker and more saturated than the team colour of the outfit.
        const float RubberSaturation = 1.15f;
        const float RubberValue = 0.7f;

        static readonly string[] Teams = { "Pink", "Green", "Yellow" };

        // Direction (WeaponSocket local) the hose leaves the grip butt: straight down, a touch away from the palm heel.
        public static readonly Vector3 GripExit = new Vector3(0f, -0.989f, 0.148f);
        // Grip butt centre in the HQ pistol prefab space (bottom cap centre).
        static readonly Vector3 PistolButtLocal = new Vector3(-0.002f, -0.091f, -0.022f);
        // Grip butt centre in WeaponSocket space, before the shift. Follow the held pistol placement.
        public static Vector3 GripButt => LookDevCharacterHQCreator.HeldPistolOffset + LookDevCharacterHQCreator.HeldPistolRotation * (PistolButtLocal * LookDevCharacterHQCreator.HeldPistolScale);

        // Anchors from the tank bottom ring to the grip butt. gripShift moves the two grip-end anchors along GripExit.
        public static WaterHose.AnchorSpec[] BuildAnchors(float gripShift, float sideSign = -1f, float exitLength = 0.10f, float hip2Drop = 0f, float hip3Drop = 0f, float tankDrop = 0.13f)
        {
            return new[]
            {
                Spine("Chest", 0f, -0.244f, 0.080f, sideSign),
                Spine("Chest", 0f, -0.244f, 0.080f + tankDrop, sideSign),
                Spine("Hips", 0.130f, -0.199f, -0.032f + hip2Drop, sideSign),
                Spine("Hips", 0.273f, -0.030f, -0.067f + hip3Drop, sideSign),
                new WaterHose.AnchorSpec { bone = "WeaponSocket", localOffset = GripButt + GripExit * (exitLength + gripShift) },
                new WaterHose.AnchorSpec { bone = "WeaponSocket", localOffset = GripButt + GripExit * gripShift },
            };
        }

        // The Blender plan used (x, y, z) -> (-x, z, -y) for every bone. That holds for WeaponSocket only; for Chest and Hips
        // the Unity bone axes keep Blender's y and z, so the plan values are converted back and then mapped to (sideSign * -x, -z, y).
        static WaterHose.AnchorSpec Spine(string bone, float planX, float planY, float planZ, float sideSign)
        {
            return new WaterHose.AnchorSpec { bone = bone, localOffset = new Vector3(-sideSign * planX, -planZ, planY) };
        }

        public static WaterHose.AnchorSpec[] FinalAnchors => BuildAnchors(FinalGripShift, -1f, FinalExitLength, FinalHipDrop, FinalHipDrop);
        // Picked by a sweep over grip shift and hip drop: collar clear of the fist, body clearance 5 mm or more, bend 4 cm or more. Exit length + shift = 0.23 (clearance was measured with this sum); keep the sum when retuning so anchor #4 stays put.
        public const float FinalGripShift = 0.015f;
        public const float FinalExitLength = 0.215f;
        public const float FinalHipDrop = 0.07f;

        public static string HoseMaterialPath(string team) => LookDevCharacterHQCreator.MaterialsFolder + "/" + HoseMaterialPrefix + team + ".mat";

        [MenuItem("Tools/Art/Create HQ Water Hose (LookDev)")]
        public static void CreateHoseAssets()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(LookDevCharacterHQCreator.PrefabPath) == null)
            {
                Debug.LogError("Create HQ Water Hose: SplashKid.prefab is missing (Tools/Art/Create HQ Character).");
                return;
            }
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("Create HQ Water Hose: URP Lit shader not found.");
                return;
            }
            foreach (string team in Teams)
            {
                string path = HoseMaterialPath(team);
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                bool isNew = material == null;
                if (isNew)
                    material = new Material(shader) { name = HoseMaterialPrefix + team };
                material.SetColor("_BaseColor", RubberColor(team));
                material.SetFloat("_Smoothness", 0.35f);
                material.SetFloat("_Metallic", 0f);
                if (isNew)
                    AssetDatabase.CreateAsset(material, path);
                else
                    EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssets();

            bool existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;
            var root = existing
                ? PrefabUtility.LoadPrefabContents(PrefabPath)
                : new GameObject("FX_WaterHoseHQ", typeof(MeshFilter), typeof(MeshRenderer), typeof(WaterHose));
            try
            {
                var renderer = root.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(HoseMaterialPath("Pink"));
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                ApplyValues(root.GetComponent<WaterHose>(), FinalAnchors);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                if (existing)
                    PrefabUtility.UnloadPrefabContents(root);
                else
                    Object.DestroyImmediate(root);
            }
            Debug.Log($"Create HQ Water Hose: done, {PrefabPath}");
        }

        static void ApplyValues(WaterHose hose, WaterHose.AnchorSpec[] anchors)
        {
            var so = new SerializedObject(hose);
            var specs = so.FindProperty("anchorSpecs");
            specs.arraySize = anchors.Length;
            for (int i = 0; i < anchors.Length; i++)
            {
                var element = specs.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("bone").stringValue = anchors[i].bone;
                element.FindPropertyRelative("localOffset").vector3Value = anchors[i].localOffset;
            }
            so.FindProperty("radius").floatValue = Radius;
            so.FindProperty("sides").intValue = Sides;
            so.FindProperty("fittingRadius").floatValue = FittingRadius;
            so.FindProperty("fittingLength").floatValue = FittingLength;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Darker, more saturated rubber version of the team colour.
        public static Color RubberColor(string team)
        {
            var source = AssetDatabase.LoadAssetAtPath<Material>(LookDevCharacterHQCreator.OutfitMaterialPath(team));
            bool found = source != null && source.HasProperty("_TeamColor");
            if (!found)
                Debug.LogWarning($"HQ hose: no outfit _TeamColor for team {team}, using grey.");
            Color team0 = found ? source.GetColor("_TeamColor") : Color.gray;
            Color.RGBToHSV(team0, out float h, out float s, out float v);
            return Color.HSVToRGB(h, Mathf.Clamp01(s * RubberSaturation), v * RubberValue);
        }

        public static string TeamOf(string kidName)
        {
            if (!kidName.StartsWith(KidPrefix))
                return null;
            string rest = kidName.Substring(KidPrefix.Length);
            int cut = rest.IndexOf('_');
            return cut < 0 ? rest : rest.Substring(0, cut);
        }

        [MenuItem("Tools/Art/Attach HQ Water Hoses In Stylized Scene")]
        public static void AttachToScene()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                Debug.LogError("Attach HQ Water Hoses: run Tools/Art/Create HQ Water Hose (LookDev) first.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.OpenScene(LookDevStylizedSceneCreator.ScenePath, OpenSceneMode.Single);
            var root = LookDevCharacterHQCreator.FindRoot(scene, LookDevCharacterHQCreator.ScenesRootName);
            if (root == null)
            {
                Debug.LogError("Attach HQ Water Hoses: the scene has no HQ Characters root.");
                return;
            }

            var hosePrefab = prefab.GetComponent<WaterHose>();
            int attached = 0;
            foreach (Transform kid in root.transform)
            {
                string team = TeamOf(kid.name);
                var material = team != null ? AssetDatabase.LoadAssetAtPath<Material>(HoseMaterialPath(team)) : null;
                if (material == null)
                    continue;
                RemoveHose(kid);
                var hose = WaterHose.Attach(hosePrefab, kid);
                if (hose == null)
                {
                    Debug.LogError($"Attach HQ Water Hoses: could not attach to {kid.name}.");
                    return;
                }
                hose.GetComponent<MeshRenderer>().sharedMaterial = material;
                attached++;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"Attach HQ Water Hoses: {attached} kids have a hose.");
        }

        // Remove an earlier hose and its anchors so a re-run with new anchors gives the same result.
        static void RemoveHose(Transform kid)
        {
            foreach (var hose in kid.GetComponentsInChildren<WaterHose>(true))
                Object.DestroyImmediate(hose.gameObject);
            var anchors = new List<GameObject>();
            foreach (var t in kid.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("HoseAnchor_"))
                    anchors.Add(t.gameObject);
            foreach (var anchor in anchors)
                Object.DestroyImmediate(anchor);
        }

        // Batchmode entry: Unity.exe -executeMethod WaterWar.Art.Editor.LookDevCharacterHQHoseCreator.RunBatch
        public static void RunBatch()
        {
            CreateHoseAssets();
            AttachToScene();
        }
    }
}
#endif
