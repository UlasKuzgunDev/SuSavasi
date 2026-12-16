using System.Collections;
using System.Linq;
using FishNet.Managing.Object;
using FishNet.Object;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using WaterWar.Gameplay.Movement;
using WaterWar.Networking;

namespace WaterWar.Tests.Networking.PlayMode
{
    /// <summary>
    /// Feed input to the real NetPlayer through the NetPlayerMotor test seam and measure the server-side result.
    /// Assets load through AssetDatabase, so these tests run in the editor only; in a player they are ignored.
    /// </summary>
    public class PlayerMovementNetTests
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Net/NetPlayer.prefab";
        private const string PrefabCollectionPath = "Assets/DefaultPrefabObjects.asset";

        private const string MovementConfigPath = "Assets/_Project/Config/MovementConfig.asset";

        // Read from the MovementConfig asset the prefab uses, so tuning changes do not break the tests.
        private float _walkSpeed;

        // Floor is large so the player cannot walk off it during a test (90 ticks at 4.5 m/s is well below 100 m).
        private const float FloorSize = 400f;

        private NetTestHost _host;
        private GameObject _ground;
        private GameObject _spawnPoint;
        private NetworkObject _player;
        private NetPlayerMotor _motor;
        private CharacterController _controller;

        [TearDown]
        public void TearDown()
        {
            try
            {
                if (_motor != null)
                    _motor.InputOverride = null;
                _host?.Dispose();
            }
            finally
            {
                _host = null;
                _player = null;
                _motor = null;
                _controller = null;
                if (_ground != null)
                    Object.DestroyImmediate(_ground);
                if (_spawnPoint != null)
                    Object.DestroyImmediate(_spawnPoint);
            }
        }

        // Start a host with the real player over a floor and wait until it stands on the ground.
        private IEnumerator StartPlayerOnGround()
        {
#if UNITY_EDITOR
            var playerPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath)?.GetComponent<NetworkObject>();
            var prefabs = UnityEditor.AssetDatabase.LoadAssetAtPath<PrefabObjects>(PrefabCollectionPath);
            Assert.IsNotNull(playerPrefab, $"Player prefab with a NetworkObject not found at {PlayerPrefabPath}.");
            Assert.IsNotNull(prefabs, $"Prefab collection not found at {PrefabCollectionPath}.");
            var config = UnityEditor.AssetDatabase.LoadAssetAtPath<MovementConfig>(MovementConfigPath);
            Assert.IsNotNull(config, $"Movement config not found at {MovementConfigPath}.");
            _walkSpeed = config.Settings.WalkSpeed;
            Assert.IsTrue(config.Settings.InstantAcceleration,
                "Test 2 assumes InstantAcceleration is on (steady speed after one tick); with acceleration, update the warm-up and expected distance.");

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
            _controller = _player.GetComponent<CharacterController>();
            Assert.IsNotNull(_motor, "Player prefab should have a NetPlayerMotor.");
            Assert.IsNotNull(_controller, "Player prefab should have a CharacterController.");

