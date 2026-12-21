#if !UNITY_SERVER
using System.Collections.Generic;
using System.Text;
using WaterWar.Client.Effects;
using UnityEditor;
using UnityEngine;

namespace WaterWar.Art.Editor
{
    // Find the pistol offset and scale that bury the handle inside the closed fist of the HQ kid.
    // Build a field of "how enclosed by the hand mesh" (ray fan against hand triangles) in WeaponSocket space for the Idle pose
    // with the Grip layer, then score candidate placements. Batchmode entry: -executeMethod WaterWar.Art.Editor.LookDevCharacterHQFistFit.Run
    public static class LookDevCharacterHQFistFit
    {
        const float Cell = 0.004f;
        const float Reach = 0.07f;
        static readonly Vector3 FieldMin = new Vector3(-0.05f, -0.09f, -0.06f);
        const int N = 32;

        struct Tri { public Vector3 a, b, c; }

        public static void Run()
        {
            var kidPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LookDevCharacterHQCreator.PrefabPath);
            var pistols = new List<(string label, GameObject prefab)> { ("current", AssetDatabase.LoadAssetAtPath<GameObject>(LookDevPistolHQCreator.PrefabPath)) };
            string comparePath = System.Environment.GetEnvironmentVariable("FISTFIT_COMPARE_FBX");
            if (!string.IsNullOrEmpty(comparePath))
            {
                var comparePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(comparePath);
                if (comparePrefab == null)
                    Debug.LogError("FistFit: FISTFIT_COMPARE_FBX could not be loaded, skipping compare: " + comparePath);
                else
                    pistols.Add(("compare", comparePrefab));
            }
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(LookDevCharacterHQGripCreator.ControllerPath);
            var kid = Object.Instantiate(kidPrefab);
            var animator = kid.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            animator.Update(0f);
            animator.Update(0.1f);
            var socket = LookDevCharacterHQCreator.FindChild(kid.transform, LookDevCharacterHQCreator.WeaponSocketName);
            var toSocket = socket.worldToLocalMatrix;

            var tris = new List<Tri>();
            var baked = new Mesh();
            foreach (var smr in kid.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.name == "Tank") continue;
                smr.BakeMesh(baked, true);
                var m = toSocket * Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                var v = baked.vertices;
                for (int s = 0; s < baked.subMeshCount; s++)
                {
                    var idx = baked.GetTriangles(s);
                    for (int i = 0; i < idx.Length; i += 3)
                    {
                        var t = new Tri { a = m.MultiplyPoint3x4(v[idx[i]]), b = m.MultiplyPoint3x4(v[idx[i + 1]]), c = m.MultiplyPoint3x4(v[idx[i + 2]]) };
                        if (Near(t.a) || Near(t.b) || Near(t.c)) tris.Add(t);
                    }
                }
            }
            Debug.Log($"FistFit: hand-area triangles {tris.Count}");

            var dirs = new Vector3[N];
            for (int i = 0; i < N; i++)
            {
                float y = 1f - 2f * (i + 0.5f) / N;
                float r = Mathf.Sqrt(1f - y * y);
                float phi = i * 2.399963f;
                dirs[i] = new Vector3(Mathf.Cos(phi) * r, y, Mathf.Sin(phi) * r);
            }
            int nx = 25, ny = 50, nz = 30;
            var field = new float[nx * ny * nz];
            for (int x = 0; x < nx; x++)
                for (int y = 0; y < ny; y++)
                    for (int z = 0; z < nz; z++)
                    {
                        var p = FieldMin + new Vector3(x, y, z) * Cell;
                        int hit = 0;
                        for (int d = 0; d < N; d++)
                            if (Occluded(tris, p, dirs[d])) hit++;
                        field[(x * ny + y) * nz + z] = hit / (float)N;
                    }
            float Occ(Vector3 p)
            {
                var q = (p - FieldMin) / Cell;
                int x = Mathf.RoundToInt(q.x), y = Mathf.RoundToInt(q.y), z = Mathf.RoundToInt(q.z);
                if (x < 0 || y < 0 || z < 0 || x >= nx || y >= ny || z >= nz) return 0f;
                return field[(x * ny + y) * nz + z];
            }

