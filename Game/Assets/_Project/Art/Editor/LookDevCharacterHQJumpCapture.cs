#if !UNITY_SERVER
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using WaterWar.Client.LookDev;

namespace WaterWar.Art.Editor
{
    // Edit-mode capture of the HQ_JumpPreview kid: five phases from the side, composed into one strip. Set LOOKDEV_SHOT_DIR to the output folder.
    // Needs a graphics device (run without -nographics). Also logs foot heights over the ground and the torso lean per phase.
    public static class LookDevCharacterHQJumpCapture
    {
        const int PhaseWidth = 520;
        const int PhaseHeight = 900;
        static readonly string[] Names = { "1_anticipation", "2_takeoff", "3_apex", "4_land", "5_stand" };
        static readonly int[] BlenderFrames = { 5, 8, 15, 22, 36 };  // HQ_JumpPreview keys; frame 1 is time 0

        // Lowest skinned-mesh vertex in world space (shoe sole), baked from the current animated pose.
        static float LowestVertexY(Transform kid)
        {
            float lowest = float.MaxValue;
            var mesh = new Mesh();
            foreach (var renderer in kid.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                renderer.BakeMesh(mesh, true);
                var matrix = Matrix4x4.TRS(renderer.transform.position, renderer.transform.rotation, Vector3.one);
                foreach (var vertex in mesh.vertices)
                    lowest = Mathf.Min(lowest, matrix.MultiplyPoint3x4(vertex).y);
            }
            Object.DestroyImmediate(mesh);
            return lowest;
        }

        // Humanoid muscle values (-1..1) of the leg joints at the given clip time; +-1 means the retarget clamped the joint.
        static string MuscleValues(AnimationClip clip, float time)
        {
            var text = new System.Text.StringBuilder();
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                if (binding.propertyName.Contains("Upper Leg") || binding.propertyName.Contains("Lower Leg") || binding.propertyName.Contains("Left Foot") || binding.propertyName.Contains("Left Toes"))
                    text.Append($"[{binding.propertyName}={AnimationUtility.GetEditorCurve(clip, binding).Evaluate(time):F2}] ");
            }
            return text.ToString();
        }

