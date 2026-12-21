using System.Collections;
using System.Collections.Generic;
using FishNet.Managing.Object;
using FishNet.Object;
using FishNet.Serializing;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using WaterWar.Gameplay.Movement;
using WaterWar.Gameplay.Weapons;
using WaterWar.Networking;

namespace WaterWar.Tests.Networking.PlayMode
{
    /// <summary>
    /// Feed fire input to the real NetPlayer through the NetPlayerMotor test seams and count the server's authoritative shots.
    /// Host-mode limit: the owner's replicate runs locally, with no network serialization and no reconcile.
    /// Assets load through AssetDatabase, so these tests run in the editor only; in a player they are ignored.
    /// </summary>
    public class WeaponNetTests
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Net/NetPlayer.prefab";
        private const string PrefabCollectionPath = "Assets/DefaultPrefabObjects.asset";
        private const string WeaponConfigPath = "Assets/_Project/Config/WeaponConfig.asset";
        private const float FloorSize = 400f;

        private WeaponSettings _settings;
        private NetTestHost _host;
        private GameObject _ground;
        private GameObject _spawnPoint;
        private NetworkObject _player;
        private NetPlayerMotor _motor;
        private readonly List<NetPlayerMotor.ServerFireEvent> _fired = new List<NetPlayerMotor.ServerFireEvent>();

        [TearDown]
        public void TearDown()
        {
            try
            {
                if (_motor != null)
                {
                    _motor.InputOverride = null;
                    _motor.WeaponInputOverride = null;
                    _motor.ServerFired -= _fired.Add;
                }
                _host?.Dispose();
            }
            finally
            {
                _host = null;
                _player = null;
                _motor = null;
                _fired.Clear();
                if (_ground != null)
                    Object.DestroyImmediate(_ground);
                if (_spawnPoint != null)
                    Object.DestroyImmediate(_spawnPoint);
            }
        }

        private IEnumerator StartPlayerOnGround()
        {
#if UNITY_EDITOR
            var playerPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath)?.GetComponent<NetworkObject>();
            var prefabs = UnityEditor.AssetDatabase.LoadAssetAtPath<PrefabObjects>(PrefabCollectionPath);
            Assert.IsNotNull(playerPrefab, $"Player prefab with a NetworkObject not found at {PlayerPrefabPath}.");
            Assert.IsNotNull(prefabs, $"Prefab collection not found at {PrefabCollectionPath}.");
            var config = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponConfig>(WeaponConfigPath);
            Assert.IsNotNull(config, $"Weapon config not found at {WeaponConfigPath}.");
            _settings = WeaponSettings.Sanitize(config.Settings);

            _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ground.name = "TestGround";
            _ground.transform.localScale = new Vector3(FloorSize, 1f, FloorSize);
            _ground.transform.position = new Vector3(0f, -0.5f, 0f);

            _spawnPoint = new GameObject("TestSpawn");
            _spawnPoint.transform.position = new Vector3(0f, 0.1f, 0f);

            _host = NetTestHost.Create(prefabs, playerPrefab, _spawnPoint.transform);
            yield return _host.WaitForHostStarted();
            yield return NetTestHost.WaitUntil(() => _host.SpawnedPlayers.Count > 0, NetTestHost.DefaultTimeoutSeconds,
                () => "No player was spawned after the client connected.");

            _player = _host.SpawnedPlayers[0];
            _motor = _player.GetComponent<NetPlayerMotor>();
            Assert.IsNotNull(_motor, "Player prefab should have a NetPlayerMotor.");
            var controller = _player.GetComponent<CharacterController>();
            yield return NetTestHost.WaitUntil(() => controller.isGrounded, NetTestHost.DefaultTimeoutSeconds,
                () => $"Player never became grounded; position {_player.transform.position}.");

            // Fire stays off until the test sets WeaponInputOverride. Movement input is valid and still.
            _motor.InputOverride = () => new MovementInput { Yaw = 0f };
            _motor.WeaponInputOverride = () => default;
            _motor.ServerFired += _fired.Add;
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

        private void SetWater(int water)
        {
            _motor.SetWeaponStateForTests(new WeaponState { Water = water });
            Assert.AreEqual(water, _motor.CurrentWeaponState.Water, "Server weapon state was not applied.");
        }

        private static WeaponInput HoldFire(float pitch = 0f) => new WeaponInput { Fire = true, Pitch = pitch };

