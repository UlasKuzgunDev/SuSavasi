#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;

namespace WaterWar.Client.Audio
{
    /// <summary>
    /// Offline SFX test scene preview. Not gameplay code.
    /// </summary>
    public class SfxPreview : MonoBehaviour
    {
        static readonly float[] SplashDistances = { 3f, 15f, 30f };

        [SerializeField] Transform muzzle;
        [SerializeField] GameObject muzzlePrefab;
        [SerializeField] GameObject splashPrefab;
        [SerializeField] GameObject stoneBreakPrefab;
        [SerializeField] float fireInterval = 0.125f;

        float fireTimer;
        int splashStep;

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null)
                return;

            if (kb.digit1Key.wasPressedThisFrame)
                Shoot();

            fireTimer -= Time.deltaTime;
            if (kb.digit2Key.isPressed && fireTimer <= 0f)
            {
                fireTimer = Mathf.Max(0.05f, fireInterval);
                Shoot();
            }

            if (kb.digit3Key.wasPressedThisFrame)
            {
                float distance = SplashDistances[splashStep++ % SplashDistances.Length];
                Spawn(splashPrefab, AtDistance(distance));
            }

            if (kb.digit4Key.wasPressedThisFrame)
                Spawn(stoneBreakPrefab, AtDistance(10f));
        }

        // Measure from the audio listener (camera), along its flattened forward direction, on the ground.
        static Vector3 AtDistance(float distance)
        {
            var cam = Camera.main;
            if (cam == null)
                return new Vector3(0f, 0f, distance);
            Vector3 forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            Vector3 origin = cam.transform.position;
            return new Vector3(origin.x, 0f, origin.z) + forward * distance;
        }

        void Shoot()
        {
            if (muzzlePrefab == null)
                return;
            Vector3 position = muzzle != null ? muzzle.position : transform.position;
            Quaternion rotation = muzzle != null ? muzzle.rotation : Quaternion.identity;
            Instantiate(muzzlePrefab, position, rotation);
        }

        static void Spawn(GameObject prefab, Vector3 position)
        {
            if (prefab != null)
                Instantiate(prefab, position, Quaternion.identity);
        }

        void OnGUI()
        {
            GUI.Box(new Rect(10, 10, 330, 112), "SFX test");
            GUI.Label(new Rect(20, 34, 310, 22), "1: single shot");
            GUI.Label(new Rect(20, 54, 310, 22), "2 (hold): held fire, 8 shots/sec");
            GUI.Label(new Rect(20, 74, 310, 22), "3: splash at 3 / 15 / 30 m (cycles)");
            GUI.Label(new Rect(20, 94, 310, 22), "4: stone break");
        }
    }
}
#endif
