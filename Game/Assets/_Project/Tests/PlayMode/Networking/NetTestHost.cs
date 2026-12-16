using System;
using System.Collections;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using FishNet.Managing;
using FishNet.Managing.Object;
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

        private GameObject _root;
        private PrefabObjects _ownedPrefabs;

        /// <summary>
        /// Create the NetworkManager and start server then client on a free UDP port. Does not wait; use WaitForHostStarted.
        /// </summary>
        /// <param name="spawnablePrefabs">Collection of spawnable prefabs; null creates an empty one.</param>
        public static NetTestHost Create(PrefabObjects spawnablePrefabs = null)
        {
            if (NetworkManager.Instances.Count > 0)
                throw new InvalidOperationException("A NetworkManager already exists; a previous test did not clean up.");

            var host = new NetTestHost();
            try
            {
                host.Build(spawnablePrefabs);
            }
            catch
            {
                // Clean up a half-built manager so it cannot leak into later tests.
                host.Dispose();
                throw;
            }
            return host;
        }

        private void Build(PrefabObjects spawnablePrefabs)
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
            manager.SpawnablePrefabs = spawnablePrefabs;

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
            if (Manager != null && Manager.Initialized)
            {
                Manager.ClientManager.StopConnection();
                Manager.ServerManager.StopConnection(false);
            }
            if (_root != null)
                UnityEngine.Object.DestroyImmediate(_root);
            if (_ownedPrefabs != null)
                UnityEngine.Object.DestroyImmediate(_ownedPrefabs);
            Manager = null;
        }

        private static ushort FindFreeUdpPort()
        {
            // Bind port 0 so the OS picks a free port, then release it for Tugboat (UDP). A small race remains.
            using (var probe = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
                return (ushort)((IPEndPoint)probe.Client.LocalEndPoint).Port;
        }
    }
}