        public static void CaptureJumpPreview()
        {
            if (!Application.isBatchMode)
            {
                Debug.LogError("Capture jump: batch mode only (it reopens the scene and hides neighbours); run with -batchmode -executeMethod.");
                return;
            }
            string folder = System.Environment.GetEnvironmentVariable("LOOKDEV_SHOT_DIR");
            if (string.IsNullOrEmpty(folder))
            {
                Debug.LogError("Capture jump: set LOOKDEV_SHOT_DIR to an output folder.");
                return;
            }
            Directory.CreateDirectory(folder);
            EditorSceneManager.OpenScene(LookDevStylizedSceneCreator.ScenePath, OpenSceneMode.Single);
            var preview = Object.FindAnyObjectByType<LookDevPreview>();
            var camera = Camera.main;
            var kid = GameObject.Find(LookDevCharacterHQCreator.ScenesRootName)?.transform.Find(LookDevCharacterHQJumpImporter.PreviewKidName);
            if (preview == null || camera == null || kid == null)
            {
                Debug.LogError("Capture jump: scene needs LookDevPreview, a main camera and the jump preview kid.");
                return;
            }
            var so = new SerializedObject(preview);
            var sun = (Light)so.FindProperty("sun").objectReferenceValue;
            var volume = (Volume)so.FindProperty("volume").objectReferenceValue;
            var mood = (LookDevMood)so.FindProperty("moods").GetArrayElementAtIndex(0).objectReferenceValue;
            var sky = new Material(RenderSettings.skybox);
            var texture = new RenderTexture(PhaseWidth, PhaseHeight, 24, RenderTextureFormat.ARGB32);
            var strip = new Texture2D(PhaseWidth * Names.Length, PhaseHeight, TextureFormat.RGB24, false);
            var tile = new Texture2D(PhaseWidth, PhaseHeight, TextureFormat.RGB24, false);
            try
            {
                mood.Apply(sun, volume, sky);
                camera.targetTexture = texture;
                foreach (Transform other in kid.parent)
                {
                    if (other != kid)
                        other.gameObject.SetActive(false);  // neighbours would block the side camera; the scene is reopened afterwards
                }
                var animator = kid.GetComponentInChildren<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                animator.Update(0f);
                float previous = 0f;
                var clip = LookDevCharacterHQJumpImporter.LoadClip("HQ_JumpPreview");
                Vector3 center = kid.position + Vector3.up * 1.2f;
                for (int i = 0; i < Names.Length; i++)
                {
                    float time = (BlenderFrames[i] - 1) / 30f;
                    animator.Update(time - previous);
                    previous = time;
                    float left = animator.GetBoneTransform(HumanBodyBones.LeftFoot).position.y - kid.position.y;
                    float right = animator.GetBoneTransform(HumanBodyBones.RightFoot).position.y - kid.position.y;
                    float hips = animator.GetBoneTransform(HumanBodyBones.Hips).position.y - kid.position.y;
                    var spine = kid.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.Head).position) - kid.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.Hips).position);
                    Debug.Log($"JumpPhase {Names[i]} hipsY={hips:F3} leftFootY={left:F3} toesY={(animator.GetBoneTransform(HumanBodyBones.LeftToes) != null ? animator.GetBoneTransform(HumanBodyBones.LeftToes).position.y - kid.position.y : -9f):F3} footEuler={animator.GetBoneTransform(HumanBodyBones.LeftFoot).localEulerAngles} shinEuler={animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg).localEulerAngles} rightFootY={right:F3} lean={Mathf.Atan2(spine.z, spine.y) * Mathf.Rad2Deg:F1}deg sideLean={Mathf.Atan2(spine.x, spine.y) * Mathf.Rad2Deg:F1}deg");

                    camera.transform.position = center + kid.right * -4.6f;
                    camera.transform.LookAt(center);
                    camera.fieldOfView = 38f;
                    camera.Render();
                    camera.Render();
                    Debug.Log($"JumpPhase {Names[i]} lowestVertexY={LowestVertexY(kid) - kid.position.y:F3} {MuscleValues(clip, time)}");
                    var active = RenderTexture.active;
                    RenderTexture.active = texture;
                    tile.ReadPixels(new Rect(0, 0, PhaseWidth, PhaseHeight), 0, 0);
                    tile.Apply();
                    RenderTexture.active = active;
                    strip.SetPixels(i * PhaseWidth, 0, PhaseWidth, PhaseHeight, tile.GetPixels());
                    if (Names[i] == "4_land")
                    {
                        var close = kid.position + Vector3.up * 0.4f;
                        camera.transform.position = close + kid.right * -1.5f;
                        camera.transform.LookAt(close);
                        camera.Render();
                        camera.Render();
                        RenderTexture.active = texture;
                        tile.ReadPixels(new Rect(0, 0, PhaseWidth, PhaseHeight), 0, 0);
                        tile.Apply();
                        RenderTexture.active = active;
                        File.WriteAllBytes(Path.Combine(folder, "jump_land_closeup.png"), tile.EncodeToPNG());
                        camera.transform.position = kid.position + kid.forward * 0.2f + kid.right * -1.2f + Vector3.up * -0.25f;
                        camera.transform.LookAt(kid.position + kid.forward * 0.2f + Vector3.up * 0.05f);
                        camera.Render();
                        camera.Render();
                        RenderTexture.active = texture;
                        tile.ReadPixels(new Rect(0, 0, PhaseWidth, PhaseHeight), 0, 0);
                        tile.Apply();
                        RenderTexture.active = active;
                        File.WriteAllBytes(Path.Combine(folder, "jump_land_below.png"), tile.EncodeToPNG());
                    }
                }
                strip.Apply();
                string path = Path.Combine(folder, "jump_preview_strip.png");
                File.WriteAllBytes(path, strip.EncodeToPNG());
                Debug.Log($"Capture jump: done, {path}");
            }
            finally
            {
                camera.targetTexture = null;
                texture.Release();
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(strip);
                Object.DestroyImmediate(tile);
                Object.DestroyImmediate(sky);
                EditorSceneManager.OpenScene(LookDevStylizedSceneCreator.ScenePath, OpenSceneMode.Single);
            }
        }
    }
}
#endif
