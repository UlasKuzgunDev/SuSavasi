#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using UnityEngine;

namespace WaterWar.Client.Effects
{
    /// <summary>
    /// SADECE ÖNİZLEME (çevrimdışı test sahnesi). Oynanış kodu değildir: ağ yok, hasar yok.
    /// Su efektlerini (namlu, mermi, sıçrama, damlama) görmek için kullanılır.
    /// </summary>
    public class WaterFxPreview : MonoBehaviour
    {
        class Shot
        {
            public GameObject Visual;
            public Vector3 Velocity;
            public float Traveled;
        }

        [Header("Prefabs")]
        [SerializeField] Transform muzzle;
        [SerializeField] GameObject muzzlePrefab;
        [SerializeField] GameObject projectilePrefab;
        [SerializeField] GameObject splashPrefab;

        [Header("Fire")]
        [SerializeField] bool autoFire = true;
        [SerializeField] float fireInterval = 0.125f;
        [SerializeField] float speed = 20f;
        [Tooltip("Aşağı doğru ivme (m/s^2). 0 = düz gider.")]
        [SerializeField] float drop = 2f;
        [SerializeField] float maxDistance = 40f;
        [SerializeField] LayerMask hitMask = ~0;

        [Header("Wetness")]
        [SerializeField, Range(0f, 1f)] float wetness;
        [SerializeField] WetnessDrips drips;

        readonly List<Shot> shots = new List<Shot>();
        float timer;
        float appliedWetness = -1f;

        void Update()
        {
            if (autoFire && muzzle != null)
            {
                timer -= Time.deltaTime;
                if (timer <= 0f)
                {
                    timer = Mathf.Max(0.05f, fireInterval);
                    Fire();
                }
            }

            StepShots(Time.deltaTime);

            if (drips != null && !Mathf.Approximately(wetness, appliedWetness))
            {
                appliedWetness = wetness;
                drips.SetWetness(wetness);
            }
        }

        void Fire()
        {
            if (muzzlePrefab != null)
                Instantiate(muzzlePrefab, muzzle.position, muzzle.rotation, muzzle);

            if (projectilePrefab == null)
                return;

            var visual = Instantiate(projectilePrefab, muzzle.position, muzzle.rotation);
            shots.Add(new Shot { Visual = visual, Velocity = muzzle.forward * speed });
        }

        void StepShots(float dt)
        {
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var shot = shots[i];
                if (shot.Visual == null)
                {
                    shots.RemoveAt(i);
                    continue;
                }

                var tr = shot.Visual.transform;
                shot.Velocity += Vector3.down * (drop * dt);
                Vector3 step = shot.Velocity * dt;
                float length = step.magnitude;

                if (length > 0f && Physics.Raycast(tr.position, step, out RaycastHit hit, length, hitMask, QueryTriggerInteraction.Ignore))
                {
                    tr.position = hit.point;
                    if (splashPrefab != null)
                        Instantiate(splashPrefab, hit.point, Quaternion.LookRotation(hit.normal));
                    EndShot(i);
                    continue;
                }

                tr.position += step;
                shot.Traveled += length;
                if (shot.Traveled >= maxDistance)
                    EndShot(i);
            }
        }

        void EndShot(int index)
        {
            var visual = shots[index].Visual;
            shots.RemoveAt(index);
            if (visual == null)
                return;

            foreach (var ps in visual.GetComponentsInChildren<ParticleSystem>())
                ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            Destroy(visual, 0.6f);
        }
    }
}
#endif
