#if !UNITY_SERVER
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using WaterWar.Client.Effects;
using WaterWar.Client.LookDev;
using WaterWar.Gameplay.Player;

namespace WaterWar.Art.Editor
{
    // Measure and capture the HQ water hose. Verify logs where the anchors land against the tank bottom ring and the grip butt;
    // Evaluate samples Idle, HQ_Run (8), Aim (4) and HQ_JumpPreview (8) for any number of anchor layouts. Capture needs a graphics device.
    public static class LookDevCharacterHQHoseCheck
    {
        const int Samples = 120;
        const int RunFrames = 8;
        const int JumpFrames = 8;
        const string ShotDirVariable = "LOOKDEV_SHOT_DIR";
        // Pistol handle axis in prefab space, bottom to top (see LookDevCharacterHQCreator.HeldPistolOffset).
        static readonly Vector3 PistolUp = new Vector3(0f, 0.941f, 0.339f);

        public struct Result
        {
            public string Pose;
            public float Body;      // Hose centreline to body (hands included, tank excluded) minus the hose radius, collars excluded.
            public float Fitting;   // Collar zones to body minus the collar radius.
            public float Pistol;
            public float Bend;
            public float Length;
            public string Worst;
        }

        struct PoseSpec
        {
            public string Name;
            public bool Jump;
            public float RunBlend, Aim, Time;
        }

        sealed class Rig
        {
            public GameObject Root;
            public Animator Animator;
            public GameObject Pistol;
            public Dictionary<string, Transform> Bones = new Dictionary<string, Transform>();
            public RuntimeAnimatorController Locomotion, JumpController;
            public AnimationClip RunClip, JumpClip;
        }

