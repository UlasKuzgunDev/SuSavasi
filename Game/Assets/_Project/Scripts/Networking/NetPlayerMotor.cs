using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Transporting;
using FishNet.Utility.Template;
using UnityEngine;
using UnityEngine.InputSystem;
using WaterWar.Gameplay.Movement;

namespace WaterWar.Networking
{
    /// <summary>
    /// Move a capsule with client-side prediction using PlayerMovement.Step. The client sends only input; the server owns position and state.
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

        [Tooltip("Renderer tinted differently for the owner, to tell capsules apart.")]
        [SerializeField]
        private Renderer _tintRenderer;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private CharacterController _characterController;
        private MovementState _state;
        private bool _jumpLatched;
        private bool _loggedGrounded;
        private MovementInput _lastTickedInput;
        private uint _lastTickedTick;

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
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

            if (IsOwner && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
                _jumpLatched = true;
        }

        private void LogDebug()
        {
            Transform graphics = _tintRenderer != null ? _tintRenderer.transform : null;
            Debug.Log($"[NetDebug] {(IsServerStarted ? "server" : "client")} owner {OwnerId} isOwner {IsOwner} root {transform.position} graphics {(graphics != null ? graphics.position.ToString() : "null")} " +
                $"gfxActive {(graphics != null && graphics.gameObject.activeSelf)} rendererEnabled {(_tintRenderer != null && _tintRenderer.enabled)} cc {_characterController.enabled} visible {(_tintRenderer != null && _tintRenderer.isVisible)} " +
                $"vel {_state.Velocity} yaw {_state.Yaw} grounded {_state.IsGrounded}");
        }

        public override void OnStartServer()
        {
            Debug.Log($"[Net] Server spawned player, owner {OwnerId}");
        }

        public override void OnStartClient()
        {
            Debug.Log($"[Net] Client sees player, owner {OwnerId}, isOwner {IsOwner}");

            if (_tintRenderer == null)
                return;

            MaterialPropertyBlock block = new();
            block.SetColor(BaseColorId, IsOwner ? new Color(0.2f, 0.6f, 1f) : new Color(1f, 0.4f, 0.3f));
            _tintRenderer.SetPropertyBlock(block);
        }

        protected override void TimeManager_OnTick()
        {
            PerformReplicate(BuildInput());
        }

        protected override void TimeManager_OnPostTick()
        {
            CreateReconcile();
        }

        private ReplicateData BuildInput()
        {
            return IsOwner ? new ReplicateData { Input = SampleTemporaryInput() } : default;
        }

        // Temporary: replaced by PlayerInputReader.Sample() (decision #15). Jump is latched in Update.
        private MovementInput SampleTemporaryInput()
        {
            Vector2 move = Vector2.zero;
            bool sprint = false;
            bool aim = false;

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed) move.y += 1f;
                if (keyboard.sKey.isPressed) move.y -= 1f;
                if (keyboard.dKey.isPressed) move.x += 1f;
                if (keyboard.aKey.isPressed) move.x -= 1f;
                sprint = keyboard.leftShiftKey.isPressed;
            }

            Gamepad gamepad = Gamepad.current;
            if (gamepad != null && move == Vector2.zero)
                move = gamepad.leftStick.ReadValue();

            Mouse mouse = Mouse.current;
            if (mouse != null)
                aim = mouse.rightButton.isPressed;

            bool jump = _jumpLatched;
            _jumpLatched = false;

            return new MovementInput { Move = move, Jump = jump, Sprint = sprint, Aim = aim, Yaw = 0f };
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
