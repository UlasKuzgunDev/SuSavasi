using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using FishNet.Component.Spawning;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using FishNet.Transporting;
using FishNet.Transporting.Tugboat;
using UnityEngine;
using UnityEngine.TestTools;

namespace WaterWar.Tests.Networking.PlayMode
{
    /// <summary>
    /// Build a NetworkManager from code and run server + client in one process (Host). No scene and no
    /// NetSpikeBootstrap, so command-line args and the fixed port 7770 cannot interfere. Always call Dispose.
    /// </summary>
    public sealed class NetTestHost : IDisposable
    {
        public const float DefaultTimeoutSeconds = 20f;

        public NetworkManager Manager { get; private set; }
        public ushort Port { get; private set; }

        /// <summary>Server projectile system on the manager object, as NetSpikeBootstrap adds it in the game.</summary>
        public WaterWar.Networking.ServerProjectileSystem Projectiles { get; private set; }

        /// <summary>Players spawned by the PlayerSpawner, in spawn order. Empty when no player prefab was given.</summary>
        public List<NetworkObject> SpawnedPlayers { get; } = new List<NetworkObject>();

        private GameObject _root;
        private PrefabObjects _ownedPrefabs;
        private PrefabObjects _suppliedPrefabs;

        /// <summary>
        /// Create the NetworkManager and start server then client on a free UDP port. Does not wait; use WaitForHostStarted.
        /// </summary>
        /// <param name="spawnablePrefabs">Collection of spawnable prefabs; null creates an empty one.</param>
        /// <param name="playerPrefab">When set, a Fish-Net PlayerSpawner spawns it for every connecting client, as the NetSpike scene does.</param>
        /// <param name="spawnPoint">Spawn position and rotation for players; null uses the prefab's own transform.</param>
        public static NetTestHost Create(PrefabObjects spawnablePrefabs = null, NetworkObject playerPrefab = null, Transform spawnPoint = null)
        {
            if (NetworkManager.Instances.Count > 0)
                throw new InvalidOperationException("A NetworkManager already exists; a previous test did not clean up.");

            var host = new NetTestHost();
            try
            {
                host.Build(spawnablePrefabs, playerPrefab, spawnPoint);
            }
            catch
            {
                // Clean up a half-built manager so it cannot leak into later tests.
                host.Dispose();
                throw;
            }
            return host;
        }

        private void Build(PrefabObjects spawnablePrefabs, NetworkObject playerPrefab, Transform spawnPoint)
        {
            // Inactive object: NetworkManager.Awake needs SpawnablePrefabs set first, so activate after setting it.
            _root = new GameObject("NetTestHost");
            _root.SetActive(false);

            Tugboat transport = _root.AddComponent<Tugboat>();

#if UNITY_EDITOR
            // Expect the Reset error; the collection is set right below. Recheck after a Fish-Net upgrade.
            LogAssert.Expect(LogType.Error, new Regex("SpawnablePrefabs is null on NetTestHost"));
#endif
            NetworkManager manager = _root.AddComponent<NetworkManager>();

            if (spawnablePrefabs == null)
            {
                _ownedPrefabs = ScriptableObject.CreateInstance<SinglePrefabObjects>();
                spawnablePrefabs = _ownedPrefabs;
            }
            _suppliedPrefabs = spawnablePrefabs;
            manager.SpawnablePrefabs = spawnablePrefabs;

            // Added after NetworkManager so its Awake finds the manager already initialized.
            Projectiles = _root.AddComponent<WaterWar.Networking.ServerProjectileSystem>();
            if (playerPrefab != null)
            {
                PlayerSpawner spawner = _root.AddComponent<PlayerSpawner>();
                spawner.SetPlayerPrefab(playerPrefab);
                if (spawnPoint != null)
                    spawner.Spawns = new[] { spawnPoint };
                spawner.OnSpawned += SpawnedPlayers.Add;
            }

            _root.SetActive(true);
            Manager = manager;

            // Awake returns early on failure and leaves the manager uninitialized.
            if (!manager.Initialized)
                throw new InvalidOperationException("NetworkManager failed to initialize; see the Fish-Net error above.");

            manager.ServerManager.SetStartOnHeadless(false);

            Port = FindFreeUdpPort();
            transport.SetPort(Port);
            transport.SetClientAddress("127.0.0.1");

            if (!manager.ServerManager.StartConnection())
                throw new InvalidOperationException($"Server failed to start on port {Port}.");
            if (!manager.ClientManager.StartConnection())
                throw new InvalidOperationException($"Client failed to start on port {Port}.");
        }

        /// <summary>
        /// Wait until the server runs and the local client is connected. Fail with a clear message on timeout.
        /// </summary>
        public IEnumerator WaitForHostStarted(float timeoutSeconds = DefaultTimeoutSeconds)
        {
            yield return WaitUntil(() => Manager.IsServerStarted && Manager.IsClientStarted, timeoutSeconds,
                () => $"Host did not start within {timeoutSeconds}s (server state: {Manager.TransportManager.Transport.GetConnectionState(true)}, client state: {Manager.TransportManager.Transport.GetConnectionState(false)}).");
        }

        /// <summary>
        /// Yield until the condition is true; fail with the message after a real-time timeout. Never waits forever.
        /// </summary>
        public static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds, Func<string> timeoutMessage)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline)
                    throw new TimeoutException(timeoutMessage());
                yield return null;
            }
        }

        public void Dispose()
        {
            // Order: stop client and server, destroy players, destroy the manager object, then destroy owned assets.
            PrefabObjects runtimeCopy = Manager != null ? Manager.SpawnablePrefabs : null;
            if (Manager != null && Manager.Initialized)
            {
                Manager.ClientManager.StopConnection();
                Manager.ServerManager.StopConnection(false);
            }
            foreach (NetworkObject player in SpawnedPlayers)
            {
                if (player != null)
                    UnityEngine.Object.DestroyImmediate(player.gameObject);
            }
            SpawnedPlayers.Clear();
            if (_root != null)
                UnityEngine.Object.DestroyImmediate(_root);
            if (_ownedPrefabs != null)
                UnityEngine.Object.DestroyImmediate(_ownedPrefabs);
            DestroyRuntimeCopy(runtimeCopy);
            Manager = null;
        }

        // NetworkManager.Awake replaces a DefaultPrefabObjects asset with a runtime copy; destroy that copy, never the asset.
        private void DestroyRuntimeCopy(PrefabObjects collection)
        {
            if (collection == null || collection == _ownedPrefabs || collection == _suppliedPrefabs)
                return;
#if UNITY_EDITOR
            if (UnityEditor.EditorUtility.IsPersistent(collection))
                return;
#endif
            UnityEngine.Object.DestroyImmediate(collection);
        }

        private static ushort FindFreeUdpPort()
        {
            // Bind port 0 so the OS picks a free port, then release it for Tugboat (UDP). A small race remains.
            using (var probe = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
                return (ushort)((IPEndPoint)probe.Client.LocalEndPoint).Port;
        }
    }
}