            yield return NetTestHost.WaitUntil(() => _controller.isGrounded, NetTestHost.DefaultTimeoutSeconds,
                () => $"Player never became grounded; position {_player.transform.position}.");
#else
            Assert.Ignore("Loads assets through AssetDatabase; editor only.");
            yield break;
#endif
        }

        private static Vector2 Horizontal(Vector3 position) => new Vector2(position.x, position.z);

        [UnityTest]
        public IEnumerator ForwardInput_MovesAtWalkSpeed()
        {
            yield return StartPlayerOnGround();
            var manager = _host.Manager;
            _motor.InputOverride = () => new MovementInput { Move = Vector2.up, Yaw = 0f };

            // Wait 5 ticks so the input has been applied and the player is at steady speed before measuring.
            uint warmupTick = manager.TimeManager.Tick;
            yield return NetTestHost.WaitUntil(() => manager.TimeManager.Tick - warmupTick >= 5, NetTestHost.DefaultTimeoutSeconds,
                () => "Server ticks did not advance during warm-up.");

            Vector3 startPosition = _player.transform.position;
            uint startTick = manager.TimeManager.Tick;
            const int measureTicks = 60;
            yield return NetTestHost.WaitUntil(() => manager.TimeManager.Tick - startTick >= measureTicks, NetTestHost.DefaultTimeoutSeconds,
                () => $"Server ticks did not advance {measureTicks} ticks.");
            Vector3 endPosition = _player.transform.position;
            uint ticks = manager.TimeManager.Tick - startTick;

            // Instant acceleration: every tick moves WalkSpeed * TickDelta along +Z at yaw 0.
            float tickStep = _walkSpeed * (float)manager.TimeManager.TickDelta;
            float expected = tickStep * ticks;
            float actual = Horizontal(endPosition).magnitude - Horizontal(startPosition).magnitude;
            // Tolerance: one tick of movement, because the sampled position and the tick counter can differ by one tick.
            Assert.AreEqual(expected, actual, tickStep, $"Moved {actual} m in {ticks} ticks; expected about {expected} m (walk speed {_walkSpeed} m/s, tick {manager.TimeManager.TickDelta} s).");
            Assert.AreEqual(0f, endPosition.x - startPosition.x, 0.01f, "Moving forward at yaw 0 should not drift sideways.");
        }

        // Limit: in host mode Fish-Net runs the owner's replicate locally without network serialization
        // (Replicate_Authoritative in NetworkBehaviour.Prediction.cs). This proves PerformReplicate and PlayerMovement.Step
        // reject raw hostile input end to end, down to the transform. It does not cover deserializing a remote client's
        // packet, the !hasInput path or spectator prediction. Exact clamping is covered by EditMode PlayerMovementTests
        // (Move_DiagonalIsClampedToUnitLength, Move_HostileMagnitudesStayWithinSprintSpeed).
        [UnityTest]
        public IEnumerator CheatingInput_IsClampedByServer()
        {
            yield return StartPlayerOnGround();
            var manager = _host.Manager;

            float nan = float.NaN, inf = float.PositiveInfinity;
            var cheats = new[]
            {
                new MovementInput { Move = new Vector2(50f, 0f), Yaw = 0f },
                new MovementInput { Move = new Vector2(0f, 50f), Yaw = 37f },
                new MovementInput { Move = new Vector2(nan, 0f), Yaw = 0f },
                new MovementInput { Move = new Vector2(0f, inf), Yaw = 0f },
                new MovementInput { Move = new Vector2(-inf, nan), Yaw = nan },
                new MovementInput { Move = new Vector2(1e30f, 1e30f), Yaw = inf },
                new MovementInput { Move = new Vector2(30f, -40f), Yaw = 1e30f },
            };
            int next = 0;
            _motor.InputOverride = () => cheats[next++ % cheats.Length];

            const int windowTicks = 90;
            // Each speed sample divides the distance by the real number of ticks between two samples. Speed above
            // walk speed is never legitimate here (Sprint and Aim are off); allow 1% plus 0.05 m/s for float error.
            float speedLimit = _walkSpeed * 1.01f + 0.05f;
            float maxSpeed = 0f;
            Vector3 worstPosition = default;
            uint worstTick = 0;
            Vector3 lastPosition = _player.transform.position;
            uint lastTick = manager.TimeManager.Tick;
            uint startTick = lastTick;

            yield return NetTestHost.WaitUntil(() =>
            {
                Vector3 position = _player.transform.position;
                // Non-finite positions fail immediately; speed is judged after the window with the worst sample.
                Assert.IsTrue(float.IsFinite(position.x) && float.IsFinite(position.y) && float.IsFinite(position.z), $"Position became non-finite: {position}.");
                uint tick = manager.TimeManager.Tick;
                if (tick > lastTick)
                {
                    float seconds = (tick - lastTick) * (float)manager.TimeManager.TickDelta;
                    float speed = (Horizontal(position) - Horizontal(lastPosition)).magnitude / seconds;
                    if (speed > maxSpeed)
                    {
                        maxSpeed = speed;
                        worstPosition = position;
                        worstTick = tick;
                    }
                    lastPosition = position;
                    lastTick = tick;
                }
                return tick - startTick >= windowTicks;
            }, NetTestHost.DefaultTimeoutSeconds, () => $"Server ticks did not advance {windowTicks} ticks.");

            Assert.LessOrEqual(maxSpeed, speedLimit, $"Server let the player move at {maxSpeed} m/s (limit {speedLimit}); position {worstPosition}, tick {worstTick}.");
            Assert.Greater(next, windowTicks / 2, "The cheating input hook should have been sampled on most ticks.");
            Assert.IsTrue(float.IsFinite(_player.transform.rotation.eulerAngles.y), "Rotation became non-finite.");
        }

        // The real !hasInput path is unreachable in host mode (the owner creates input every tick).
        // This covers the non-finite yaw handling through the network motor instead.
        [UnityTest]
        public IEnumerator NonFiniteYaw_KeepsPreviousYaw()
        {
            yield return StartPlayerOnGround();
            var manager = _host.Manager;

            _motor.InputOverride = () => new MovementInput { Yaw = 90f };
            yield return NetTestHost.WaitUntil(() => Mathf.Abs(Mathf.DeltaAngle(_player.transform.eulerAngles.y, 90f)) < 0.5f, NetTestHost.DefaultTimeoutSeconds,
                () => $"Player yaw never reached 90; yaw {_player.transform.eulerAngles.y}.");

            // NaN yaw means "no direction": the server should keep the last yaw.
            _motor.InputOverride = () => new MovementInput { Yaw = float.NaN };
            uint startTick = manager.TimeManager.Tick;
            float maxError = 0f;
            yield return NetTestHost.WaitUntil(() =>
            {
                maxError = Mathf.Max(maxError, Mathf.Abs(Mathf.DeltaAngle(_player.transform.eulerAngles.y, 90f)));
                return manager.TimeManager.Tick - startTick >= 30;
            }, NetTestHost.DefaultTimeoutSeconds, () => "Server ticks did not advance 30 ticks.");

            Assert.Less(maxError, 0.5f, $"Yaw changed by {maxError} degrees while the input yaw was NaN.");
        }
    }
}
