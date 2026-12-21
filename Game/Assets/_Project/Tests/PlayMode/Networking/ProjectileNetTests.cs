using System.Collections;
using System.Collections.Generic;
using FishNet.Managing.Object;
using FishNet.Object;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using WaterWar.Gameplay.Movement;
using WaterWar.Gameplay.Weapons;
using WaterWar.Networking;

namespace WaterWar.Tests.Networking.PlayMode
{
    /// <summary>
    /// Fire the real NetPlayer through the NetPlayerMotor test seams and watch the server projectile system.
    /// Targets are static (an unowned NetPlayer standing still, or a wall), so no test depends on timing.
    /// Host-mode limit: client and server share one physics scene. Assets load through AssetDatabase; editor only.
    /// </summary>
    public class ProjectileNetTests
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Net/NetPlayer.prefab";
        private const string PrefabCollectionPath = "Assets/DefaultPrefabObjects.asset";
        private const string WeaponConfigPath = "Assets/_Project/Config/WeaponConfig.asset";
        private const string GeometryConfigPath = "Assets/_Project/Config/CameraGeometryConfig.asset";
        private const float FloorSize = 400f;
        // Aiming shoulder offset: the aim ray runs along this x, so a target here is on the crosshair.
        private const float TargetX = 0.7f;
        private const float TargetZ = 6f;
        private const float WallZ = 12f;
        private const float WallThickness = 1f;

        private WeaponSettings _settings;
        private CameraGeometrySettings _geometry;
        private NetTestHost _host;
        private ServerProjectileSystem _system;
        private GameObject _ground;
        private GameObject _spawnPoint;
        private GameObject _wall;
        private NetworkObject _player;
        private NetPlayerMotor _motor;
        private NetPlayerMotor _target;
        private readonly List<ServerProjectileHit> _hits = new List<ServerProjectileHit>();
        private readonly List<WaterProjectile> _spawned = new List<WaterProjectile>();

        [TearDown]
        public void TearDown()
        {
            try
            {
                if (_motor != null)
                {
                    _motor.InputOverride = null;
                    _motor.WeaponInputOverride = null;
                }
                if (_system != null)
                {
                    _system.ServerHit -= _hits.Add;
                    _system.ServerSpawned -= _spawned.Add;
                }
                if (_target != null && _host != null && _host.Manager != null && _target.NetworkObject.IsSpawned)
                    _host.Manager.ServerManager.Despawn(_target.NetworkObject);
                _host?.Dispose();
            }
            finally
            {
                if (_target != null)
                    Object.DestroyImmediate(_target.gameObject);
                _host = null;
                _system = null;
                _player = null;
                _motor = null;
                _target = null;
                _hits.Clear();
                _spawned.Clear();
                if (_ground != null)
                    Object.DestroyImmediate(_ground);
                if (_spawnPoint != null)
                    Object.DestroyImmediate(_spawnPoint);
                if (_wall != null)
                    Object.DestroyImmediate(_wall);
            }
        }

        private IEnumerator StartHost(bool withTarget, bool withWall)
        {
#if UNITY_EDITOR
            var playerPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath)?.GetComponent<NetworkObject>();
            var prefabs = UnityEditor.AssetDatabase.LoadAssetAtPath<PrefabObjects>(PrefabCollectionPath);
            Assert.IsNotNull(playerPrefab, $"Player prefab with a NetworkObject not found at {PlayerPrefabPath}.");
            Assert.IsNotNull(prefabs, $"Prefab collection not found at {PrefabCollectionPath}.");
            var weaponConfig = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponConfig>(WeaponConfigPath);
            var geometryConfig = UnityEditor.AssetDatabase.LoadAssetAtPath<CameraGeometryConfig>(GeometryConfigPath);
            Assert.IsNotNull(weaponConfig, $"Weapon config not found at {WeaponConfigPath}.");
            Assert.IsNotNull(geometryConfig, $"Camera geometry config not found at {GeometryConfigPath}.");
            _settings = WeaponSettings.Sanitize(weaponConfig.Settings);
            _geometry = CameraGeometrySettings.Sanitize(geometryConfig.Settings);

            _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ground.name = "TestGround";
            _ground.transform.localScale = new Vector3(FloorSize, 1f, FloorSize);
            _ground.transform.position = new Vector3(0f, -0.5f, 0f);

            if (withWall)
            {
                _wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _wall.name = "TestWall";
                _wall.transform.localScale = new Vector3(40f, 8f, WallThickness);
                _wall.transform.position = new Vector3(0f, 4f, WallZ + WallThickness / 2f);
            }

            _spawnPoint = new GameObject("TestSpawn");
            _spawnPoint.transform.position = new Vector3(0f, 0.1f, 0f);