        // Rapid-fire cheat: Fire on every tick. Shot gaps are exact (a shot at tick t allows the next at t + N); the count has
        // +-1 slack only because the window edges are sampled once per frame.
        [UnityTest]
        public IEnumerator HoldingFire_FullTank_IsLimitedByFireInterval()
        {
            yield return StartPlayerOnGround();
            var manager = _host.Manager;
            SetWater(_settings.Capacity);

            const int windowTicks = 90;
            // The tank must outlast the window, or water would limit the count instead of the cooldown.
            Assert.LessOrEqual((windowTicks / _settings.FireIntervalTicks + 2) * _settings.WaterPerShot, _settings.Capacity,
                "WeaponConfig makes the test window impossible: tank too small for the window. Shorten windowTicks or adjust the config.");

            _motor.WeaponInputOverride = () => HoldFire();
            uint startTick = manager.TimeManager.Tick;
            yield return NetTestHost.WaitUntil(() => manager.TimeManager.Tick - startTick >= windowTicks, NetTestHost.DefaultTimeoutSeconds,
                () => $"Server ticks did not advance {windowTicks} ticks.");
            uint ticks = manager.TimeManager.Tick - startTick;
            _motor.WeaponInputOverride = () => default;

            int interval = _settings.FireIntervalTicks;
            int expected = (int)ticks / interval;
            Assert.GreaterOrEqual(_fired.Count, expected - 1, $"Too few shots: {_fired.Count} in {ticks} ticks, interval {interval}.");
            Assert.LessOrEqual(_fired.Count, expected + 1, $"Rapid fire was not rejected: {_fired.Count} shots in {ticks} ticks, interval {interval}.");
            for (int i = 1; i < _fired.Count; i++)
            {
                uint gap = _fired[i].ServerTick - _fired[i - 1].ServerTick;
                Assert.AreEqual((uint)interval, gap, $"Shots {i - 1} and {i} are {gap} server ticks apart; interval is {interval}.");
            }
        }

        [UnityTest]
        public IEnumerator HoldingFire_EmptyTank_NeverFires()
        {
            yield return StartPlayerOnGround();
            Assert.AreEqual(0, _motor.CurrentWeaponState.Water, "A new player should start with an empty tank (#18).");

            _motor.WeaponInputOverride = () => HoldFire();
            yield return WaitTicks(60);

            Assert.AreEqual(0, _fired.Count, "An empty tank fired.");
            Assert.AreEqual(0, _motor.CurrentWeaponState.Water, "Water changed on an empty tank.");
            Assert.AreEqual(0u, _motor.CurrentWeaponState.ShotIndex, "ShotIndex advanced without a shot.");

            // Positive control: with water the same input does fire, so the test could have failed.
            SetWater(_settings.WaterPerShot);
            yield return WaitTicks(10);
            Assert.AreEqual(1, _fired.Count, "The control shot did not happen; the test input is not reaching the weapon.");
        }

        [UnityTest]
        public IEnumerator Water_IsSpentPerShot_NeverNegative()
        {
            yield return StartPlayerOnGround();
            const int shots = 5;
            // Leave less than one shot of water over: no sixth shot, no negative water.
            int remainder = _settings.WaterPerShot / 2;
            int start = shots * _settings.WaterPerShot + remainder;
            Assert.LessOrEqual(start, _settings.Capacity, "WeaponConfig makes the test impossible: capacity is below 5 shots plus a remainder.");
            SetWater(start);

            _motor.WeaponInputOverride = () => HoldFire();
            // All shots plus 4 spare intervals, where an extra shot would show.
            yield return WaitTicks((shots + 4) * _settings.FireIntervalTicks);

            Assert.AreEqual(shots, _fired.Count, "Shot count does not match the water in the tank.");
            WeaponState state = _motor.CurrentWeaponState;
            Assert.AreEqual(start - shots * _settings.WaterPerShot, state.Water);
            Assert.AreEqual(remainder, state.Water);
            Assert.AreEqual((uint)shots, state.ShotIndex);
            for (int i = 0; i < _fired.Count; i++)
            {
                Assert.AreEqual((uint)i, _fired[i].Result.ShotIndex, $"Shot {i} has the wrong ShotIndex.");
                Assert.AreEqual(_settings.WaterPerShot, _fired[i].Result.WaterSpent);
                Assert.AreEqual(_player.OwnerId, _fired[i].OwnerId);
            }
        }

