#if !UNITY_SERVER
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using WaterWar.Client.Effects;
using WaterWar.Client.LookDev;

namespace WaterWar.Art.Editor
{
    // Render stills of the stylized look-dev scene without Play mode. Needs a graphics device (no -nographics).
    // Set LOOKDEV_SHOT_DIR to the output folder.
    public static class LookDevCapture
    {
        const string ShotDirVariable = "LOOKDEV_SHOT_DIR";
        const int Width = 1600;
        const int Height = 900;

        struct View
        {
            public string Name;
            public Vector3 Position, Target;
            public float Fov;
        }

        static View[] CreateViews() => new[]
        {
            new View { Name = "default", Position = new Vector3(1.5f, 2.8f, -8f), Target = new Vector3(1.5f, 1f, 0f), Fov = 60f },
            new View { Name = "wide", Position = new Vector3(-6f, 7f, -22f), Target = new Vector3(2f, 2f, 6f), Fov = 60f },
            new View { Name = "side", Position = new Vector3(-6.5f, 1.5f, -4.5f), Target = new Vector3(-1.5f, 1.1f, 0f), Fov = 45f },
            new View { Name = "back", Position = new Vector3(-2.5f, 1.8f, 4.5f), Target = new Vector3(-1.5f, 1.0f, 0f), Fov = 45f },
            new View { Name = "pedestals", Position = new Vector3(4.3f, 1.8f, -3.2f), Target = new Vector3(4.3f, 1.2f, 0f), Fov = 45f },
            new View { Name = "pistols", Position = new Vector3(4.3f, 1.7f, -3.2f), Target = new Vector3(4.3f, 1.3f, 0f), Fov = 30f },
        };

        [MenuItem("Tools/Art/Capture Stylized LookDev Shots")]
        public static void CaptureStylizedShots()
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
            if (preview == null || camera == null)
            {
                Debug.LogError("Capture: the scene needs a LookDevPreview and a camera tagged MainCamera.");
                return;
            }

            var so = new SerializedObject(preview);
            var sun = (Light)so.FindProperty("sun").objectReferenceValue;
            var volume = (Volume)so.FindProperty("volume").objectReferenceValue;
            var moodsProp = so.FindProperty("moods");

            var sky = new Material(RenderSettings.skybox);
            var texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            try
            {
                PoseCharacters();
                camera.targetTexture = texture;
                int moodCount = Mathf.Min(2, moodsProp.arraySize);
                for (int m = 0; m < moodCount; m++)
                {
                    var mood = (LookDevMood)moodsProp.GetArrayElementAtIndex(m).objectReferenceValue;
                    mood.Apply(sun, volume, sky);
                    foreach (var view in CreateViews())
                    {
                        camera.transform.position = view.Position;
                        camera.transform.LookAt(view.Target);
                        camera.fieldOfView = view.Fov;
                        Save(camera, texture, Path.Combine(folder, $"{mood.displayName}_{view.Name}.png"));
                    }
                }
                Debug.Log($"Capture: done, {folder}");
            }
            finally
            {
                camera.targetTexture = null;
                texture.Release();
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(sky);
                // Reload the scene to discard the mood and pose changes made for the shots.
                EditorSceneManager.OpenScene(LookDevStylizedSceneCreator.ScenePath, OpenSceneMode.Single);
            }
        }

        // Evaluate the idle animation and rebuild hoses, because edit mode does not tick them.
        static void PoseCharacters()
        {
            foreach (var animator in Object.FindObjectsByType<Animator>())
            {
                animator.Rebind();
                animator.Update(0.2f);
            }
            foreach (var hose in Object.FindObjectsByType<WaterHose>())
                hose.Rebuild();
        }

        static void Save(Camera camera, RenderTexture texture, string path)
        {
            // First render after load shows unready materials; warm up once.
            camera.Render();
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = texture;
            var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.DestroyImmediate(image);
            Debug.Log($"Capture: {path}");
        }
    }
}
#endif