            _host = NetTestHost.Create(prefabs, playerPrefab, _spawnPoint.transform);
            _system = _host.Projectiles;
            yield return _host.WaitForHostStarted();
            yield return NetTestHost.WaitUntil(() => _host.SpawnedPlayers.Count > 0, NetTestHost.DefaultTimeoutSeconds,
                () => "No player was spawned after the client connected.");

            _player = _host.SpawnedPlayers[0];
            _motor = _player.GetComponent<NetPlayerMotor>();
            Assert.IsNotNull(_motor, "Player prefab should have a NetPlayerMotor.");
            var controller = _player.GetComponent<CharacterController>();
            yield return NetTestHost.WaitUntil(() => controller.isGrounded, NetTestHost.DefaultTimeoutSeconds,
                () => $"Player never became grounded; position {_player.transform.position}.");

            if (withTarget)
            {
                // Server-spawned without an owner: no input arrives, so it only settles on the ground and then stays put.
                NetworkObject target = Object.Instantiate(playerPrefab, new Vector3(TargetX, 0.1f, TargetZ), Quaternion.identity);
                _host.Manager.ServerManager.Spawn(target);
                _target = target.GetComponent<NetPlayerMotor>();
                var targetController = target.GetComponent<CharacterController>();
                yield return NetTestHost.WaitUntil(() => target.IsSpawned && targetController.isGrounded, NetTestHost.DefaultTimeoutSeconds,
                    () => $"Unowned target never became grounded; position {target.transform.position}.");
                Assert.AreEqual(-1, target.OwnerId, "The target should have no owner.");
                Assert.AreNotEqual(_motor.TeamId, _target.TeamId, "Shooter and target must start on different teams.");
            }

            // Default-off path of -fulltank through OnStartServer: the process has no such argument, so the tank starts empty.
            Assert.AreEqual(0, _motor.CurrentWeaponState.Water, "A server-spawned player must start with an empty tank without -fulltank.");

