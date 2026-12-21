#if !UNITY_SERVER
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using WaterWar.Client.Effects;
using WaterWar.Client.LookDev;

namespace WaterWar.Art.Editor
{
    // Render stills of the HQ characters in the stylized look-dev scene without Play mode (needs a graphics device).
    // Set LOOKDEV_SHOT_DIR to the output folder.
    public static class LookDevCharacterHQCapture
    {
        const string ShotDirVariable = "LOOKDEV_SHOT_DIR";
        const int Width = 1400;
        const int Height = 900;
        static readonly string[] Teams = { "Pink", "Green", "Yellow" };

        [MenuItem("Tools/Art/Capture HQ Character Shots")]
        public static void Capture()
        {
            string folder = System.Environment.GetEnvironmentVariable(ShotDirVariable);
            if (string.IsNullOrEmpty(folder))
            {
                Debug.LogError($"Capture: set the {ShotDirVariable} environment variable to an output folder.");
                return;
            }
            Directory.CreateDirectory(folder);

            EditorSceneManager.OpenScene(LookDevStylizedSceneCreator.ScenePath, OpenSceneMode.Single);
            var preview = Object.FindAnyObjectByType<LookDevPreview>();
            var camera = Camera.main;
            var rootGo = GameObject.Find(LookDevCharacterHQCreator.ScenesRootName);
            if (preview == null || camera == null || rootGo == null)
            {
                Debug.LogError("Capture: the scene needs a LookDevPreview, a main camera and the HQ Characters root (Tools/Art/Place HQ Characters In Stylized Scene).");
                return;
            }

            var so = new SerializedObject(preview);
            var sun = (Light)so.FindProperty("sun").objectReferenceValue;
            var volume = (Volume)so.FindProperty("volume").objectReferenceValue;
            var mood = (LookDevMood)so.FindProperty("moods").GetArrayElementAtIndex(0).objectReferenceValue;

            var sky = new Material(RenderSettings.skybox);
            var texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            try
            {
                mood.Apply(sun, volume, sky);
                PoseAll();
                camera.targetTexture = texture;

                foreach (string team in Teams)
                {
                    var kid = rootGo.transform.Find("SplashKid_" + team);
                    if (kid == null)
                        continue;
                    Vector3 center = kid.position + Vector3.up * 0.95f;
                    Shot(camera, texture, folder, $"kid_{team}_front", Around(kid, center, 0f, 3.6f, 0.15f), center, 40f);
                    Shot(camera, texture, folder, $"kid_{team}_threequarter", Around(kid, center, 40f, 3.6f, 0.15f), center, 40f);
                    Shot(camera, texture, folder, $"kid_{team}_side", Around(kid, center, 90f, 3.6f, 0.15f), center, 40f);
                }

                HandShot(camera, texture, folder, rootGo.transform, "Pink", "idle");
                HandShot(camera, texture, folder, rootGo.transform, "Yellow", "aim");
                HandShot(camera, texture, folder, rootGo.transform, "Green", "run");
                var shoulderKid = rootGo.transform.Find("SplashKid_Pink");
                if (shoulderKid != null)
                    Shot(camera, texture, folder, "shoulder_3m", shoulderKid.position - shoulderKid.forward * 2.6f + shoulderKid.right * 0.5f + Vector3.up * 1.7f, shoulderKid.position + shoulderKid.forward * 3f + Vector3.up * 1.2f, 45f);

                Shot(camera, texture, folder, "wide_old_vs_new", new Vector3(-0.5f, 3.2f, -12.5f), new Vector3(4.8f, 1.0f, 0f), 55f);
                Shot(camera, texture, folder, "wide_hq_row", new Vector3(9.7f, 2.2f, -8f), new Vector3(9.7f, 1.0f, 0f), 50f);
                Debug.Log($"Capture: done, {folder}");
            }
            finally
            {
                camera.targetTexture = null;
                texture.Release();
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(sky);
                EditorSceneManager.OpenScene(LookDevStylizedSceneCreator.ScenePath, OpenSceneMode.Single);
            }
        }

