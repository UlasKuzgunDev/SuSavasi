using System.Collections;
using FishNet.Managing;
using FishNet.Transporting;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace WaterWar.Tests.Networking.PlayMode
{
    public class HostStartTests
    {
        private NetTestHost _host;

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
            }
        }

        [UnityTest]
        public IEnumerator Host_Starts_AndLocalClientConnects()
        {
            _host = NetTestHost.Create();
            yield return _host.WaitForHostStarted();

            var manager = _host.Manager;
            Assert.IsTrue(manager.IsServerStarted, "Server should be started.");
            Assert.IsTrue(manager.IsClientStarted, "Client should be started and authenticated.");
            Assert.IsTrue(manager.IsHostStarted, "Server and client in one process is a host.");
            Assert.AreEqual(1, manager.ServerManager.Clients.Count, "Server should see exactly the local client.");
            Assert.GreaterOrEqual(manager.ClientManager.Connection.ClientId, 0, "Client should have been assigned an id.");
        }

        [UnityTest]
        public IEnumerator Host_StopsCleanly_OnManualStop()
        {
            _host = NetTestHost.Create();
            yield return _host.WaitForHostStarted();
            var manager = _host.Manager;

            manager.ClientManager.StopConnection();
            manager.ServerManager.StopConnection(false);
            yield return NetTestHost.WaitUntil(
                () => !manager.IsServerStarted && !manager.IsClientStarted, NetTestHost.DefaultTimeoutSeconds,
                () => "Host did not stop within the timeout.");

            Assert.AreEqual(LocalConnectionState.Stopped, manager.TransportManager.Transport.GetConnectionState(true));
        }

        [UnityTest]
        public IEnumerator Dispose_RemovesNetworkManager()
        {
            _host = NetTestHost.Create();
            yield return _host.WaitForHostStarted();

            _host.Dispose();
            yield return null;

            Assert.AreEqual(0, NetworkManager.Instances.Count, "Dispose should leave no NetworkManager behind.");
        }
    }
}
