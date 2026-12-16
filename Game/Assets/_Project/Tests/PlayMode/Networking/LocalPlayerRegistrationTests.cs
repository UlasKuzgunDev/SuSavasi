using System.Collections;
using FishNet.Managing.Object;
using FishNet.Object;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using WaterWar.Gameplay.Player;

namespace WaterWar.Tests.Networking.PlayMode
{
    /// <summary>
    /// Check that the owned player registers with LocalPlayer (camera and HUD hookup) and unregisters on stop.
    /// Assets load through AssetDatabase, so these tests run in the editor only; in a player they are ignored.
    /// Host limit: server and client share one object, so this checks the owner's registration, not a remote client's view.
    /// </summary>
    public class LocalPlayerRegistrationTests
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Net/NetPlayer.prefab";
        private const string PrefabCollectionPath = "Assets/DefaultPrefabObjects.asset";

        private NetTestHost _host;
        private NetworkObject _player;
        private int _changedCount;

        private void OnChanged() => _changedCount++;

        // LocalPlayer.ResetState is internal to Gameplay; Set(null, null) is the public way to clear all state.
        [SetUp]
        public void SetUp()
        {
            LocalPlayer.Set(null, null);
            _changedCount = 0;
            LocalPlayer.Changed += OnChanged;
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                LocalPlayer.Changed -= OnChanged;
                _host?.Dispose();
            }
            finally
            {
                _host = null;
                _player = null;
                LocalPlayer.Set(null, null);
            }
        }

        private IEnumerator StartHostWithPlayer()
        {
#if UNITY_EDITOR
            var playerPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath)?.GetComponent<NetworkObject>();
            var prefabs = UnityEditor.AssetDatabase.LoadAssetAtPath<PrefabObjects>(PrefabCollectionPath);
            Assert.IsNotNull(playerPrefab, $"Player prefab with a NetworkObject not found at {PlayerPrefabPath}.");
            Assert.IsNotNull(prefabs, $"Prefab collection not found at {PrefabCollectionPath}.");

            _host = NetTestHost.Create(prefabs, playerPrefab);
            yield return _host.WaitForHostStarted();
            yield return NetTestHost.WaitUntil(() => _host.SpawnedPlayers.Count > 0, NetTestHost.DefaultTimeoutSeconds,
                () => "No player was spawned after the client connected.");
            _player = _host.SpawnedPlayers[0];

            yield return NetTestHost.WaitUntil(() => LocalPlayer.Target != null, NetTestHost.DefaultTimeoutSeconds,
                () => "The owned player never registered with LocalPlayer.");
#else
            Assert.Ignore("Loads assets through AssetDatabase; editor only.");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator OwnedPlayer_RegistersWithLocalPlayer()
        {
            yield return StartHostWithPlayer();

            Assert.IsNotNull(_player.GetGraphicalObject(), "NetPlayer prefab must have a graphical object");
            var reader = _player.GetComponent<PlayerInputReader>();
            Assert.IsNotNull(reader, "Player prefab should have a PlayerInputReader.");

            Assert.AreSame(_player.GetGraphicalObject(), LocalPlayer.Target, "LocalPlayer should follow the graphical object.");
            Assert.AreNotSame(_player.transform, LocalPlayer.Target, "LocalPlayer should not follow the root transform.");
            Assert.AreSame(reader, LocalPlayer.Reader, "LocalPlayer should expose the player's own input reader.");
            Assert.IsTrue(reader.enabled, "The owner's input reader should be enabled.");
            Assert.GreaterOrEqual(_changedCount, 1, "LocalPlayer.Changed should have fired on registration.");
        }

        [UnityTest]
        public IEnumerator ClientStop_ClearsLocalPlayer_AndDisablesReader()
        {
            yield return StartHostWithPlayer();
            var reader = _player.GetComponent<PlayerInputReader>();

            // Stopping only the client runs OnStopClient on the still-spawned object (the server keeps running in host mode).
            _host.Manager.ClientManager.StopConnection();
            yield return NetTestHost.WaitUntil(() => LocalPlayer.Target == null, NetTestHost.DefaultTimeoutSeconds,
                () => "LocalPlayer was not cleared after the client stopped.");

            Assert.IsNull(LocalPlayer.Reader, "LocalPlayer should drop the reader.");
            Assert.IsTrue(_player.IsSpawned && _host.Manager.ServerManager.Objects.Spawned.ContainsKey(_player.ObjectId),
                "The server should still have the player spawned after only the client stopped.");
            Assert.IsFalse(reader.enabled, "The input reader should be disabled after the client stopped.");
        }
    }
}
