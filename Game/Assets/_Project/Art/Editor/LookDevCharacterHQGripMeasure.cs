#if !UNITY_SERVER
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WaterWar.Client.Effects;

namespace WaterWar.Art.Editor
{
    // Look-dev measurement: logs pistol slices and handle axis (prefab space), plus hand pose, grip axis and loop centre
    // (WeaponSocket space) for Idle, Run frames and Aim. Used to tune LookDevCharacterHQCreator.HeldPistolOffset.
    public static class LookDevCharacterHQGripMeasure
    {
        static readonly string[] FistBones =
        {
            "RightHand", "RightMiddleProximal", "RightMiddleIntermediate", "RightRingProximal", "RightRingIntermediate",
            "RightLittleProximal", "RightLittleIntermediate", "RightThumbProximal", "RightIndexProximal", "RightIndexIntermediate", "RightIndexDistal",
            "RightMiddleDistal",
        };

        public static void Measure()
        {
            MeasurePistol();
            EditorSceneManager.OpenScene(LookDevStylizedSceneCreator.ScenePath, OpenSceneMode.Single);
            var root = GameObject.Find(LookDevCharacterHQCreator.ScenesRootName).transform;
            // Idle = Pink, Run = Green, Aim = Yellow (see TeamPoses).
            SamplePose(root.Find("SplashKid_Pink"), "idle", new[] { 0f });
            SamplePose(root.Find("SplashKid_Yellow"), "aim", new[] { 0f });
            SamplePose(root.Find("SplashKid_Green"), "run", new[] { 0f, 2f, 4f, 5.5f, 8f, 10f });
        }

