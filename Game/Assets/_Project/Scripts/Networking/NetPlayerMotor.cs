using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Transporting;
using FishNet.Utility.Template;
using UnityEngine;
using WaterWar.Gameplay.Movement;
using WaterWar.Gameplay.Player;

namespace WaterWar.Networking
{
    /// <summary>
    /// Move a character with client-side prediction using PlayerMovement.Step. The client sends only input; the server owns position and state.
    /// </summary>
    public class NetPlayerMotor : TickNetworkBehaviour
    {
        public struct ReplicateData : IReplicateData
        {
            public MovementInput Input;
            private uint _tick;

            public void Dispose() { }
            public uint GetTick() => _tick;
            public void SetTick(uint value) => _tick = value;
        }

        public struct ReconcileData : IReconcileData
        {
            public Vector3 Position;
            public MovementState State;
            private uint _tick;

            public ReconcileData(Vector3 position, MovementState state)
            {
                Position = position;
                State = state;
                _tick = 0;
            }

            public void Dispose() { }
            public uint GetTick() => _tick;
            public void SetTick(uint value) => _tick = value;
        }

        [Tooltip("Movement tuning. Falls back to MovementSettings.Default when empty. Never read from the network.")]
        [SerializeField]
        private MovementConfig _movementConfig;

        [Tooltip("Team materials. A player gets TeamMaterials[OwnerId % Length] on its M_TeamColor slot, until a team system exists.")]
        [SerializeField]
        private Material[] _teamMaterials;

        private const string TeamColorSlotName = "M_TeamColor";

        private CharacterController _characterController;
        private MovementState _state;
        private PlayerInputReader _reader;
        private bool _loggedGrounded;
        private MovementInput _lastTickedInput;
        private uint _lastTickedTick;

        // Test seam: replaces the owner's sampled input. Null in the game; the server still sanitizes in PlayerMovement.Step.
        internal System.Func<MovementInput> InputOverride;

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            _reader = GetComponent<PlayerInputReader>();
            SetTickCallbacks(TickCallback.Tick | TickCallback.PostTick);
        }

        // Log every player once per second when started with -netdebug.
        private static readonly bool NetDebug = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-netdebug") >= 0;
        private float _nextDebugLog;

        private void Update()
        {
            if (NetDebug && IsSpawned && Time.unscaledTime >= _nextDebugLog)
            {
                _nextDebugLog = Time.unscaledTime + 1f;
                LogDebug();
            }
        }

        private void LogDebug()
        {
            Renderer renderer = GetComponentInChildren<Renderer>();
            Transform graphics = NetworkObject.GetGraphicalObject();
            Debug.Log($"[NetDebug] {(IsServerStarted ? "server" : "client")} owner {OwnerId} isOwner {IsOwner} root {transform.position} graphics {(graphics != null ? graphics.position.ToString() : "null")} " +
                $"gfxActive {(graphics != null && graphics.gameObject.activeSelf)} rendererEnabled {(renderer != null && renderer.enabled)} cc {_characterController.enabled} visible {(renderer != null && renderer.isVisible)} " +
                $"vel {_state.Velocity} yaw {_state.Yaw} grounded {_state.IsGrounded} materials [{string.Join(", ", System.Array.ConvertAll(GetComponentsInChildren<Renderer>(true), r => string.Join("/", System.Array.ConvertAll(r.sharedMaterials, m => m != null ? m.name : "null"))))}]");
        }

        public override void OnStartServer()
        {
            Animator animator = GetComponentInChildren<Animator>(true);
            PlayerAnimationDriver driver = GetComponentInChildren<PlayerAnimationDriver>(true);
            Debug.Log($"[Net] Server spawned player, owner {OwnerId}; animator enabled: {animator != null && animator.enabled}, driver enabled: {driver != null && driver.enabled}");
        }

        public override void OnStartClient()
        {
            Debug.Log($"[Net] Client sees player, owner {OwnerId}, isOwner {IsOwner}");

            ApplyOwnership();

            ApplyTeamMaterial();
        }