        // Sample the Green (Run) kid at four cycle phases (contact, down, passing, up) from the kid's left side (the Pink kid blocks the right) and in three-quarter view.
        // Times are in 30 fps frames from the clip start; the animator is stepped by the time between phases.
        public static void CaptureRun()
        {
            string folder = System.Environment.GetEnvironmentVariable(ShotDirVariable);
            if (string.IsNullOrEmpty(folder))
            {
                Debug.LogError($"Capture: set the {ShotDirVariable} environment variable to an output folder.");
                return;
            }
            Directory.CreateDirectory(folder);
            EditorSceneManager.OpenScene(LookDevStylizedSceneCreator.ScenePath, OpenSceneMode.Single);
            var preview = Object.FindAnyObjectByType<LookDevPreview>();
            var camera = Camera.main;
            var kid = GameObject.Find(LookDevCharacterHQCreator.ScenesRootName)?.transform.Find("SplashKid_Green");
            if (preview == null || camera == null || kid == null)
            {
                Debug.LogError("Capture: scene needs LookDevPreview, a main camera and SplashKid_Green.");
                return;
            }
            var so = new SerializedObject(preview);
            var sun = (Light)so.FindProperty("sun").objectReferenceValue;
            var volume = (Volume)so.FindProperty("volume").objectReferenceValue;
            var mood = (LookDevMood)so.FindProperty("moods").GetArrayElementAtIndex(0).objectReferenceValue;
            var sky = new Material(RenderSettings.skybox);
            var texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            try
            {
                mood.Apply(sun, volume, sky);
                camera.targetTexture = texture;
                foreach (Transform other in kid.parent)
                {
                    if (other != kid)
                        other.gameObject.SetActive(false);  // the neighbours would block the side camera; the scene is reopened afterwards
                }
                var animator = kid.GetComponentInChildren<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                kid.GetComponent<HosePosePreview>().Apply();
                animator.Update(0f);
                ApplyOffsetOverride();
                string[] names = { "1_contact", "2_down", "3_passing", "4_up" };
                float[] frames = { 0f, 2f, 4f, 5.5f };  // Blender keys 1, 3, 5, 6.5 minus the first frame
                float previous = 0f;
                Vector3 center = kid.position + Vector3.up * 0.95f;
                for (int i = 0; i < names.Length; i++)
                {
                    animator.Update((frames[i] - previous) / 30f);
                    previous = frames[i];
                    Debug.Log($"RunFeet {names[i]} left={animator.GetBoneTransform(HumanBodyBones.LeftFoot).position.y - kid.position.y:F3} right={animator.GetBoneTransform(HumanBodyBones.RightFoot).position.y - kid.position.y:F3} hips={animator.GetBoneTransform(HumanBodyBones.Hips).position.y - kid.position.y:F3}");
                    Debug.Log($"RunPose {names[i]} {Describe(animator, kid)}");
                    if (i == 0 || i == 3)
                        HandShot(camera, texture, folder, kid.parent, "Green", "run_" + names[i]);
                    Shot(camera, texture, folder, $"run_{names[i]}_side", Around(kid, center, -90f, 3.4f, 0.15f), center, 40f);
                    Shot(camera, texture, folder, $"run_{names[i]}_threequarter", Around(kid, center, 40f, 3.4f, 0.15f), center, 40f);
                }
                Debug.Log($"Capture run: done, {folder}");
            }
            finally
            {
                camera.targetTexture = null;
                texture.Release();
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(sky);
                EditorSceneManager.OpenScene(LookDevStylizedSceneCreator.ScenePath, OpenSceneMode.Single);
            }
        }