        static void MeasurePistol()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LookDevPistolHQCreator.PrefabPath);
            var pts = new List<Vector3>();
            foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                foreach (var v in filter.sharedMesh.vertices)
                    pts.Add(m.MultiplyPoint3x4(v));
            }
            var sb = new StringBuilder("PistolSlices (prefab local, y slices of 1 cm): y | n | x range | z range\n");
            var all = new Bounds(pts[0], Vector3.zero);
            foreach (var p in pts) all.Encapsulate(p);
            sb.AppendLine($"Bounds min={all.min:F4} max={all.max:F4}");
            for (float y = Mathf.Floor(all.min.y * 100f) / 100f; y < all.max.y; y += 0.01f)
            {
                int n = 0;
                Vector3 lo = Vector3.one * 9f, hi = Vector3.one * -9f;
                foreach (var p in pts)
                {
                    if (p.y < y || p.y >= y + 0.01f) continue;
                    n++;
                    lo = Vector3.Min(lo, p);
                    hi = Vector3.Max(hi, p);
                }
                if (n > 0)
                    sb.AppendLine($"  y={y:F2} n={n} x=[{lo.x:F3},{hi.x:F3}] z=[{lo.z:F3},{hi.z:F3}]");
            }
            var muzzle = LookDevCharacterHQCreator.FindChild(prefab.transform, "Muzzle");
            sb.AppendLine($"Muzzle local={(muzzle != null ? muzzle.localPosition : Vector3.zero):F4}");
            Debug.Log(sb.ToString());

            // Handle = vertices under the body and behind the trigger guard; power iteration on the covariance gives the axis.
            var dump = new StringBuilder("HandleVerts (x >= 0.012, y in [-0.1, -0.02]):\n");
            var seen = new HashSet<string>();
            foreach (var p in pts)
            {
                if (p.x < 0.012f || p.y > -0.02f || p.y < -0.1f) continue;
                string key = $"({p.x:F3},{p.y:F3},{p.z:F3})";
                if (seen.Add(key)) dump.Append(key + " ");
            }
            Debug.Log(dump.ToString());
            var handle = pts.FindAll(p => p.y < -0.045f && p.z < 0.012f);
            var centre = Vector3.zero;
            foreach (var p in handle) centre += p;
            centre /= handle.Count;
            float xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
            var lo2 = Vector3.one * 9f;
            var hi2 = Vector3.one * -9f;
            foreach (var p in handle)
            {
                var d = p - centre;
                xx += d.x * d.x; xy += d.x * d.y; xz += d.x * d.z; yy += d.y * d.y; yz += d.y * d.z; zz += d.z * d.z;
                lo2 = Vector3.Min(lo2, p);
                hi2 = Vector3.Max(hi2, p);
            }
            var axis = Vector3.up;
            for (int i = 0; i < 50; i++)
                axis = new Vector3(xx * axis.x + xy * axis.y + xz * axis.z, xy * axis.x + yy * axis.y + yz * axis.z, xz * axis.x + yz * axis.y + zz * axis.z).normalized;
            if (axis.y < 0f)
                axis = -axis;
            Debug.Log($"PistolHandle n={handle.Count} centroid={centre:F4} axis(up)={axis:F4} min={lo2:F4} max={hi2:F4}");
        }

        static void SamplePose(Transform kid, string label, float[] frames)
        {
            var animator = kid.GetComponentInChildren<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            kid.GetComponent<HosePosePreview>().Apply();
            animator.Update(0f);
            var socket = LookDevCharacterHQCreator.FindChild(kid, LookDevCharacterHQCreator.WeaponSocketName);
            float previous = 0f;
            foreach (float frame in frames)
            {
                animator.Update((frame - previous) / 30f);
                previous = frame;
                var sb = new StringBuilder($"HandPose {label} f={frame}: ");
                foreach (string name in FistBones)
                {
                    var bone = LookDevCharacterHQCreator.FindChild(kid, name);
                    var local = socket.InverseTransformPoint(bone.position);
                    sb.Append($"{name}=({local.x:F4},{local.y:F4},{local.z:F4}) ");
                }
                sb.Append(FingerLoops(kid, socket));
                Debug.Log(sb.ToString());
            }
        }

        // Grip axis = mean normal of the curl planes of Middle/Ring/Little (proximal, intermediate, distal);
        // loop centre = circle centre of the three joints in the plane perpendicular to that axis, at the mean knuckle height.
        static string FingerLoops(Transform kid, Transform socket)
        {
            Vector3 L(string n) => socket.InverseTransformPoint(LookDevCharacterHQCreator.FindChild(kid, n).position);
            var normal = Vector3.zero;
            foreach (string f in new[] { "Middle", "Ring", "Little" })
            {
                var a = L("Right" + f + "Proximal");
                var b = L("Right" + f + "Intermediate");
                var c = L("Right" + f + "Distal");
                var n = Vector3.Cross(b - a, c - b).normalized;
                if (n.y < 0f)
                    n = -n;
                normal += n;
            }
            var g = normal.normalized;
            var centre = Vector3.zero;
            float h = 0f;
            foreach (string f in new[] { "Middle", "Ring", "Little" })
            {
                var a = L("Right" + f + "Proximal");
                var b = L("Right" + f + "Intermediate");
                var c = L("Right" + f + "Distal");
                centre += CircleCentre(Vector3.ProjectOnPlane(a, g), Vector3.ProjectOnPlane(b, g), Vector3.ProjectOnPlane(c, g));
                h += Vector3.Dot(a, g);
            }
            centre /= 3f;
            h /= 3f;
            var target = centre + g * h;
            return $"GripAxis={g:F4} LoopCentre={target:F4} IndexIntermediate={L("RightIndexIntermediate"):F4} IndexDistal={L("RightIndexDistal"):F4}";
        }

        static Vector3 CircleCentre(Vector3 a, Vector3 b, Vector3 c)
        {
            var ab = b - a;
            var ac = c - a;
            var abxac = Vector3.Cross(ab, ac);
            var toCentre = (Vector3.Cross(abxac, ab) * ac.sqrMagnitude + Vector3.Cross(ac, abxac) * ab.sqrMagnitude) / (2f * abxac.sqrMagnitude);
            return a + toCentre;
        }
    }
}
#endif
