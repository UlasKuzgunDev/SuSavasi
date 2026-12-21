using FishNet;
using FishNet.Managing;
using FishNet.Managing.Server;
using FishNet.Managing.Transporting;
using FishNet.Transporting;
using UnityEngine;

namespace WaterWar.Networking
{
    /// <summary>
    /// Start server and/or client for the spike scene from command-line args or a minimal GUI.
    /// Args: -server | -client | -host, -address &lt;ip&gt;, -port &lt;n&gt;, -simlatency.
    /// </summary>
    public class NetSpikeBootstrap : MonoBehaviour
    {
        private const long SimLatencyMs = 150;
        private const double SimPacketLoss = 0.02;

        [SerializeField]
        private NetworkManager _networkManager;

        private string _address = "127.0.0.1";
        private ushort _port;
        private bool _simLatency;
        private bool _started;

        private void Awake()
        {
            if (_networkManager == null)
                _networkManager = InstanceFinder.NetworkManager;

            if (_networkManager.GetComponent<ServerProjectileSystem>() == null)
                _networkManager.gameObject.AddComponent<ServerProjectileSystem>();

            // Own startup here; Fish-Net's headless auto-start would ignore -client and -port.
            ServerManager serverManager = _networkManager.GetComponent<ServerManager>();
            if (serverManager != null)
                serverManager.SetStartOnHeadless(false);
        }

        private void Start()
        {

            _port = _networkManager.TransportManager.Transport.GetPort();
            ParseArgs(out bool server, out bool client, out bool host);

            ApplySimulator();
            LogConnectionEvents();

            if (host)
                StartHost();
            else if (server)
                StartServer();
            else if (client)
                StartClient();
#if UNITY_SERVER
            else
                StartServer();
#else
            else if (Application.isBatchMode)
                StartServer();
#endif
        }

        private void ParseArgs(out bool server, out bool client, out bool host)
        {
            server = client = host = false;
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "-server": server = true; break;
                    case "-client": client = true; break;
                    case "-host": host = true; break;
                    case "-simlatency": _simLatency = true; break;
                    case "-address":
                        if (i + 1 < args.Length)
                            _address = args[++i];
                        else
                            Debug.LogWarning($"-address needs a value; using {_address}.");
                        break;
                    case "-port":
                        if (i + 1 < args.Length && ushort.TryParse(args[i + 1], out ushort port))
                        {
                            _port = port;
                            i++;
                        }
                        else
                        {
                            Debug.LogWarning($"-port needs a number from 0 to 65535; using {_port}.");
                        }
                        break;
                }
            }
        }

        private void ApplySimulator()
        {
            LatencySimulator sim = _networkManager.TransportManager.LatencySimulator;
            sim.SetLatency(SimLatencyMs);
            sim.SetPacketLoss(SimPacketLoss);
            sim.SetEnabled(_simLatency);
        }

        private void LogConnectionEvents()
        {
            _networkManager.ServerManager.OnServerConnectionState += args => Debug.Log($"[Net] Server state: {args.ConnectionState} (port {_port})");
            _networkManager.ServerManager.OnRemoteConnectionState += (conn, args) => Debug.Log($"[Net] Remote client {conn.ClientId}: {args.ConnectionState}");
            _networkManager.ClientManager.OnClientConnectionState += args => Debug.Log($"[Net] Client state: {args.ConnectionState}");
        }

        private void StartServer()
        {
            _networkManager.TransportManager.Transport.SetPort(_port);
            _networkManager.ServerManager.StartConnection();
            _started = true;
        }

        private void StartClient()
        {
            _networkManager.TransportManager.Transport.SetPort(_port);
            _networkManager.ClientManager.StartConnection(_address, _port);
            _started = true;
        }

        private void StartHost()
        {
            StartServer();
            _networkManager.ClientManager.StartConnection();
        }

        private void OnGUI()
        {
            if (!Application.isEditor && !Debug.isDebugBuild)
                return;

            GUILayout.BeginArea(new Rect(10, 10, 260, 220));
            bool simulate = GUILayout.Toggle(_simLatency, $"Simulate {SimLatencyMs} ms + {SimPacketLoss * 100:0}% loss");
            if (simulate != _simLatency)
            {
                _simLatency = simulate;
                ApplySimulator();
            }

            if (!_started)
            {
                _address = GUILayout.TextField(_address);
                if (GUILayout.Button("Server")) StartServer();
                if (GUILayout.Button("Client")) StartClient();
                if (GUILayout.Button("Host")) StartHost();
            }
            GUILayout.EndArea();
        }
    }
}
