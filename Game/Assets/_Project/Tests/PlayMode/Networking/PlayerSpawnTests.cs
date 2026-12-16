using System.Collections;
using System.Linq;
using FishNet.Managing.Object;
using FishNet.Object;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace WaterWar.Tests.Networking.PlayMode
{
    /// <summary>
    /// Spawn the real NetPlayer prefab over a test floor and check it lands and rests on the ground.
    /// Assets load through AssetDatabase, so these tests run in the editor only; in a player they are ignored.
    /// </summary>
    public class PlayerSpawnTests
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Net/NetPlayer.prefab";
        private const string PrefabCollectionPath = "Assets/DefaultPrefabObjects.asset";

        // Floor top at y = 0; spawn 1.8 m above it so the player must really fall (gravity 20 m/s2, about 0.42 s).
        private const float GroundTopY = 0f;
        private const float SpawnHeight = 1.8f;

        // Root is at the feet. Resting CharacterController hovers one skin width (0.08) above the floor:
        // allow skin width + 0.05 m above, 0.02 m below for float error.
        private const float BelowGroundTolerance = 0.02f;
        private const float AboveGroundExtraTolerance = 0.05f;

        private const int SettleTicks = 30;

        private NetTestHost _host;
        private GameObject _ground;
        private GameObject _spawnPoint;

        [TearDown]
        public void TearDown()
        {
            try
            {
                _host?.Dispose();
            }
            finally
            {
                _host = null;
                if (_ground != null)
                    Object.DestroyImmediate(_ground);
                if (_spawnPoint != null)
                    Object.DestroyImmediate(_spawnPoint);
            }
        }

        [UnityTest]
        public IEnumerator Player_Spawns_AndRestsOnGround()
        {
#if UNITY_EDITOR
            var playerPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath)?.GetComponent<NetworkObject>();
            var prefabs = UnityEditor.AssetDatabase.LoadAssetAtPath<PrefabObjects>(PrefabCollectionPath);
            Assert.IsNotNull(playerPrefab, $"Player prefab with a NetworkObject not found at {PlayerPrefabPath}.");
            Assert.IsNotNull(prefabs, $"Prefab collection not found at {PrefabCollectionPath}.");

            _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ground.name = "TestGround";
            _ground.transform.localScale = new Vector3(50f, 1f, 50f);
            _ground.transform.position = new Vector3(0f, GroundTopY - 0.5f, 0f);

            _spawnPoint = new GameObject("TestSpawn");
            _spawnPoint.transform.position = new Vector3(0f, GroundTopY + SpawnHeight, 0f);

            _host = NetTestHost.Create(prefabs, playerPrefab, _spawnPoint.transform);
            yield return _host.WaitForHostStarted();

            var manager = _host.Manager;
            int clientId = manager.ClientManager.Connection.ClientId;

            // Server side: exactly one player, owned by the local client.
            yield return NetTestHost.WaitUntil(() => _host.SpawnedPlayers.Count > 0, NetTestHost.DefaultTimeoutSeconds,
                () => "No player was spawned after the client connected.");
            Assert.AreEqual(1, _host.SpawnedPlayers.Count, "Exactly one player should spawn for one client.");
            NetworkObject serverPlayer = _host.SpawnedPlayers[0];
            Assert.IsTrue(serverPlayer.IsSpawned, "Player should be spawned.");
            Assert.IsTrue(serverPlayer.IsServerInitialized, "Server should have initialized the player.");
            Assert.IsNotNull(serverPlayer.Owner, "Player should have an owner.");
            Assert.AreEqual(clientId, serverPlayer.OwnerId, "Player should be owned by the local client.");
            Assert.AreEqual(1, manager.ServerManager.Clients[clientId].Objects.Count, "The client should own exactly one object on the server.");

            // Falls and rests on the ground: grounded, at floor height. Wait for settling, never a fixed sleep.
            var controller = serverPlayer.GetComponent<CharacterController>();
            Assert.IsNotNull(controller, "Player prefab should have a CharacterController.");
            float maxY = GroundTopY + controller.skinWidth + AboveGroundExtraTolerance;
            yield return NetTestHost.WaitUntil(
                () => controller.isGrounded && IsRestingAtGround(serverPlayer.transform.position, maxY), NetTestHost.DefaultTimeoutSeconds,
                () => $"Player did not rest on the ground; position {serverPlayer.transform.position}, isGrounded {controller.isGrounded}, allowed y {GroundTopY - BelowGroundTolerance}..{maxY}.");
            Assert.Less(serverPlayer.transform.position.y, GroundTopY + SpawnHeight - 1f, "Player should have fallen from the spawn height.");

            // Stays there for SettleTicks ticks: measure every frame, fail on any drift beyond the tolerance.
            float settledY = serverPlayer.transform.position.y;
            uint startTick = manager.TimeManager.Tick;
            float maxDrift = 0f;
            yield return NetTestHost.WaitUntil(() =>
            {
                maxDrift = Mathf.Max(maxDrift, Mathf.Abs(serverPlayer.transform.position.y - settledY));
                return manager.TimeManager.Tick - startTick >= SettleTicks;
            }, NetTestHost.DefaultTimeoutSeconds, () => $"Server ticks did not advance {SettleTicks} ticks (tick {manager.TimeManager.Tick}, start {startTick}).");
            Assert.LessOrEqual(maxDrift, AboveGroundExtraTolerance, $"Player height drifted by {maxDrift} m while standing.");
            Assert.IsTrue(IsRestingAtGround(serverPlayer.transform.position, maxY), $"Player left the ground; position {serverPlayer.transform.position}.");

            // Host shares one object between server and client, so this checks ownership, not a separate client view.
            // A test with a separate client process is future work.
            yield return NetTestHost.WaitUntil(() => manager.ClientManager.Connection.Objects.Count > 0, NetTestHost.DefaultTimeoutSeconds,
                () => "The local client never got an owned player object.");
            NetworkObject clientPlayer = manager.ClientManager.Connection.Objects.First();
            Assert.AreSame(serverPlayer, clientPlayer, "In host mode the client owns the same object the server spawned.");
            Assert.IsTrue(clientPlayer.IsOwner, "The local client should own its player.");
#else
            Assert.Ignore("Loads assets through AssetDatabase; editor only.");
            yield break;
#endif
        }

        private static bool IsRestingAtGround(Vector3 position, float maxY)
        {
            return !float.IsNaN(position.x) && !float.IsNaN(position.y) && !float.IsNaN(position.z)
                && position.y >= GroundTopY - BelowGroundTolerance && position.y <= maxY;
        }
    }
}
