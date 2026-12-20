#if !UNITY_SERVER
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using WaterWar.Client.Effects;
using WaterWar.Gameplay.Player;

namespace WaterWar.Art.Editor
{
    // Measure how far the hose centerline stays from the skinned body and the pistol in Idle, Run and Aim poses.
    // Run it after changing the anchor offsets, the animations or the character model.
    public static class HoseClearanceCheck
    {
        const int Samples = 60;
        const float RunCycle = 0.667f;

        struct Pose
        {
            public string Name;
            public float RunBlend;
            public float AimWeight;
            public float Time;
        }

        public struct Result
        {
            public string Pose;
            public float BodyClearance;
            public float PistolClearance;
            public float MinBendRadius;
            public float Length;
            public string Worst;
        }

        [MenuItem("Tools/Art/Check Hose Clearance")]
        public static void Run()
        {
            var hose = AssetDatabase.LoadAssetAtPath<GameObject>(HoseCreator.PrefabPath);
            if (hose == null)
            {
                Debug.LogError("Check Hose Clearance: run Tools/Art/Create Water Hose first.");
                return;
            }

            var results = Evaluate(hose.GetComponent<WaterHose>().AnchorSpecs, hose.GetComponent<WaterHose>().Radius, hose.GetComponent<WaterHose>().FittingLength);
            Debug.Log(Format(results));
        }

        public static string Format(List<Result> results)
        {
            var sb = new StringBuilder("Hose clearance (m, centerline distance minus radius; negative means clipping)\n");
            foreach (var r in results)
                sb.AppendLine($"{r.Pose,-16} body {r.BodyClearance,7:F3}  pistol {r.PistolClearance,7:F3}  bend {r.MinBendRadius,6:F3}  length {r.Length:F2}  worst: {r.Worst}");
            return sb.ToString();
        }

        public static List<Result> Evaluate(WaterHose.AnchorSpec[] specs, float radius, float fittingLength)
        {
            var all = Evaluate(new List<WaterHose.AnchorSpec[]> { specs }, radius, fittingLength);
            return all.Count > 0 ? all[0] : new List<Result>();
        }