        [UnityTest]
        public IEnumerator InvalidPitchOrYaw_NeverFires()
        {
            yield return StartPlayerOnGround();
            SetWater(_settings.Capacity);

            float nan = float.NaN, inf = float.PositiveInfinity;
            var pitches = new[] { nan, inf, -inf };
            int next = 0;
            _motor.WeaponInputOverride = () => HoldFire(pitches[next++ % pitches.Length]);
            yield return WaitTicks(40);
            Assert.AreEqual(0, _fired.Count, "A shot was accepted with a non-finite pitch.");

            var yaws = new[] { nan, inf, -inf };
            int nextYaw = 0;
            _motor.InputOverride = () => new MovementInput { Yaw = yaws[nextYaw++ % yaws.Length] };
            _motor.WeaponInputOverride = () => HoldFire(0f);
            yield return WaitTicks(40);
            Assert.AreEqual(0, _fired.Count, "A shot was accepted with a non-finite yaw.");
            Assert.AreEqual(_settings.Capacity, _motor.CurrentWeaponState.Water, "Water was spent on a rejected shot.");
            Assert.AreEqual(0u, _motor.CurrentWeaponState.ShotIndex);

            // Positive control: valid input fires with the same tank.
            _motor.InputOverride = () => new MovementInput { Yaw = 0f };
            yield return WaitTicks(10);
            Assert.Greater(_fired.Count, 0, "Valid input did not fire; the test input is not reaching the weapon.");
        }

        // Idle state must not drift. PerformReconcile restoring weapon state is not reachable in host mode (the host owner never
        // reconciles); the manual remote-client check with -simlatency covers it.
        [UnityTest]
        public IEnumerator IdleWeaponState_StaysStableOnServer()
        {
            yield return StartPlayerOnGround();
            SetWater(_settings.Capacity);
            _motor.WeaponInputOverride = () => HoldFire();
            yield return WaitTicks(12);
            _motor.WeaponInputOverride = () => default;
            yield return WaitTicks(_settings.FireIntervalTicks + 2);

            WeaponState before = _motor.CurrentWeaponState;
            Assert.Greater(before.ShotIndex, 0u, "No shot was fired before the idle check.");
            Assert.AreEqual(0, before.CooldownTicks, "Cooldown should have run out with fire released.");
            yield return WaitTicks(30);
            Assert.AreEqual(before, _motor.CurrentWeaponState, "Weapon state changed while idle.");
        }

        [Test]
        public void ReplicateAndReconcileData_RoundTripThroughSerializer()
        {
            var reconcile = new NetPlayerMotor.ReconcileData(new Vector3(1f, 2f, 3f), default, new WeaponState { Water = 321, CooldownTicks = 3, ShotIndex = 77u });
            var replicate = new NetPlayerMotor.ReplicateData { Input = new MovementInput { Yaw = 12f }, Weapon = new WeaponInput { Fire = true, Pitch = -15f } };
            PooledWriter writer = WriterPool.Retrieve();
            PooledReader reader = null;
            try
            {
                writer.Write(reconcile);
                writer.Write(replicate);
                reader = ReaderPool.Retrieve(writer.GetArraySegment(), null);
                var reconcileBack = reader.Read<NetPlayerMotor.ReconcileData>();
                var replicateBack = reader.Read<NetPlayerMotor.ReplicateData>();
                Assert.AreEqual(reconcile.Weapon, reconcileBack.Weapon, "WeaponState did not survive serialization.");
                Assert.AreEqual(reconcile.Position, reconcileBack.Position);
                Assert.IsTrue(replicateBack.Weapon.Fire);
                Assert.AreEqual(-15f, replicateBack.Weapon.Pitch);
                Assert.AreEqual(12f, replicateBack.Input.Yaw);
            }
            finally
            {
                WriterPool.Store(writer);
                if (reader != null)
                    ReaderPool.Store(reader);
            }
        }

        // The rapid-fire limit relies on the server consuming one replicate per tick. The property is internal in Fish-Net,
        // so read the serialized field by reflection; a rename fails this test loudly.
        [UnityTest]
        public IEnumerator PredictionManager_DropsExcessiveReplicates()
        {
            yield return StartPlayerOnGround();
            var field = typeof(FishNet.Managing.Predicting.PredictionManager).GetField("_dropExcessiveReplicates",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(field, "Fish-Net renamed _dropExcessiveReplicates; update this test and recheck the fire-rate assumption.");
            Assert.IsTrue((bool)field.GetValue(_host.Manager.GetComponent<FishNet.Managing.Predicting.PredictionManager>()),
                "DropExcessiveReplicates is off: the server may run several replicates per tick, which weakens the fire-rate and movement-speed limits.");
        }
    }
}
