using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Transporting;
using FishNet.Utility.Template;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WaterWar.Networking
{
    /// <summary>
    /// Move a capsule with client-side prediction. The client sends only a 2D move direction; the server owns speed and position.
    /// </summary>
    public class NetPlayerMotor : TickNetworkBehaviour
    {
        public struct ReplicateData : IReplicateData
        {
            public Vector2 Move;
            private uint _tick;

            public void Dispose() { }
            public uint GetTick() => _tick;
            public void SetTick(uint value) => _tick = value;
        }

        public struct ReconcileData : IReconcileData
        {
            public Vector3 Position;
            private uint _tick;

            public ReconcileData(Vector3 position)
            {
                Position = position;
                _tick = 0;
            }

            public void Dispose() { }
            public uint GetTick() => _tick;
            public void SetTick(uint value) => _tick = value;
        }

        [Tooltip("Units per second. Server-side value; never read from the client.")]
        [SerializeField]
        private float _moveSpeed = 5f;

        [Tooltip("Renderer tinted differently for the owner, to tell capsules apart.")]
        [SerializeField]
        private Renderer _tintRenderer;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private void Awake()
        {
            SetTickCallbacks(TickCallback.Tick | TickCallback.PostTick);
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

        /// <summary>
        /// Sample input for this tick. Only the owner has input; everyone else returns default.
        /// </summary>
        private ReplicateData BuildInput()
        {
            if (!IsOwner)
                return default;

            Vector2 move = Vector2.zero;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed) move.y += 1f;
                if (keyboard.sKey.isPressed) move.y -= 1f;
                if (keyboard.dKey.isPressed) move.x += 1f;
                if (keyboard.aKey.isPressed) move.x -= 1f;
            }

            Gamepad gamepad = Gamepad.current;
            if (gamepad != null && move == Vector2.zero)
                move = gamepad.leftStick.ReadValue();

            return new ReplicateData { Move = move };
        }

        /// <summary>
        /// Build the authoritative state. The server sends it to clients; clients keep a local copy as fallback.
        /// </summary>
        public override void CreateReconcile()
        {
            PerformReconcile(new ReconcileData(transform.position));
        }

        [Replicate]
        private void PerformReplicate(ReplicateData rd, ReplicateState state = ReplicateState.Invalid, Channel channel = Channel.Unreliable)
        {
            // Validate on every run; the server applies client input here and clients replay it.
            Vector2 move = MoveInputSanitizer.Sanitize(rd.Move);
            float delta = (float)TimeManager.TickDelta;
            transform.position += new Vector3(move.x, 0f, move.y) * (_moveSpeed * delta);
        }

        [Reconcile]
        private void PerformReconcile(ReconcileData rd, Channel channel = Channel.Unreliable)
        {
            transform.position = rd.Position;
        }
    }
}