            foreach (var (label, pistolPrefab) in pistols)
            {
            // Pistol parts in prefab space.
            var handle = new List<Vector3>();
            var frame = new List<Vector3>();
            var trigger = new List<Vector3>();
            var names = new StringBuilder("FistFit pistol parts: ");
            foreach (var mf in pistolPrefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = pistolPrefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                var list = mf.name == "Grip" ? handle : mf.name.Contains("Trigger") && !mf.name.Contains("Guard") ? trigger : frame;
                names.Append($"{mf.name}({mf.sharedMesh.vertexCount}) ");
                foreach (var v in mf.sharedMesh.vertices) list.Add(m.MultiplyPoint3x4(v));
            }
            Debug.Log(names.ToString());
            var up = new Vector3(0f, 0.941f, 0.339f);
            float top = float.MinValue, bottom = float.MaxValue;
            foreach (var p in handle) { top = Mathf.Max(top, Vector3.Dot(p, up)); bottom = Mathf.Min(bottom, Vector3.Dot(p, up)); }
            var upper = handle.FindAll(p => Vector3.Dot(p, up) > top - 0.4f * (top - bottom));
            var frameTop = frame.FindAll(p => Vector3.Dot(p, up) > top - 0.01f);
            Debug.Log($"FistFit: handle verts {handle.Count} upper {upper.Count} trigger {trigger.Count} frame {frame.Count}, handle proj [{bottom:F4},{top:F4}]");

            var index = socket.InverseTransformPoint(LookDevCharacterHQCreator.FindChild(kid.transform, "RightIndexIntermediate").position);
            var indexD = socket.InverseTransformPoint(LookDevCharacterHQCreator.FindChild(kid.transform, "RightIndexDistal").position);
            Debug.Log($"FistFit: index intermediate {index:F4} distal {indexD:F4}");

            var lower = handle.FindAll(p => Vector3.Dot(p, up) <= top - 0.4f * (top - bottom));

            float Score(Vector3 off, float s, out string detail)
            {
                float hu = 0f, ha = 0f, fb = 0f;
                foreach (var p in upper) hu += Occ(off + s * p);
                hu /= upper.Count;
                int stride = Mathf.Max(1, handle.Count / 300), n = 0;
                for (int i = 0; i < handle.Count; i += stride) { ha += Occ(off + s * handle[i]); n++; }
                ha /= n;
                foreach (var p in frameTop) fb += Occ(off + s * p) > 0.7f ? 1f : 0f;
                fb /= Mathf.Max(1, frameTop.Count);
                // Lower handle: mean enclosure and the fraction of vertices outside the fist (enclosure below 0.15).
                float hl = 0f, exposed = 0f;
                foreach (var p in lower) { float o = Occ(off + s * p); hl += o; if (o < 0.15f) exposed += 1f; }
                hl /= Mathf.Max(1, lower.Count);
                exposed /= Mathf.Max(1, lower.Count);
                var tc = Vector3.zero;
                foreach (var p in trigger) tc += p;
                tc = off + s * (tc / Mathf.Max(1, trigger.Count));
                float td = Mathf.Min(Vector3.Distance(tc, index), Vector3.Distance(tc, indexD));
                float gap = FingerGap(trigger, off, s, index, indexD);
                detail = $"upper {hu:F2} all {ha:F2} frameBuried {fb:F2} trigDist {td * 100f:F1}cm fingerGap {gap * 100f:F1}cm lower {hl:F2} lowerExposed {exposed:F2}";
                return hu + 0.3f * ha - 1.5f * fb - 4f * Mathf.Max(0f, gap) - 0.2f * (s - 1f);
            }

            Score(LookDevCharacterHQCreator.HeldPistolOffset, LookDevCharacterHQCreator.HeldPistolScale, out string cur);
            Debug.Log($"FistFit[{label}]: CURRENT {LookDevCharacterHQCreator.HeldPistolOffset:F4} s={LookDevCharacterHQCreator.HeldPistolScale} -> {cur}");

            var results = new List<(float score, Vector3 off, float s, string d)>();
            foreach (float s in new[] { 1f, 1.1f, 1.2f, 1.3f })
                for (float x = -0.035f; x <= 0.015f; x += 0.002f)
                    for (float y = 0.0f; y <= 0.1f; y += 0.002f)
                        for (float z = -0.02f; z <= 0.05f; z += 0.002f)
                        {
                            var off = new Vector3(x, y, z);
                            float sc = Score(off, s, out string d);
                            results.Add((sc, off, s, d));
                        }
            results.Sort((a, b) => b.score.CompareTo(a.score));
            var sb = new StringBuilder($"FistFit[{label}] TOP:\n");
            for (int i = 0; i < 12; i++)
                sb.AppendLine($"  {results[i].score:F3} off=({results[i].off.x:F3},{results[i].off.y:F3},{results[i].off.z:F3}) s={results[i].s} {results[i].d}");
            foreach (float s in new[] { 1f, 1.1f, 1.2f, 1.3f })
            {
                var best = results.Find(r => r.s == s);
                sb.AppendLine($"  best s={s}: {best.score:F3} off=({best.off.x:F3},{best.off.y:F3},{best.off.z:F3}) {best.d}");
            }
            Debug.Log(sb.ToString());
            IndexSweep(label, kid, animator, controller, socket, trigger, frame, handle, results.Find(r => r.s == 1f).off);
            }