        static Rig BuildRig()
        {
            var kid = AssetDatabase.LoadAssetAtPath<GameObject>(LookDevCharacterHQCreator.PrefabPath);
            var pistol = AssetDatabase.LoadAssetAtPath<GameObject>(LookDevPistolHQCreator.PrefabPath);
            var rig = new Rig
            {
                Locomotion = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(LookDevCharacterHQGripCreator.ControllerPath),
                JumpController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(LookDevCharacterHQJumpImporter.PreviewControllerPath),
                JumpClip = LookDevCharacterHQJumpImporter.LoadClip("HQ_JumpPreview"),
            };
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(LookDevCharacterHQRunImporter.ClipFbxPath))
                if (asset is AnimationClip c && c.name == LookDevCharacterHQRunImporter.ClipName)
                    rig.RunClip = c;
            if (kid == null || pistol == null || rig.Locomotion == null || rig.JumpController == null || rig.JumpClip == null || rig.RunClip == null)
            {
                Debug.LogError("HQ hose check: a required asset is missing (kid, pistol, controllers or clips).");
                return null;
            }
            rig.Root = Object.Instantiate(kid);
            rig.Animator = rig.Root.GetComponentInChildren<Animator>();
            rig.Animator.applyRootMotion = false;
            rig.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var t in rig.Root.GetComponentsInChildren<Transform>(true))
                rig.Bones[t.name] = t;
            rig.Pistol = Object.Instantiate(pistol, rig.Bones[LookDevCharacterHQCreator.WeaponSocketName]);
            rig.Pistol.transform.localPosition = LookDevCharacterHQCreator.HeldPistolOffset;
            rig.Pistol.transform.localRotation = LookDevCharacterHQCreator.HeldPistolRotation;
            rig.Pistol.transform.localScale = Vector3.one * LookDevCharacterHQCreator.HeldPistolScale;
            return rig;
        }

        static void Pose(Rig rig, PoseSpec pose)
        {
            var animator = rig.Animator;
            animator.runtimeAnimatorController = pose.Jump ? rig.JumpController : rig.Locomotion;
            animator.Rebind();
            if (!pose.Jump)
            {
                animator.SetFloat(PlayerAnimationDriver.RunBlendParameter, pose.RunBlend);
                animator.SetFloat(PlayerAnimationDriver.PlaybackSpeedParameter, 1f);
                animator.SetLayerWeight(animator.GetLayerIndex(PlayerAnimationDriver.AimLayerName), pose.Aim);
            }
            animator.Update(0f);
            animator.Update(pose.Time);
        }

        static List<PoseSpec> PoseList(Rig rig)
        {
            var poses = new List<PoseSpec>();
            for (int i = 0; i < 3; i++)
                poses.Add(new PoseSpec { Name = "Idle t=" + (0.5f * i), Time = 0.5f * i });
            for (int i = 0; i < RunFrames; i++)
                poses.Add(new PoseSpec { Name = $"Run {i}/{RunFrames}", RunBlend = 1f, Time = rig.RunClip.length * i / RunFrames });
            for (int i = 0; i < 4; i++)
                poses.Add(new PoseSpec { Name = "Aim t=" + (0.25f * i), Aim = 1f, Time = 0.25f * i });
            for (int i = 0; i < JumpFrames; i++)
                poses.Add(new PoseSpec { Name = $"Jump {i}/{JumpFrames}", Jump = true, Time = rig.JumpClip.length * i / JumpFrames });
            return poses;
        }

        static void CollectSkinned(Transform root, List<Vector3> body, List<Vector3> tank)
        {
            var baked = new Mesh();
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                smr.BakeMesh(baked, true);
                var matrix = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                var vertices = baked.vertices;
                var output = smr.name == "Tank" ? tank : body;
                for (int sub = 0; sub < baked.subMeshCount; sub++)
                    foreach (int index in baked.GetTriangles(sub))
                        output.Add(matrix.MultiplyPoint3x4(vertices[index]));
            }
            Object.DestroyImmediate(baked);
        }

        [MenuItem("Tools/Art/Verify HQ Water Hose Anchors")]
        public static void Verify()
        {
            var rig = BuildRig();
            if (rig == null)
                return;
            try
            {
                Pose(rig, new PoseSpec { Name = "Idle" });
                var body = new List<Vector3>();
                var tank = new List<Vector3>();
                CollectSkinned(rig.Root.transform, body, tank);
                var tankRenderers = new StringBuilder();
                foreach (var r in rig.Root.GetComponentsInChildren<Renderer>())
                    tankRenderers.Append($"{r.name}({r.GetType().Name}) ");
                Debug.Log($"HQ hose verify: renderers {tankRenderers}; tank triangles {tank.Count / 3}, body triangles {body.Count / 3}");

                if (tank.Count > 0)
                {
                    float zMin = float.MaxValue;
                    foreach (var v in tank)
                        zMin = Mathf.Min(zMin, v.y);
                    var ring = new Vector3();
                    int n = 0;
                    foreach (var v in tank)
                        if (v.y < zMin + 0.012f) { ring += v; n++; }
                    ring /= Mathf.Max(n, 1);
                    var chest = rig.Bones["Chest"];
                    Debug.Log($"HQ hose verify: tank bottom ring centre in Chest local {chest.InverseTransformPoint(ring):F3} (anchor #0 expected (0.000, -0.244, 0.080)), ring verts {n}");
                }

                var grip = Find(rig.Pistol.transform, "Grip");
                if (grip != null)
                {
                    var mesh = grip.GetComponent<MeshFilter>().sharedMesh;
                    float minProj = float.MaxValue;
                    foreach (var v in mesh.vertices)
                        minProj = Mathf.Min(minProj, Vector3.Dot(v, PistolUp));
                    var sum = Vector3.zero;
                    int n = 0;
                    foreach (var v in mesh.vertices)
                        if (Vector3.Dot(v, PistolUp) < minProj + 0.012f) { sum += v; n++; }
                    var world = grip.TransformPoint(sum / Mathf.Max(n, 1));
                    var socket = rig.Bones[LookDevCharacterHQCreator.WeaponSocketName];
                    Debug.Log($"HQ hose verify: grip butt centre in WeaponSocket local {socket.InverseTransformPoint(world):F3} (anchor #5 expected {LookDevCharacterHQHoseCreator.GripButt:F3})");
                }
                else
                {
                    Debug.LogWarning("HQ hose verify: no 'Grip' mesh found in the HQ pistol.");
                }
            }
            finally
            {
                Object.DestroyImmediate(rig.Root);
            }
        }

        static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name)
                    return t;
            return null;
        }

        public static List<List<Result>> Evaluate(IList<WaterHose.AnchorSpec[]> candidates, float radius, float fittingRadius, float fittingLength)
        {
            var results = new List<List<Result>>();
            var rig = BuildRig();
            if (rig == null)
                return results;
            try
            {
                var anchorSets = new List<Transform[]>();
                foreach (var specs in candidates)
                {
                    var anchors = new Transform[specs.Length];
                    for (int i = 0; i < specs.Length; i++)
                    {
                        anchors[i] = new GameObject("anchor" + i).transform;
                        anchors[i].SetParent(rig.Bones[specs[i].bone], false);
                        anchors[i].localPosition = specs[i].localOffset;
                    }
                    anchorSets.Add(anchors);
                    results.Add(new List<Result>());
                }

                var body = new List<Vector3>();
                var tank = new List<Vector3>();
                var pistol = new List<Vector3>();
                var points = new Vector3[Samples];
                foreach (var pose in PoseList(rig))
                {
                    Pose(rig, pose);
                    body.Clear(); tank.Clear(); pistol.Clear();
                    CollectSkinned(rig.Root.transform, body, tank);
                    foreach (var mf in rig.Pistol.GetComponentsInChildren<MeshFilter>())
                        HoseClearanceCheck.CollectMeshTriangles(mf.sharedMesh, mf.transform.localToWorldMatrix, pistol);

                    for (int c = 0; c < anchorSets.Count; c++)
                    {
                        var anchors = anchorSets[c];
                        var control = new Vector3[anchors.Length];
                        for (int i = 0; i < anchors.Length; i++)
                            control[i] = anchors[i].position;
                        HoseGeometry.SampleSpline(control, control.Length, points, Samples);
                        float length = 0f;
                        for (int i = 1; i < Samples; i++)
                            length += Vector3.Distance(points[i - 1], points[i]);

                        var result = new Result { Pose = pose.Name, Length = length, Body = float.MaxValue, Fitting = float.MaxValue, Pistol = float.MaxValue };
                        float travelled = 0f;
                        for (int i = 0; i < Samples; i++)
                        {
                            if (i > 0)
                                travelled += Vector3.Distance(points[i - 1], points[i]);
                            bool collar = travelled < fittingLength || length - travelled < fittingLength;
                            float distance = HoseClearanceCheck.MinDistance(points[i], body);
                            if (collar)
                            {
                                result.Fitting = Mathf.Min(result.Fitting, distance - fittingRadius);
                                continue;
                            }
                            if (distance - radius < result.Body)
                            {
                                result.Body = distance - radius;
                                result.Worst = $"s={travelled / length:F2}";
                            }
                            result.Pistol = Mathf.Min(result.Pistol, HoseClearanceCheck.MinDistance(points[i], pistol) - radius);
                        }
                        result.Bend = HoseClearanceCheck.MinBendRadius(points, length, fittingLength, out float bendAt);
                        result.Worst += $" bendAt s={bendAt:F2}";
                        results[c].Add(result);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(rig.Root);
            }
            return results;
        }

        public static string Format(string title, List<Result> results)
        {
            var sb = new StringBuilder($"HQ hose clearance {title} (mm / cm; negative = clipping)\n");
            float body = float.MaxValue, fitting = float.MaxValue, bend = float.MaxValue;
            foreach (var r in results)
            {
                sb.AppendLine($"{r.Pose,-12} body {r.Body * 1000f,6:F1}  collar {r.Fitting * 1000f,6:F1}  pistol {r.Pistol * 1000f,6:F1}  bend {r.Bend * 100f,5:F1}  len {r.Length:F2}  {r.Worst}");
                body = Mathf.Min(body, r.Body); fitting = Mathf.Min(fitting, r.Fitting); bend = Mathf.Min(bend, r.Bend);
            }
            sb.AppendLine($"MIN body {body * 1000f:F1} mm, collar {fitting * 1000f:F1} mm, bend {bend * 100f:F1} cm");
            return sb.ToString();
        }

        // Smallest clearances of the committed anchors over every sampled pose (metres; bend radius in metres).
        public static void MeasureFinal(out float body, out float collar, out float bend)
        {
            body = collar = bend = float.NaN;
            var all = Evaluate(new List<WaterHose.AnchorSpec[]> { LookDevCharacterHQHoseCreator.FinalAnchors },
                LookDevCharacterHQHoseCreator.Radius, LookDevCharacterHQHoseCreator.FittingRadius, LookDevCharacterHQHoseCreator.FittingLength);
            if (all.Count == 0)
                return;
            body = collar = bend = float.MaxValue;
            foreach (var r in all[0])
            {
                body = Mathf.Min(body, r.Body);
                collar = Mathf.Min(collar, r.Fitting);
                bend = Mathf.Min(bend, r.Bend);
            }
        }

        // Batchmode entry (no -nographics, no -quit): create assets, attach to the scene, final check, captures, then exit.
        public static void RunAll()
        {
            LookDevCharacterHQHoseCreator.CreateHoseAssets();
            LookDevCharacterHQHoseCreator.AttachToScene();
            RunFinal();
            Capture();
            EditorApplication.Exit(0);
        }

        [MenuItem("Tools/Art/Check HQ Water Hose Clearance")]
        public static void RunFinal()
        {
            var all = Evaluate(new List<WaterHose.AnchorSpec[]> { LookDevCharacterHQHoseCreator.FinalAnchors },
                LookDevCharacterHQHoseCreator.Radius, LookDevCharacterHQHoseCreator.FittingRadius, LookDevCharacterHQHoseCreator.FittingLength);
            if (all.Count > 0)
                Debug.Log(Format("FINAL", all[0]));
        }

        // Batchmode entry (needs a graphics device): right-side and grip close-ups of the four HQ kids; set LOOKDEV_SHOT_DIR.
        public static void Capture()
        {
            string folder = System.Environment.GetEnvironmentVariable(ShotDirVariable);
            if (string.IsNullOrEmpty(folder))
            {
                Debug.LogError($"Capture hose: set {ShotDirVariable} to an output folder.");
                return;
            }
            Directory.CreateDirectory(folder);
            EditorSceneManager.OpenScene(LookDevStylizedSceneCreator.ScenePath, OpenSceneMode.Single);
            var preview = Object.FindAnyObjectByType<LookDevPreview>();
            var camera = Camera.main;
            var rootGo = GameObject.Find(LookDevCharacterHQCreator.ScenesRootName);
            if (preview == null || camera == null || rootGo == null)
            {
                Debug.LogError("Capture hose: needs LookDevPreview, a main camera and the HQ Characters root.");
                return;
            }
            var so = new SerializedObject(preview);
            var sun = (Light)so.FindProperty("sun").objectReferenceValue;
            var volume = (Volume)so.FindProperty("volume").objectReferenceValue;
            var mood = (LookDevMood)so.FindProperty("moods").GetArrayElementAtIndex(0).objectReferenceValue;
            const int w = 520, h = 700;
            var sky = new Material(RenderSettings.skybox);
            var texture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var tile = new Texture2D(w, h, TextureFormat.RGB24, false);
            var kids = new List<Transform>();
            foreach (Transform kid in rootGo.transform)
                if (LookDevCharacterHQHoseCreator.TeamOf(kid.name) != null)
                    kids.Add(kid);
            var side = new Texture2D(w * kids.Count, h, TextureFormat.RGB24, false);
            var grip = new Texture2D(w * kids.Count, h, TextureFormat.RGB24, false);
            var back = new Texture2D(w * kids.Count, h, TextureFormat.RGB24, false);
            try
            {
                mood.Apply(sun, volume, sky);
                camera.targetTexture = texture;
                for (int k = 0; k < kids.Count; k++)
                {
                    var kid = kids[k];
                    foreach (var other in kids)
                        other.gameObject.SetActive(other == kid);
                    var animator = kid.GetComponentInChildren<Animator>();
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.Rebind();
                    var posePreview = kid.GetComponent<HosePosePreview>();
                    if (posePreview != null)
                        posePreview.Apply();
                    animator.Update(0f);
                    animator.Update(posePreview != null ? 0.25f : 14f / 30f);
                    var hose = kid.GetComponentInChildren<WaterHose>();
                    Debug.Log($"Capture hose: {kid.name} hose={(hose != null ? hose.name : "MISSING")}");
                    if (hose != null)
                        hose.Rebuild();

                    var hips = animator.GetBoneTransform(HumanBodyBones.Hips).position + Vector3.up * 0.15f;
                    Render(camera, texture, tile, side, k * w, hips + kid.right * 2.4f, hips, 32f);
                    var socket = Find(kid, LookDevCharacterHQCreator.WeaponSocketName);
                    var target = socket.position + Vector3.down * 0.08f;
                    Render(camera, texture, tile, grip, k * w, target + kid.right * 0.55f + Vector3.up * 0.1f, target, 28f);
                    Render(camera, texture, tile, back, k * w, hips - kid.forward * 2.4f + kid.right * 0.8f, hips, 32f);
                }
                File.WriteAllBytes(Path.Combine(folder, "hose_right_side.png"), side.EncodeToPNG());
                File.WriteAllBytes(Path.Combine(folder, "hose_grip_end.png"), grip.EncodeToPNG());
                File.WriteAllBytes(Path.Combine(folder, "hose_back.png"), back.EncodeToPNG());
                Debug.Log($"Capture hose: done, {folder}");
            }
            finally
            {
                camera.targetTexture = null;
                texture.Release();
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(tile);
                Object.DestroyImmediate(side);
                Object.DestroyImmediate(grip);
                Object.DestroyImmediate(back);
                Object.DestroyImmediate(sky);
                EditorSceneManager.OpenScene(LookDevStylizedSceneCreator.ScenePath, OpenSceneMode.Single);
            }
        }

        static void Render(Camera camera, RenderTexture texture, Texture2D tile, Texture2D sheet, int x, Vector3 position, Vector3 target, float fov)
        {
            camera.transform.position = position;
            camera.transform.LookAt(target);
            camera.fieldOfView = fov;
            camera.Render();
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = texture;
            tile.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            tile.Apply();
            RenderTexture.active = previous;
            sheet.SetPixels(x, 0, texture.width, texture.height, tile.GetPixels());
        }
    }
}
#endif