        // Kid-space (right, up, forward) positions plus the torso lean from vertical (hips to head, forward-positive).
        static string Describe(Animator animator, Transform kid)
        {
            string text = "";
            foreach (var bone in new[] { HumanBodyBones.Hips, HumanBodyBones.Chest, HumanBodyBones.Head, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.RightHand, HumanBodyBones.LeftHand })
            {
                var local = kid.InverseTransformPoint(animator.GetBoneTransform(bone).position);
                text += $"{bone}=({local.x:F2},{local.y:F2},{local.z:F2}) ";
            }
            var spine = kid.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.Head).position) - kid.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.Hips).position);
            return text + $"lean={Mathf.Atan2(spine.z, spine.y) * Mathf.Rad2Deg:F1}deg";
        }

        // Camera position orbiting the character: 0 = in front, 90 = on the character's right side.
        static Vector3 Around(Transform kid, Vector3 center, float yaw, float distance, float lift)
        {
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * kid.forward;
            return center + dir * distance + Vector3.up * lift;
        }

        static void HandShot(Camera camera, RenderTexture texture, string folder, Transform root, string team, string label)
        {
            var kid = root.Find("SplashKid_" + team);
            var socket = kid != null ? LookDevCharacterHQCreator.FindChild(kid, LookDevCharacterHQCreator.WeaponSocketName) : null;
            if (socket == null)
                return;
            Vector3 target = socket.position;
            Shot(camera, texture, folder, $"hand_{label}_side", target + kid.right * 0.7f + kid.forward * 0.1f + Vector3.up * 0.1f, target, 30f);
            Shot(camera, texture, folder, $"hand_{label}_threequarter", target + (kid.right * 0.5f + kid.forward * 0.5f) + Vector3.up * 0.15f, target, 30f);
            Shot(camera, texture, folder, $"hand_{label}_back", target + (kid.right * 0.45f - kid.forward * 0.5f) + Vector3.up * 0.2f, target, 30f);
            Shot(camera, texture, folder, $"hand_{label}_below", target + kid.right * 0.3f + kid.forward * 0.35f - Vector3.up * 0.4f, target, 30f);
        }

        // LOOKDEV_PISTOL_OFFSET="forward,up,right" (meters, kid space): move the held pistols for grip tuning; logs the socket-local value.
        static void ApplyOffsetOverride()
        {
            string raw = System.Environment.GetEnvironmentVariable("LOOKDEV_PISTOL_OFFSET");
            if (string.IsNullOrEmpty(raw))
                return;
            var p = raw.Split(',');
            var f = new float[3];
            for (int i = 0; i < 3; i++)
                f[i] = float.Parse(p[i], System.Globalization.CultureInfo.InvariantCulture);
            foreach (var socket in Object.FindObjectsByType<Transform>())
            {
                if (socket.name != LookDevCharacterHQCreator.WeaponSocketName || socket.childCount == 0)
                    continue;
                var kidPreview = socket.GetComponentInParent<HosePosePreview>();
                if (kidPreview == null)
                    continue;
                var kid = kidPreview.transform;
                var world = kid.forward * f[0] + Vector3.up * f[1] + kid.right * f[2];
                var local = socket.InverseTransformVector(world);
                socket.GetChild(0).localPosition = local;
                Debug.Log($"PistolOffset {kid.name} local={local.x:F4},{local.y:F4},{local.z:F4}");
            }
        }

        // Evaluate the pose of every animator; HQ characters carry a HosePosePreview that picks Idle, Run or Aim.
        static void PoseAll()
        {
            foreach (var animator in Object.FindObjectsByType<Animator>())
            {
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                var pose = animator.GetComponentInParent<HosePosePreview>();
                if (pose != null)
                    pose.Apply();
                animator.Update(0.25f);
            }
            ApplyOffsetOverride();
        }

        static void Shot(Camera camera, RenderTexture texture, string folder, string name, Vector3 position, Vector3 target, float fov)
        {
            camera.transform.position = position;
            camera.transform.LookAt(target);
            camera.fieldOfView = fov;
            camera.Render();
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = texture;
            var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            string path = Path.Combine(folder, name + ".png");
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.DestroyImmediate(image);
            Debug.Log($"Capture: {path}");
        }
    }
}
#endif
