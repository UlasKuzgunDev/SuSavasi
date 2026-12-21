using System;
using System.Collections.Generic;
using FishNet.Managing;
using FishNet.Managing.Server;
using FishNet.Transporting;
using UnityEngine;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Networking
{
    /// <summary>What a server-side projectile hit (N2b). Victim is null when the projectile hit the world.</summary>
    internal struct ServerProjectileHit
    {
        public uint ServerTick;
        public int OwnerId;
        public int TeamId;
        public uint ShotIndex;
        public int Water;
        public NetPlayerMotor Victim;
        public Vector3 Point;
        public Vector3 Normal;
    }

    /// <summary>
    /// Own every water projectile on the server (#17): create it from accepted shots, step it each tick and sweep the path for hits.
    /// Lives on the NetworkManager object. Does nothing unless the server runs. Never reads client data: it only consumes
    /// ServerFireEvent values that NetPlayerMotor built from authoritative state. Applying damage is N3; visuals are N2c.
    /// </summary>
    public class ServerProjectileSystem : MonoBehaviour
    {
        private const int RaycastBufferSize = 64;

        private sealed class Live
        {
            public WaterProjectile Projectile;
            public NetPlayerMotor Shooter;
            public WeaponSettings Settings;
        }

        private struct PendingShot
        {
            public NetPlayerMotor Shooter;
            public NetPlayerMotor.ServerFireEvent Event;
        }

        [Tooltip("Layers the aim ray and the projectile sweep can hit. Default excludes Ignore Raycast. Never read from the network.")]
        [SerializeField]
        private LayerMask _hitMask = Physics.DefaultRaycastLayers;

        private readonly List<ServerProjectileHit> _hitsThisTick = new List<ServerProjectileHit>();
        private readonly List<WaterProjectile> _spawnedThisTick = new List<WaterProjectile>();
        private bool _warnedBufferFull;
        private bool _warnedNotSubscribed;

        private readonly List<Live> _live = new List<Live>();
        private readonly List<PendingShot> _pending = new List<PendingShot>();
        private readonly RaycastHit[] _hitBuffer = new RaycastHit[RaycastBufferSize];

        private NetworkManager _networkManager;
        private ServerManager _serverManager;
        private bool _subscribedToTicks;

        /// <summary>Raised on the server for every projectile hit, on the tick the sweep found it. N3 applies damage here.</summary>
        internal event Action<ServerProjectileHit> ServerHit;

        /// <summary>Raised on the server when a projectile is created, with its initial state. N2c sends the visual from here.</summary>
        internal event Action<WaterProjectile> ServerSpawned;

        /// <summary>Raised at the end of each server tick that had live or new projectiles, after stepping, sweeping and spawning. Idle ticks are skipped.</summary>
        internal event Action<uint> TickProcessed;

        internal int ActiveCount => _live.Count;

        internal WaterProjectile GetProjectile(int index) => _live[index].Projectile;

        private void Awake()
        {
            _networkManager = GetComponent<NetworkManager>();
            _serverManager = GetComponent<ServerManager>();
            if (_networkManager == null || _serverManager == null)
            {
                Debug.LogError("[Net] ServerProjectileSystem must be on the NetworkManager object.");
                enabled = false;
                return;
            }
            _serverManager.OnServerConnectionState += OnServerConnectionState;

            // The server may already run when this component is added.
            if (_serverManager.Started)
                SubscribeToTicks();
        }

        private void OnDestroy()
        {
            if (_serverManager != null)
                _serverManager.OnServerConnectionState -= OnServerConnectionState;
            UnsubscribeFromTicks();
        }

        private void OnServerConnectionState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started)
            {
                SubscribeToTicks();
            }
            else if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                UnsubscribeFromTicks();
                _live.Clear();
                _pending.Clear();
            }
        }

        private void SubscribeToTicks()
        {
            if (_subscribedToTicks)
                return;
            _networkManager.TimeManager.OnPostTick += OnPostTick;
            _subscribedToTicks = true;
        }

        private void UnsubscribeFromTicks()
        {
            if (!_subscribedToTicks)
                return;
            if (_networkManager != null)
                _networkManager.TimeManager.OnPostTick -= OnPostTick;
            _subscribedToTicks = false;
        }

        /// <summary>Queue an accepted shot. Called by NetPlayerMotor on the server during its tick; processed in this tick's post-tick.</summary>
        internal void EnqueueShot(NetPlayerMotor shooter, NetPlayerMotor.ServerFireEvent fired)
        {
            if (!_subscribedToTicks)
            {
                if (!_warnedNotSubscribed)
                {
                    _warnedNotSubscribed = true;
                    Debug.LogWarning("[Net] ServerProjectileSystem got a shot while not listening to server ticks; the shot is dropped.");
                }
                return;
            }
            _pending.Add(new PendingShot { Shooter = shooter, Event = fired });
        }

        private void OnPostTick()
        {
            if (_live.Count == 0 && _pending.Count == 0)
                return;

            // Replicates have moved every character; make the physics scene see those poses before any query.
            Physics.SyncTransforms();

            // Same order as the offline LocalWeaponShooter: step existing projectiles first, then add this tick's new ones.
            // Handlers run afterwards, so a throwing or server-stopping handler cannot disturb the loops above.
            _hitsThisTick.Clear();
            _spawnedThisTick.Clear();
            StepProjectiles();
            SpawnPending();

            for (int i = 0; i < _hitsThisTick.Count; i++)
            {
                try { ServerHit?.Invoke(_hitsThisTick[i]); }
                catch (Exception e) { Debug.LogException(e); }
            }
            for (int i = 0; i < _spawnedThisTick.Count; i++)
            {
                try { ServerSpawned?.Invoke(_spawnedThisTick[i]); }
                catch (Exception e) { Debug.LogException(e); }
            }
            try { TickProcessed?.Invoke(_networkManager.TimeManager.LocalTick); }
            catch (Exception e) { Debug.LogException(e); }
        }

        private void StepProjectiles()
        {
            float dt = (float)_networkManager.TimeManager.TickDelta;
            uint tick = _networkManager.TimeManager.LocalTick;
            for (int i = _live.Count - 1; i >= 0; i--)
            {
                Live live = _live[i];
                Vector3 before = live.Projectile.Position;
                WaterProjectile next = WaterProjectiles.Step(live.Projectile, live.Settings, dt);
                live.Projectile = next;

                if (SweepHit(before, next.Position, live, out RaycastHit hit, out NetPlayerMotor victim))
                {
                    var result = new ServerProjectileHit
                    {
                        ServerTick = tick,
                        OwnerId = next.OwnerId,
                        TeamId = next.TeamId,
                        ShotIndex = next.ShotIndex,
                        Water = next.Water,
                        Victim = victim,
                        Point = hit.point,
                        Normal = hit.normal,
                    };
                    _live.RemoveAt(i);
                    if (NetPlayerMotor.NetDebug)
                        Debug.Log($"[NetDebug] hit tick {tick} owner {result.OwnerId} shot {result.ShotIndex} water {result.Water} victim {(victim != null ? victim.OwnerId.ToString() : "world")} point {result.Point}");
                    _hitsThisTick.Add(result);
                    continue;
                }

                if (!next.IsAlive)
                    _live.RemoveAt(i);
            }
        }

        private void SpawnPending()
        {
            for (int i = 0; i < _pending.Count; i++)
            {
                PendingShot pending = _pending[i];
                NetPlayerMotor shooter = pending.Shooter;
                if (shooter == null)
                    continue;

                NetPlayerMotor.ServerFireEvent fired = pending.Event;
                WeaponSettings settings = shooter.WeaponSettings;
                CameraGeometrySettings geometry = shooter.Geometry;

                // TrySanitizeAngles inside TryBuildProjectile clamps the client's pitch; use the same clean angles for the aim ray.
                if (!AimGeometry.TrySanitizeAngles(fired.Yaw, fired.Pitch, geometry, out float yaw, out float pitch))
                    continue;

                Ray ray = AimGeometry.CameraRay(fired.Position, yaw, pitch, fired.Aim, geometry);
                float hitDistance = RaycastDistance(ray, settings.MaxAimDistance, shooter.transform);

                if (!AimGeometry.TryBuildProjectile(fired.Position, yaw, pitch, fired.Aim, hitDistance, geometry, settings,
                        fired.OwnerId, fired.TeamId, fired.Result.ShotIndex, out WaterProjectile projectile))
                    continue;

                _live.Add(new Live { Projectile = projectile, Shooter = shooter, Settings = settings });
                _spawnedThisTick.Add(projectile);
            }
            _pending.Clear();
        }

        // Sweep the path from the old to the new position. Skip triggers, the shooter and team mates; the nearest remaining hit wins.
        private bool SweepHit(Vector3 from, Vector3 to, Live live, out RaycastHit best, out NetPlayerMotor bestVictim)
        {
            best = default;
            bestVictim = null;
            Vector3 delta = to - from;
            float length = delta.magnitude;
            if (length < 1e-5f)
                return false;

            WaterProjectile projectile = live.Projectile;
            int count = Physics.RaycastNonAlloc(from, delta / length, _hitBuffer, length, _hitMask, QueryTriggerInteraction.Ignore);
            WarnIfBufferFull(count);
            float nearest = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _hitBuffer[i];
                if (hit.distance >= nearest)
                    continue;

                NetPlayerMotor victim = hit.collider.GetComponentInParent<NetPlayerMotor>();
                if (victim != null)
                {
                    if (IgnoresVictim(projectile.OwnerId, projectile.TeamId, victim == live.Shooter, victim.OwnerId, victim.TeamId))
                        continue;
                }

                nearest = hit.distance;
                best = hit;
                bestVictim = victim;
                found = true;
            }
            return found;
        }

        /// <summary>
        /// Decide whether a projectile passes through a hit player. The shooter (same object, or same non-negative OwnerId) and
        /// teammates (same non-negative TeamId) are ignored. A negative id means "none", so two unowned objects are not teammates.
        /// </summary>
        internal static bool IgnoresVictim(int shooterOwnerId, int shooterTeamId, bool isSameObject, int victimOwnerId, int victimTeamId)
        {
            bool isShooter = isSameObject || (shooterOwnerId >= 0 && victimOwnerId == shooterOwnerId);
            bool isTeammate = shooterTeamId >= 0 && victimTeamId == shooterTeamId;
            return isShooter || isTeammate;
        }

        private void WarnIfBufferFull(int count)
        {
            if (count < _hitBuffer.Length || _warnedBufferFull)
                return;
            _warnedBufferFull = true;
            Debug.LogWarning($"[Net] A projectile query filled the {_hitBuffer.Length}-hit buffer; some hits may be missed.");
        }

        // Aim raycast along the camera ray, ignoring the shooter's own colliders. NaN when nothing is hit.
        private float RaycastDistance(in Ray ray, float maxDistance, Transform shooter)
        {
            int count = Physics.RaycastNonAlloc(ray, _hitBuffer, maxDistance, _hitMask, QueryTriggerInteraction.Ignore);
            WarnIfBufferFull(count);
            float nearest = float.NaN;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _hitBuffer[i];
                if (hit.collider.transform.IsChildOf(shooter))
                    continue;
                if (float.IsNaN(nearest) || hit.distance < nearest)
                    nearest = hit.distance;
            }
            return nearest;
        }
    }
}