        // Same color on every client: derived from OwnerId only. Assigning sharedMaterials avoids per-renderer material instances.
        private void ApplyTeamMaterial()
        {
            if (_teamMaterials == null || _teamMaterials.Length == 0)
                return;

            Material team = _teamMaterials[(OwnerId % _teamMaterials.Length + _teamMaterials.Length) % _teamMaterials.Length];
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] != null && materials[i].name.StartsWith(TeamColorSlotName))
                    {
                        materials[i] = team;
                        changed = true;
                    }
                }
                if (changed)
                    renderer.sharedMaterials = materials;
            }
        }

        public override void OnOwnershipClient(NetworkConnection prevOwner)
        {
            ApplyOwnership();
        }

        public override void OnStopClient()
        {
            _reader.enabled = false;
            LocalPlayer.Clear(FollowTarget);
        }

        // Follow the smoothed graphics child: the root moves per tick and snaps on reconcile.
        private Transform FollowTarget => NetworkObject.GetGraphicalObject() != null ? NetworkObject.GetGraphicalObject() : transform;

        // The reader is disabled on the prefab; only the owner reads input and drives the camera.
        private void ApplyOwnership()
        {
            if (IsOwner)
            {
                _reader.enabled = true;
                LocalPlayer.Set(FollowTarget, _reader);
            }
            else
            {
                _reader.enabled = false;
                LocalPlayer.Clear(FollowTarget);
            }
        }

        protected override void TimeManager_OnTick()
        {
            // Skip ticks on a deactivated object: a host keeps the tick subscription for a few ticks after a server despawn,
            // until the client processes the despawn. This also stops the simulation if the motor component is disabled.
            if (!isActiveAndEnabled)
                return;

            PerformReplicate(BuildInput());
        }

        protected override void TimeManager_OnPostTick()
        {
            if (!isActiveAndEnabled)
                return;

            CreateReconcile();
        }

        private ReplicateData BuildInput()
        {
            return IsOwner ? new ReplicateData { Input = InputOverride != null ? InputOverride() : _reader.Sample() } : default;
        }

        /// <summary>
        /// Build the authoritative state. The server sends it to clients; clients keep a local copy as fallback.
        /// </summary>
        public override void CreateReconcile()
        {
            PerformReconcile(new ReconcileData(transform.position, _state));
        }

        [Replicate]
        private void PerformReplicate(ReplicateData rd, ReplicateState state = ReplicateState.Invalid, Channel channel = Channel.Unreliable)
        {
            // Step sanitizes input and settings; run the same sequence on server and in client replays.
            MovementSettings settings = _movementConfig != null ? _movementConfig.Settings : MovementSettings.Default;
            float delta = (float)TimeManager.TickDelta;

            // Default data on ticks without real input would snap Yaw to 0: use NaN so Step keeps the state's Yaw.
            MovementInput input = rd.Input;
            bool hasInput = state.ContainsCreated();
            if (!IsServerStarted && !IsOwner)
            {
                // Spectators: predict at most 1 tick ahead from the last real input, never a jump (as the Fish-Net demo does).
                if (state.ContainsTicked() && hasInput)
                {
                    _lastTickedInput = rd.Input;
                    _lastTickedTick = rd.GetTick();
                }
                else if (state.IsFuture() && rd.GetTick() - _lastTickedTick <= 1)
                {
                    input = _lastTickedInput;
                    input.Jump = false;
                    hasInput = true;
                }
            }
            if (!hasInput)
                input = new MovementInput { Yaw = float.NaN };

            MovementState next = PlayerMovement.Step(_state, input, settings, delta);
            _characterController.Move(next.Velocity * delta);
            next.IsGrounded = _characterController.isGrounded;
            transform.rotation = Quaternion.Euler(0f, next.Yaw, 0f);
            _state = next;

            if (IsServerStarted && !_loggedGrounded && next.IsGrounded)
            {
                _loggedGrounded = true;
                Debug.Log($"[Net] Player {OwnerId} grounded at {transform.position}");
            }
        }

        [Reconcile]
        private void PerformReconcile(ReconcileData rd, Channel channel = Channel.Unreliable)
        {
            // Disable the controller while teleporting, or it keeps its old cached position (same as the Fish-Net CharacterController demo).
            _characterController.enabled = false;
            transform.position = rd.Position;
            transform.rotation = Quaternion.Euler(0f, rd.State.Yaw, 0f);
            _state = rd.State;
            _characterController.enabled = true;
        }
    }
}