            Object.DestroyImmediate(baked);
            Object.DestroyImmediate(kid);
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        // Surface gap between the index finger (capsules intermediate-distal and distal-tip, radius 7 mm) and the nearest trigger vertex.
        static float FingerGap(List<Vector3> trigger, Vector3 offset, float scale, Vector3 mid, Vector3 dist)
        {
            var tip = dist + (dist - mid).normalized * 0.02f;
            float best = float.MaxValue;
            int stride = Mathf.Max(1, trigger.Count / 60);
            for (int i = 0; i < trigger.Count; i += stride)
            {
                var p = offset + scale * trigger[i];
                best = Mathf.Min(best, SegmentDistance(p, mid, dist), SegmentDistance(p, dist, tip));
            }
            return best - 0.007f;
        }

        static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-8f, ab.sqrMagnitude));
            return Vector3.Distance(p, a + ab * t);
        }

        // Try index finger muscle values on an in-memory copy of the grip clip and report the fingertip distance to the trigger and the clearance to the pistol (negative = the finger bone is inside the model).
        static void IndexSweep(string label, GameObject kid, Animator animator, RuntimeAnimatorController controller, Transform socket, List<Vector3> pistolTrigger, List<Vector3> frame, List<Vector3> handle, Vector3 offset)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(LookDevCharacterHQGripCreator.ClipPath);
            var copy = Object.Instantiate(clip);
            var overrides = new AnimatorOverrideController(controller);
            overrides[clip] = copy;
            animator.runtimeAnimatorController = overrides;
            var tc = Vector3.zero;
            foreach (var p in pistolTrigger) tc += p;
            tc = offset + tc / Mathf.Max(1, pistolTrigger.Count);
            var solid = new List<Vector3>();
            foreach (var p in frame) solid.Add(offset + p);
            foreach (var p in handle) solid.Add(offset + p);
            var sb = new StringBuilder("FistFit[" + label + "] IndexSweep (offset " + offset.ToString("F3") + "):\n");
            var rows = new List<(float score, string text)>();
            foreach (float sp in new[] { -1f, -0.8f, -0.6f, -0.3f, 0f })
                foreach (float m1 in new[] { 0.5f, 0.15f, -0.1f, -0.3f, -0.5f })
                    foreach (float m2 in new[] { 0.3f, 0.0f, -0.3f, -0.6f })
                        foreach (float m3 in new[] { 0.0f, -0.25f, -0.6f })
                        {
                        var values = new[] { m1, m2, m3 };
                        copy.SetCurve("", typeof(Animator), "RightHand.Index.Spread", new AnimationCurve(new Keyframe(0f, sp), new Keyframe(1f / 30f, sp)));
                        for (int i = 0; i < 3; i++)
                        {
                            var curve = new AnimationCurve(new Keyframe(0f, values[i]), new Keyframe(1f / 30f, values[i]));
                            copy.SetCurve("", typeof(Animator), $"RightHand.Index.{i + 1} Stretched", curve);
                        }
                        animator.Rebind();
                        animator.Update(0f);
                        animator.Update(0.1f);
                        var mid = socket.InverseTransformPoint(LookDevCharacterHQCreator.FindChild(kid.transform, "RightIndexIntermediate").position);
                        var dist = socket.InverseTransformPoint(LookDevCharacterHQCreator.FindChild(kid.transform, "RightIndexDistal").position);
                        var tip = dist + (dist - mid).normalized * 0.02f;
                        float tipD = Vector3.Distance(tc, tip);
                        float clear = float.MaxValue;
                        foreach (var j in new[] { mid, dist, tip })
                            foreach (var p in solid) clear = Mathf.Min(clear, Vector3.Distance(j, p));
                        clear -= 0.007f;
                        float gap = FingerGap(pistolTrigger, offset, 1f, mid, dist);
                        rows.Add((Mathf.Max(0f, gap) - Mathf.Min(0f, clear), $"  spread {sp:F1} m=({m1:F2},{m2:F2},{m3:F2}) gap {gap * 100f:F1}cm tip-trigger {tipD * 100f:F1}cm joint-trigger {Mathf.Min(Vector3.Distance(tc, mid), Vector3.Distance(tc, dist)) * 100f:F1}cm clearance {clear * 1000f:F1}mm"));
                    }
            rows.Sort((a, b) => a.score.CompareTo(b.score));
            for (int i = 0; i < 10; i++) sb.AppendLine(rows[i].text);
            Debug.Log(sb.ToString());
            Object.DestroyImmediate(copy);
            animator.runtimeAnimatorController = controller;
            Object.DestroyImmediate(overrides);
            animator.Rebind();
            animator.Update(0f);
            animator.Update(0.1f);
        }

        // Batchmode entry (needs a graphics device, no -nographics). Apply the placement, rebuild the hose, log the checks, capture fist close-ups.
        public static void ApplyAndCapture()
        {
            string folder = System.Environment.GetEnvironmentVariable("LOOKDEV_SHOT_DIR");
            if (string.IsNullOrEmpty(folder))
            {
                Debug.LogError("FistFit: set LOOKDEV_SHOT_DIR to the screenshot folder.");
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                return;
            }
            LookDevCharacterHQGripCreator.CreateGrip();
            LookDevCharacterHQCreator.PlaceInStylizedScene();
            LookDevCharacterHQJumpImporter.PlacePreviewKid();
            LookDevCharacterHQHoseCreator.CreateHoseAssets();
            LookDevCharacterHQHoseCreator.AttachToScene();
            LookDevCharacterHQHoseCheck.Verify();
            LookDevCharacterHQHoseCheck.RunFinal();
            var specs = new List<WaterHose.AnchorSpec[]>();
            var labels = new List<string>();
            foreach (float shift in new[] { -0.025f, -0.015f, -0.005f, 0.005f, 0.015f, 0.03f })
                foreach (float drop in new[] { 0.05f, 0.07f, 0.09f })
                {
                    specs.Add(LookDevCharacterHQHoseCreator.BuildAnchors(shift, -1f, LookDevCharacterHQHoseCreator.FinalGripShift + LookDevCharacterHQHoseCreator.FinalExitLength - shift, drop, drop));
                    labels.Add($"shift {shift:F3} drop {drop:F2}");
                }
            var all = LookDevCharacterHQHoseCheck.Evaluate(specs, LookDevCharacterHQHoseCreator.Radius, LookDevCharacterHQHoseCreator.FittingRadius, LookDevCharacterHQHoseCreator.FittingLength);
            for (int c = 0; c < all.Count; c++)
            {
                float body = 9f, collar = 9f, bend = 9f;
                foreach (var r in all[c]) { body = Mathf.Min(body, r.Body); collar = Mathf.Min(collar, r.Fitting); bend = Mathf.Min(bend, r.Bend); }
                Debug.Log($"HoseSweep {labels[c]}: body {body * 1000f:F1} mm collar {collar * 1000f:F1} mm bend {bend * 100f:F1} cm");
            }
            CaptureFist(folder);
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        static void CaptureFist(string folder)
        {
            var temp = new List<Object>();
            try
            {
                CaptureFistInto(folder, temp);
            }
            finally
            {
                RenderTexture.active = null;
                var camera = Camera.main;
                if (camera != null)
                    camera.targetTexture = null;
                foreach (var o in temp)
                {
                    if (o == null)
                        continue;
                    if (o is RenderTexture rt)
                        rt.Release();
                    Object.DestroyImmediate(o);
                }
            }
        }

        static void CaptureFistInto(string folder, List<Object> temp)
        {
            System.IO.Directory.CreateDirectory(folder);
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(LookDevStylizedSceneCreator.ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
            var preview = Object.FindAnyObjectByType<WaterWar.Client.LookDev.LookDevPreview>();
            var camera = Camera.main;
            var rootGo = GameObject.Find(LookDevCharacterHQCreator.ScenesRootName);
            var so = new SerializedObject(preview);
            var sun = (Light)so.FindProperty("sun").objectReferenceValue;
            var volume = (UnityEngine.Rendering.Volume)so.FindProperty("volume").objectReferenceValue;
            var mood = (WaterWar.Client.LookDev.LookDevMood)so.FindProperty("moods").GetArrayElementAtIndex(0).objectReferenceValue;
            const int w = 480, h = 480;
            var sky = new Material(RenderSettings.skybox);
            temp.Add(sky);
            var texture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            temp.Add(texture);
            var tile = new Texture2D(w, h, TextureFormat.RGB24, false);
            temp.Add(tile);
            mood.Apply(sun, volume, sky);
            camera.targetTexture = texture;
            var kids = new List<Transform>();
            foreach (Transform k in rootGo.transform) kids.Add(k);
            foreach (var kid in kids)
            {
                string tag = kid.name;
                foreach (var o in kids) o.gameObject.SetActive(o == kid);
                var animator = kid.GetComponentInChildren<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                var pp = kid.GetComponent<WaterWar.Client.Effects.HosePosePreview>();
                if (pp != null) pp.Apply();
                animator.Update(0f);
                animator.Update(pp != null ? 0.25f : 14f / 30f);
                var socket = LookDevCharacterHQCreator.FindChild(kid, LookDevCharacterHQCreator.WeaponSocketName);
                var target = socket.TransformPoint(new Vector3(-0.02f, 0.0f, 0.03f));
                Vector3[] axes = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back, new Vector3(-1f, -0.4f, 1f), new Vector3(1f, 0.4f, 1f) };
                var sheet = new Texture2D(w * 4, h * 2, TextureFormat.RGB24, false);
                temp.Add(sheet);
                for (int i = 0; i < axes.Length; i++)
                {
                    var dir = socket.TransformDirection(axes[i].normalized);
                    camera.transform.position = target + dir * 0.4f;
                    camera.transform.LookAt(target);
                    camera.fieldOfView = 20f;
                    camera.nearClipPlane = 0.02f;
                    camera.Render(); camera.Render();
                    var prev = RenderTexture.active;
                    RenderTexture.active = texture;
                    tile.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tile.Apply();
                    RenderTexture.active = prev;
                    sheet.SetPixels((i % 4) * w, (1 - i / 4) * h, w, h, tile.GetPixels());
                }
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, "fist_" + tag + ".png"), sheet.EncodeToPNG());
                Object.DestroyImmediate(sheet);
            }
            foreach (var o in kids) o.gameObject.SetActive(true);
            var center = Vector3.zero;
            foreach (var k in kids) center += k.position;
            center /= kids.Count;
            var wide = new Texture2D(1200, 600, TextureFormat.RGB24, false);
            temp.Add(wide);
            var rt2 = new RenderTexture(1200, 600, 24, RenderTextureFormat.ARGB32);
            temp.Add(rt2);
            camera.targetTexture = rt2;
            camera.transform.position = center + kids[0].forward * 7f + Vector3.up * 1.4f;
            camera.transform.LookAt(center + Vector3.up * 0.9f);
            camera.fieldOfView = 30f;
            camera.Render(); camera.Render();
            RenderTexture.active = rt2;
            wide.ReadPixels(new Rect(0, 0, 1200, 600), 0, 0);
            wide.Apply();
            RenderTexture.active = null;
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, "wide.png"), wide.EncodeToPNG());
            camera.targetTexture = null;
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(LookDevStylizedSceneCreator.ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
        }

        static bool Near(Vector3 p) => p.magnitude < 0.12f;

        static bool Occluded(List<Tri> tris, Vector3 o, Vector3 d)
        {
            for (int i = 0; i < tris.Count; i++)
            {
                var t = tris[i];
                var e1 = t.b - t.a;
                var e2 = t.c - t.a;
                var h = Vector3.Cross(d, e2);
                float det = Vector3.Dot(e1, h);
                if (det > -1e-9f && det < 1e-9f) continue;
                float inv = 1f / det;
                var sv = o - t.a;
                float u = inv * Vector3.Dot(sv, h);
                if (u < 0f || u > 1f) continue;
                var q = Vector3.Cross(sv, e1);
                float v = inv * Vector3.Dot(d, q);
                if (v < 0f || u + v > 1f) continue;
                float dist = inv * Vector3.Dot(e2, q);
                if (dist > 0.0005f && dist < Reach) return true;
            }
            return false;
        }
    }
}
#endif