            // Aim on (no spread, #17): the shot is deterministic. Fire stays off until a test sets WeaponInputOverride.
            _motor.InputOverride = () => new MovementInput { Yaw = 0f, Aim = true };
            _motor.WeaponInputOverride = () => default;
            _system.ServerHit += _hits.Add;
            _system.ServerSpawned += _spawned.Add;
#else
            Assert.Ignore("Loads assets through AssetDatabase; editor only.");
            yield break;
#endif
        }

        private IEnumerator WaitTicks(int ticks)
        {
            var manager = _host.Manager;
            uint start = manager.TimeManager.Tick;
            yield return NetTestHost.WaitUntil(() => manager.TimeManager.Tick - start >= (uint)ticks, NetTestHost.DefaultTimeoutSeconds,
                () => $"Server ticks did not advance {ticks} ticks.");
        }

        // Give the tank exactly one shot, fire, and wait until the shot is accepted. The tank is then empty, so no second shot follows.
        private IEnumerator FireOneShot(float pitch)
        {
            _motor.SetWeaponStateForTests(new WeaponState { Water = _settings.WaterPerShot, ShotIndex = _motor.CurrentWeaponState.ShotIndex });
            int before = _spawned.Count;
            _motor.WeaponInputOverride = () => new WeaponInput { Fire = true, Pitch = pitch };
            yield return NetTestHost.WaitUntil(() => _spawned.Count > before, NetTestHost.DefaultTimeoutSeconds,
                () => "The shot never created a projectile.");
            _motor.WeaponInputOverride = () => default;
        }

        private IEnumerator WaitForHits(int count)
        {
            yield return NetTestHost.WaitUntil(() => _hits.Count >= count, NetTestHost.DefaultTimeoutSeconds,
                () => $"Expected {count} projectile hits, got {_hits.Count}.");
        }

        [UnityTest]
        public IEnumerator AcceptedShot_CreatesExactlyOneProjectile()
        {
            yield return StartHost(withTarget: false, withWall: false);
            yield return FireOneShot(0f);
            yield return WaitTicks(10);

            Assert.AreEqual(1, _spawned.Count, "One accepted shot must create exactly one projectile.");
            WaterProjectile p = _spawned[0];
            Assert.AreEqual(0u, p.ShotIndex);
            Assert.AreEqual(_settings.WaterPerProjectile, p.Water);
            Assert.AreEqual(_player.OwnerId, p.OwnerId);
            Assert.AreEqual(_motor.TeamId, p.TeamId);
            Assert.AreEqual(_settings.LifetimeTicks, p.RemainingTicks);
        }

        [UnityTest]
        public IEnumerator Projectile_FollowsPureStepMath()
        {
            yield return StartHost(withTarget: false, withWall: false);

            // Record the projectile at the end of every server tick, starting with the tick it was created.
            var recorded = new List<Vector3>();
            bool created = false;
            System.Action<WaterProjectile> onSpawned = _ => created = true;
            System.Action<uint> onTick = _ =>
            {
                if (created && _system.ActiveCount == 1 && recorded.Count < 6)
                    recorded.Add(_system.GetProjectile(0).Position);
            };
            _system.ServerSpawned += onSpawned;
            _system.TickProcessed += onTick;
            try
            {
                yield return FireOneShot(0f);
                yield return NetTestHost.WaitUntil(() => recorded.Count >= 6, NetTestHost.DefaultTimeoutSeconds,
                    () => $"Only {recorded.Count} ticks recorded.");
            }
            finally
            {
                _system.ServerSpawned -= onSpawned;
                _system.TickProcessed -= onTick;
            }

            WaterProjectile expected = _spawned[0];
            Assert.AreEqual(expected.Position, recorded[0], "The first record should be the spawn state.");
            float dt = (float)_host.Manager.TimeManager.TickDelta;
            for (int i = 1; i < recorded.Count; i++)
            {
                expected = WaterProjectiles.Step(expected, _settings, dt);
                Assert.AreEqual(expected.Position.x, recorded[i].x, 1e-5f, $"x differs after {i} ticks.");
                Assert.AreEqual(expected.Position.y, recorded[i].y, 1e-5f, $"y differs after {i} ticks.");
                Assert.AreEqual(expected.Position.z, recorded[i].z, 1e-5f, $"z differs after {i} ticks.");
            }
        }

        [UnityTest]
        public IEnumerator HitOnOpponent_ReportsOnceAndRemovesProjectile()
        {
            yield return StartHost(withTarget: true, withWall: false);
            yield return FireOneShot(0f);
            yield return WaitForHits(1);
            yield return WaitTicks(15);

            Assert.AreEqual(1, _hits.Count, "A projectile must hit at most once.");
            ServerProjectileHit hit = _hits[0];
            Assert.AreSame(_target, hit.Victim, "The hit should name the opponent as the victim.");
            Assert.AreEqual(_settings.WaterPerProjectile, hit.Water);
            Assert.AreEqual(_player.OwnerId, hit.OwnerId);
            Assert.AreEqual(0u, hit.ShotIndex);
            Assert.AreEqual(0, _system.ActiveCount, "The projectile should be gone after the hit.");
        }

        [UnityTest]
        public IEnumerator Shooter_NeverHitsSelf_EvenFiringDown()
        {
            yield return StartHost(withTarget: false, withWall: false);
            yield return FireOneShot(_geometry.MaxPitch);
            yield return WaitForHits(1);
            yield return WaitTicks(15);

            Assert.AreEqual(1, _hits.Count);
            Assert.IsNull(_hits[0].Victim, "Firing at the ground must report a world hit, never the shooter.");
            Assert.AreEqual(0, _system.ActiveCount);
        }

        // A collider of the shooter lies between muzzle and target. Regression net for both filters: in Solo mode TeamId == OwnerId,
        // so the team filter also drops the shooter. The pure IgnoresVictim test isolates the self check until N4 brings real teams.
        [UnityTest]
        public IEnumerator ShooterOwnCollider_OnPath_IsIgnored()
        {
            yield return StartHost(withTarget: true, withWall: false);
            var shield = new GameObject("TestShieldOnShooter");
            shield.transform.SetParent(_player.transform, false);
            shield.transform.localPosition = new Vector3(0.24f, 1.2f, 1.5f);
            shield.AddComponent<BoxCollider>().size = new Vector3(1.5f, 1.5f, 0.2f);

            yield return FireOneShot(0f);
            yield return WaitForHits(1);
            yield return WaitTicks(10);

            Assert.AreEqual(1, _hits.Count);
            Assert.AreNotSame(_motor, _hits[0].Victim, "The shooter was hit by its own projectile.");
            Assert.AreSame(_target, _hits[0].Victim, "The projectile should pass through the shooter's own collider and hit the opponent.");
        }

        [Test]
        public void IgnoresVictim_DecidesSelfTeammateEnemyAndUnowned()
        {
            // Shooter owner 3, team 3.
            Assert.IsTrue(ServerProjectileSystem.IgnoresVictim(3, 3, true, 3, 3), "same object");
            Assert.IsTrue(ServerProjectileSystem.IgnoresVictim(3, 3, false, 3, 9), "same OwnerId, other object");
            Assert.IsTrue(ServerProjectileSystem.IgnoresVictim(3, 3, false, 4, 3), "teammate");
            Assert.IsFalse(ServerProjectileSystem.IgnoresVictim(3, 3, false, 4, 4), "enemy");
            Assert.IsFalse(ServerProjectileSystem.IgnoresVictim(3, 3, false, -1, -1), "unowned enemy");
            // Shooter without owner or team: only the same object counts.
            Assert.IsFalse(ServerProjectileSystem.IgnoresVictim(-1, -1, false, -1, -1), "two unowned objects are not teammates");
            Assert.IsFalse(ServerProjectileSystem.IgnoresVictim(-1, 5, false, -1, 4), "OwnerId -1 never matches");
            Assert.IsTrue(ServerProjectileSystem.IgnoresVictim(-1, -1, true, -1, -1), "same object without ids");
            Assert.IsTrue(ServerProjectileSystem.IgnoresVictim(-1, 5, false, 7, 5), "team id still works without an owner");
        }

        [UnityTest]
        public IEnumerator Teammate_IsSkipped_ProjectileHitsWallBehind()
        {
            yield return StartHost(withTarget: true, withWall: true);
            _target.SetTeamIdForTests(_motor.TeamId);
            Assert.AreEqual(_motor.TeamId, _target.TeamId, "The team override did not apply on the server.");

            yield return FireOneShot(0f);
            yield return WaitForHits(1);
            yield return WaitTicks(10);

            Assert.AreEqual(1, _hits.Count);
            Assert.IsNull(_hits[0].Victim, "A projectile must pass through a teammate.");
            Assert.AreEqual(WallZ, _hits[0].Point.z, 0.05f, "The projectile should stop at the wall behind the teammate.");
        }

        [UnityTest]
        public IEnumerator WorldHit_HasNoVictim_AndStopsProjectile()
        {
            yield return StartHost(withTarget: false, withWall: true);
            yield return FireOneShot(0f);
            yield return WaitForHits(1);
            yield return WaitTicks(10);

            Assert.AreEqual(1, _hits.Count);
            Assert.IsNull(_hits[0].Victim);
            Assert.AreEqual(WallZ, _hits[0].Point.z, 0.05f);
            Assert.AreEqual(0, _system.ActiveCount);
        }

        [UnityTest]
        public IEnumerator Projectile_ExpiresAfterLifetime_WithoutHit()
        {
            yield return StartHost(withTarget: false, withWall: false);

            uint spawnTick = 0, endTick = 0;
            bool created = false;
            System.Action<WaterProjectile> onSpawned = _ => created = true;
            System.Action<uint> onTick = tick =>
            {
                if (created && spawnTick == 0)
                    spawnTick = tick;
                else if (spawnTick != 0 && endTick == 0 && _system.ActiveCount == 0)
                    endTick = tick;
            };
            _system.ServerSpawned += onSpawned;
            _system.TickProcessed += onTick;
            try
            {
                // Steep upward shot: it stays in the air for the whole lifetime (checked below by the empty hit list).
                yield return FireOneShot(_geometry.MinPitch);
                yield return NetTestHost.WaitUntil(() => endTick != 0, NetTestHost.DefaultTimeoutSeconds,
                    () => $"The projectile never expired; active {_system.ActiveCount}.");
            }
            finally
            {
                _system.ServerSpawned -= onSpawned;
                _system.TickProcessed -= onTick;
            }

            Assert.AreEqual(0, _hits.Count, "An upward shot must not hit anything.");
            Assert.AreEqual((uint)_settings.LifetimeTicks, endTick - spawnTick, "The projectile should live exactly LifetimeTicks server ticks.");
            Assert.AreEqual(0, _system.ActiveCount);
        }

        [UnityTest]
        public IEnumerator OutOfRangePitch_IsClampedLikeMaxPitch()
        {
            yield return StartHost(withTarget: false, withWall: false);
            yield return FireOneShot(500f);
            yield return WaitTicks(_settings.FireIntervalTicks + 1);
            yield return FireOneShot(_geometry.MaxPitch);

            Assert.AreEqual(2, _spawned.Count);
            Vector3 wild = _spawned[0].Velocity.normalized;
            Vector3 clamped = _spawned[1].Velocity.normalized;
            Assert.AreEqual(0f, Vector3.Angle(wild, clamped), 0.01f, "Pitch 500 must give the same direction as MaxPitch.");
            Assert.Less(wild.y, 0f, "MaxPitch looks down; an unclamped 500 degrees would not.");
        }

        [Test]
        public void FullTankFlag_IsReadFromArgs_AndDefaultsOff()
        {
            Assert.IsFalse(NetPlayerMotor.HasFlag(new[] { "game", "-netdebug" }, "-fulltank"));
            Assert.IsFalse(NetPlayerMotor.HasFlag(null, "-fulltank"));
            Assert.IsTrue(NetPlayerMotor.HasFlag(new[] { "game", "-fulltank" }, "-fulltank"));

            WeaponSettings settings = WeaponSettings.Default;
            Assert.AreEqual(0, NetPlayerMotor.StartingWeaponState(false, settings).Water, "Without the flag the tank starts empty.");
            Assert.AreEqual(WeaponSettings.Sanitize(settings).Capacity, NetPlayerMotor.StartingWeaponState(true, settings).Water);
        }
    }
}