        /// <summary>Measure several anchor layouts against the same sampled poses; one result list per layout.</summary>
        public static List<List<Result>> Evaluate(IList<WaterHose.AnchorSpec[]> candidates, float radius, float fittingLength)
        {
            var results = new List<List<Result>>();
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(HoseCreator.PlayerPath);
            var pistol = AssetDatabase.LoadAssetAtPath<GameObject>(HoseCreator.PistolPath);
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(HoseCreator.ControllerPath);
            if (player == null || pistol == null || controller == null)
            {
                Debug.LogError("Check Hose Clearance: a required asset is missing.");
                return results;
            }

            var root = Object.Instantiate(player);
            try
            {
                var animator = root.GetComponentInChildren<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                var bones = new Dictionary<string, Transform>();
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    bones[t.name] = t;

                if (!bones.ContainsKey("WeaponSocket"))
                {
                    Debug.LogError("Check Hose Clearance: WeaponSocket bone not found on the player.");
                    return results;
                }

                if (!Mathf.Approximately(root.transform.lossyScale.x, 1f))
                    Debug.LogWarning($"Check Hose Clearance: player root scale is {root.transform.lossyScale}; hose radius is local and will scale with it.");
                else
                    Debug.Log("Check Hose Clearance: player root scale is 1.");

                foreach (var candidate in candidates)
                    foreach (var spec in candidate)
                        if (!bones.ContainsKey(spec.bone))
                        {
                            Debug.LogError($"Check Hose Clearance: bone '{spec.bone}' not found on the player.");
                            return results;
                        }

                var pistolInstance = Object.Instantiate(pistol, bones["WeaponSocket"]);
                pistolInstance.transform.localPosition = Vector3.zero;
                pistolInstance.transform.localRotation = Quaternion.identity;

                var anchorSets = new List<Transform[]>();
                foreach (var specs in candidates)
                {
                    var anchors = new Transform[specs.Length];
                    for (int i = 0; i < specs.Length; i++)
                    {
                        anchors[i] = new GameObject("anchor" + i).transform;
                        anchors[i].SetParent(bones[specs[i].bone], false);
                        anchors[i].localPosition = specs[i].localOffset;
                    }
                    anchorSets.Add(anchors);
                    results.Add(new List<Result>());
                }

                var poses = new List<Pose>();
                for (int i = 0; i < 3; i++)
                    poses.Add(new Pose { Name = "Idle t=" + (0.5f * i), RunBlend = 0f, AimWeight = 0f, Time = 0.5f * i });
                for (int i = 0; i < 8; i++)
                    poses.Add(new Pose { Name = "Run " + i + "/8", RunBlend = 1f, AimWeight = 0f, Time = RunCycle * i / 8f });
                for (int i = 0; i < 4; i++)
                    poses.Add(new Pose { Name = "Aim t=" + (0.25f * i), RunBlend = 0f, AimWeight = 1f, Time = 0.25f * i });
                for (int i = 0; i < 4; i++)
                    poses.Add(new Pose { Name = "AimRun " + i + "/4", RunBlend = 1f, AimWeight = 1f, Time = RunCycle * i / 4f });

                int aimLayer = animator.GetLayerIndex(PlayerAnimationDriver.AimLayerName);
                if (aimLayer < 0)
                {
                    Debug.LogError($"Check Hose Clearance: animator controller has no '{PlayerAnimationDriver.AimLayerName}' layer.");
                    return results;
                }
                var skinned = root.GetComponentsInChildren<SkinnedMeshRenderer>();
                var bodyTriangles = new List<Vector3>();
                var pistolTriangles = new List<Vector3>();
                var points = new Vector3[Samples];

                foreach (var pose in poses)
                {
                    animator.Rebind();
                    animator.SetFloat(PlayerAnimationDriver.RunBlendParameter, pose.RunBlend);
                    animator.SetFloat(PlayerAnimationDriver.PlaybackSpeedParameter, 1f);
                    animator.SetLayerWeight(aimLayer, pose.AimWeight);
                    animator.Update(0f);
                    animator.Update(pose.Time);

                    bodyTriangles.Clear();
                    pistolTriangles.Clear();
                    foreach (var smr in skinned)
                        CollectBodyTriangles(smr, bodyTriangles);
                    foreach (var mf in pistolInstance.GetComponentsInChildren<MeshFilter>())
                        CollectMeshTriangles(mf.sharedMesh, mf.transform.localToWorldMatrix, pistolTriangles);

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

                        var result = new Result { Pose = pose.Name, Length = length, BodyClearance = float.MaxValue, PistolClearance = float.MaxValue };
                        float travelled = 0f;
                        for (int i = 0; i < Samples; i++)
                        {
                            if (i > 0)
                                travelled += Vector3.Distance(points[i - 1], points[i]);
                            if (travelled < fittingLength || length - travelled < fittingLength)
                                continue;

                            float body = MinDistance(points[i], bodyTriangles) - radius;
                            float gun = MinDistance(points[i], pistolTriangles) - radius;
                            if (body < result.BodyClearance)
                            {
                                result.BodyClearance = body;
                                result.Worst = $"s={travelled / length:F2} at {root.transform.InverseTransformPoint(points[i]):F2}";
                            }
                            result.PistolClearance = Mathf.Min(result.PistolClearance, gun);
                        }
                        result.MinBendRadius = MinBendRadius(points, length, fittingLength, out float bendAt);
                        result.Worst += $" bendAt s={bendAt:F2}";
                        results[c].Add(result);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            return results;
        }

        // Smallest circumradius through points two samples apart, ignoring the collars at both ends.
        internal static float MinBendRadius(Vector3[] points, float length, float fittingLength, out float at)
        {
            float min = float.MaxValue;
            at = 0f;
            float travelled = 0f;
            for (int i = 1; i < points.Length; i++)
            {
                travelled += Vector3.Distance(points[i - 1], points[i]);
                if (i < 2 || i > points.Length - 3 || travelled < fittingLength || length - travelled < fittingLength)
                    continue;

                Vector3 a = points[i - 2], b = points[i], c = points[i + 2];
                float ab = (b - a).magnitude, bc = (c - b).magnitude, ca = (a - c).magnitude;
                float area2 = Vector3.Cross(b - a, c - a).magnitude;
                if (area2 > 1e-9f)
                    {
                    float radius = ab * bc * ca / (2f * area2);
                    if (radius < min)
                    {
                        min = radius;
                        at = travelled / length;
                    }
                }
            }
            return min;
        }

        static void CollectBodyTriangles(SkinnedMeshRenderer smr, List<Vector3> output)
        {
            var baked = new Mesh();
            smr.BakeMesh(baked);
            var materials = smr.sharedMaterials;
            var matrix = smr.transform.localToWorldMatrix;
            var vertices = baked.vertices;
            for (int sub = 0; sub < baked.subMeshCount; sub++)
            {
                // Skip the tank: the hose starts on it.
                if (sub < materials.Length && materials[sub] != null && materials[sub].name == "M_BackpackTank")
                    continue;

                var indices = baked.GetTriangles(sub);
                foreach (int index in indices)
                    output.Add(matrix.MultiplyPoint3x4(vertices[index]));
            }
            Object.DestroyImmediate(baked);
        }

        internal static void CollectMeshTriangles(Mesh mesh, Matrix4x4 matrix, List<Vector3> output)
        {
            var vertices = mesh.vertices;
            foreach (int index in mesh.triangles)
                output.Add(matrix.MultiplyPoint3x4(vertices[index]));
        }

        internal static float MinDistance(Vector3 p, List<Vector3> triangles)
        {
            float best = float.MaxValue;
            for (int i = 0; i + 2 < triangles.Count; i += 3)
            {
                Vector3 closest = ClosestPointOnTriangle(p, triangles[i], triangles[i + 1], triangles[i + 2]);
                best = Mathf.Min(best, (p - closest).sqrMagnitude);
            }
            return Mathf.Sqrt(best);
        }

        // Real-Time Collision Detection, section 5.1.5.
        static Vector3 ClosestPointOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) return a;
            Vector3 bp = p - b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) return b;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f)
                return a + ab * (d1 / (d1 - d3));
            Vector3 cp = p - c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) return c;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f)
                return a + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f)
                return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            float denom = 1f / (va + vb + vc);
            return a + ab * (vb * denom) + ac * (vc * denom);
        }

        // Batchmode entry: Unity.exe -executeMethod WaterWar.Art.Editor.HoseClearanceCheck.RunBatch
        public static void RunBatch() => Run();
    }
}
#endif
