#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace WaterWar.Client.LookDev
{
    // Preview the look-dev scene offline. Keys: 1-9 mood, T cycles materials (Original/Toon/Stylized), drag/arrows orbit, scroll zoom, P/F12 screenshot, H legend.
    public class LookDevPreview : MonoBehaviour
    {
        const int ModeCount = 3;
        static readonly string[] ModeNames = { "Original", "Toon", "Stylized" };

        [Serializable]
        public struct MaterialPair
        {
            public Material original;
            public Material toon;
            public Material stylized;

            public Material Get(int mode) => mode == 0 ? original : mode == 1 ? toon : stylized;
        }

        const string ScreenshotFolderName = "LookDevScreenshots";

        [Header("Scene")]
        [SerializeField] Light sun;
        [SerializeField] Volume volume;
        [SerializeField] Material skyMaterial;
        Material skyInstance;
        [SerializeField] Camera orbitCamera;
        [SerializeField] Transform target;

        [Header("Looks")]
        [SerializeField] LookDevMood[] moods;
        [SerializeField] MaterialPair[] materialPairs;
        [SerializeField] bool startToon = true;
        [Tooltip("0 Original, 1 Toon, 2 Stylized; -1 uses Start Toon.")]
        [SerializeField] int startMode = -1;

        [Header("Orbit")]
        [SerializeField] float dragSpeed = 0.25f;
        [SerializeField] float keySpeed = 90f;
        [SerializeField] float zoomStep = 0.1f;
        [SerializeField] Vector2 distanceRange = new Vector2(2f, 25f);

        // Per target mode: any known material of a pair maps to that pair's material for the mode.
        readonly Dictionary<Material, Material>[] replacements = new Dictionary<Material, Material>[ModeCount];
        readonly bool[] modeAvailable = new bool[ModeCount];

        int moodIndex;
        int mode = -1;
        bool showLegend = true;
        float yaw;
        float pitch;
        float distance;
        string lastShot = "";
        bool capturing;

        void Start()
        {
            for (int m = 0; m < ModeCount; m++)
                replacements[m] = new Dictionary<Material, Material>();

            foreach (var pair in materialPairs)
            {
                for (int target = 0; target < ModeCount; target++)
                {
                    Material targetMaterial = pair.Get(target);
                    if (targetMaterial == null)
                        continue;

                    modeAvailable[target] = true;
                    for (int source = 0; source < ModeCount; source++)
                    {
                        Material sourceMaterial = pair.Get(source);
                        if (sourceMaterial != null)
                            replacements[target][sourceMaterial] = targetMaterial;
                    }
                }
            }

            if (orbitCamera != null && target != null)
            {
                Vector3 offset = orbitCamera.transform.position - target.position;
                distance = Mathf.Clamp(offset.magnitude, distanceRange.x, distanceRange.y);
                Vector3 euler = Quaternion.LookRotation(-offset).eulerAngles;
                yaw = euler.y;
                pitch = Mathf.Repeat(euler.x + 180f, 360f) - 180f;
            }

            if (skyMaterial != null)
                skyInstance = new Material(skyMaterial);

            int initialMode = startMode >= 0 ? startMode : (startToon ? 1 : 0);
            SetMode(initialMode);
            SetMood(0);
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) SetMood(0);
                if (kb.digit2Key.wasPressedThisFrame) SetMood(1);
                if (kb.digit3Key.wasPressedThisFrame) SetMood(2);
                if (kb.digit4Key.wasPressedThisFrame) SetMood(3);
                if (kb.tKey.wasPressedThisFrame) CycleMode();
                if (kb.hKey.wasPressedThisFrame) showLegend = !showLegend;
                if (kb.pKey.wasPressedThisFrame || kb.f12Key.wasPressedThisFrame) TakeScreenshot();

                float dt = Time.unscaledDeltaTime;
                if (kb.leftArrowKey.isPressed) yaw -= keySpeed * dt;
                if (kb.rightArrowKey.isPressed) yaw += keySpeed * dt;
                if (kb.upArrowKey.isPressed) pitch += keySpeed * dt;
                if (kb.downArrowKey.isPressed) pitch -= keySpeed * dt;
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.leftButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    yaw += delta.x * dragSpeed;
                    pitch -= delta.y * dragSpeed;
                }

                float scroll = mouse.scroll.ReadValue().y;
                if (!Mathf.Approximately(scroll, 0f))
                    distance *= Mathf.Exp(-Mathf.Sign(scroll) * zoomStep);
            }

            UpdateCamera();
        }

        void UpdateCamera()
        {
            if (orbitCamera == null || target == null)
                return;

            pitch = Mathf.Clamp(pitch, -10f, 85f);
            distance = Mathf.Clamp(distance, distanceRange.x, distanceRange.y);
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            orbitCamera.transform.rotation = rotation;
            orbitCamera.transform.position = target.position - rotation * Vector3.forward * distance;
        }

        void SetMood(int index)
        {
            if (moods == null || index < 0 || index >= moods.Length || moods[index] == null)
                return;

            moodIndex = index;
            moods[index].Apply(sun, volume, skyInstance);
        }

        void CycleMode()
        {
            for (int step = 1; step <= ModeCount; step++)
            {
                int candidate = (mode + step) % ModeCount;
                if (modeAvailable[candidate])
                {
                    SetMode(candidate);
                    return;
                }
            }
        }

        void SetMode(int value)
        {
            if (value < 0 || value >= ModeCount)
                return;

            mode = value;
            var map = replacements[mode];
            var shared = new List<Material>();
            var renderers = new List<Renderer>();
            foreach (var root in gameObject.scene.GetRootGameObjects())
                renderers.AddRange(root.GetComponentsInChildren<Renderer>(true));

            foreach (var renderer in renderers)
            {
                if (renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer)
                    continue;

                renderer.GetSharedMaterials(shared);
                bool changed = false;
                for (int i = 0; i < shared.Count; i++)
                {
                    if (shared[i] != null && map.TryGetValue(shared[i], out var replacement))
                    {
                        shared[i] = replacement;
                        changed = true;
                    }
                }

                if (changed)
                    renderer.SetSharedMaterials(shared);
            }
        }

        void TakeScreenshot()
        {
            if (capturing)
                return;
            capturing = true;
            StartCoroutine(CaptureRoutine());
        }

        IEnumerator CaptureRoutine()
        {
            bool legendWasShown = showLegend;
            showLegend = false;
            yield return null;
            yield return new WaitForEndOfFrame();

            // Save outside Assets and the repo.
            string folder = Path.Combine(Application.persistentDataPath, ScreenshotFolderName);
            Directory.CreateDirectory(folder);
            string moodName = SanitizeFileName(moods != null && moodIndex < moods.Length && moods[moodIndex] != null ? moods[moodIndex].displayName : "mood");
            string file = $"{DateTime.Now:yyyyMMdd_HHmmss_fff}_{moodName}_{ModeNames[Mathf.Max(mode, 0)].ToLowerInvariant()}.png";
            string path = Path.Combine(folder, file);
            ScreenCapture.CaptureScreenshot(path, 2);
            lastShot = path;
            Debug.Log($"LookDev screenshot: {path}");

            yield return null;
            showLegend = legendWasShown;
            capturing = false;
        }

        static string SanitizeFileName(string value)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                value = value.Replace(c, '_');
            return value.Replace(' ', '_');
        }

        void OnGUI()
        {
            if (!showLegend)
                return;

            string mood = moods != null && moodIndex < moods.Length && moods[moodIndex] != null ? moods[moodIndex].displayName : "-";
            var moodKeys = new System.Text.StringBuilder();
            for (int i = 0; moods != null && i < moods.Length; i++)
            {
                if (moods[i] != null)
                    moodKeys.Append(moodKeys.Length > 0 ? ", " : "").Append(i + 1).Append(' ').Append(moods[i].displayName);
            }

            string text =
                "LookDev\n" +
                $"Mood: {mood}   ({moodKeys})\n" +
                $"Materials: {ModeNames[Mathf.Max(mode, 0)]}   (T cycles)\n" +
                "Orbit: drag / arrows   Zoom: scroll\n" +
                "Screenshot: P or F12   Legend: H" +
                (lastShot.Length > 0 ? "\nSaved: " + lastShot : "");
            GUI.Box(new Rect(10f, 10f, 560f, lastShot.Length > 0 ? 130f : 110f), text);
        }
    }
}
#endif
