using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Transporting;
using FishNet.Utility.Template;
using UnityEngine;
using WaterWar.Gameplay.Movement;
using WaterWar.Gameplay.Player;
using WaterWar.Gameplay.Weapons;

namespace WaterWar.Networking
{
    /// <summary>
    /// Move a character and run its weapon with client-side prediction using PlayerMovement.Step and WeaponMath.TryFire.
    /// The client sends only input; the server owns position, water, cooldown and shot count.
    /// </summary>
    public class NetPlayerMotor : TickNetworkBehaviour
    {
        public struct ReplicateData : IReplicateData
        {
            public MovementInput Input;
            public WeaponInput Weapon;
            private uint _tick;

            public void Dispose() { }
            public uint GetTick() => _tick;
            public void SetTick(uint value) => _tick = value;
        }

        public struct ReconcileData : IReconcileData
        {
            public Vector3 Position;
            public MovementState State;
            public WeaponState Weapon;
            private uint _tick;

            public ReconcileData(Vector3 position, MovementState state, WeaponState weapon)
            {
                Position = position;
                State = state;
                Weapon = weapon;
                _tick = 0;
            }

            public void Dispose() { }
            public uint GetTick() => _tick;
            public void SetTick(uint value) => _tick = value;
        }

        [Tooltip("Movement tuning. Falls back to MovementSettings.Default when empty. Never read from the network.")]
        [SerializeField]
        private MovementConfig _movementConfig;

        [Tooltip("Weapon tuning. Falls back to WeaponSettings.Default when empty. Never read from the network. Tick-based values assume 30 Hz.")]
        [SerializeField]
        private WeaponConfig _weaponConfig;

        [Tooltip("Camera geometry for the server's aim ray. Falls back to CameraGeometrySettings.Default when empty. Never read from the network.")]
        [SerializeField]
        private CameraGeometryConfig _geometryConfig;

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

        private WeaponState _weaponState;

        // Replace the owner's sampled movement input. Null in the game; the server still sanitizes in PlayerMovement.Step.
        // While this is set and WeaponInputOverride is not, the weapon input is default (no fire).
        internal System.Func<MovementInput> InputOverride;

        // Replace the owner's sampled weapon input. Null in the game; the server still validates in WeaponMath.TryFire.
        internal System.Func<WeaponInput> WeaponInputOverride;

        /// <summary>
        /// What an authoritative shot hands to the server projectile code (N2b).
        /// </summary>
        internal struct ServerFireEvent
        {
            /// <summary>Server tick (TimeManager.LocalTick). Never use ReplicateData.GetTick(): on the server it is a client-written value (#18).</summary>
            public uint ServerTick;
            public int OwnerId;
            /// <summary>Team of the shooter at the time of the shot (Solo mode: OwnerId).</summary>
            public int TeamId;
            public FireResult Result;
            public bool Aim;
            /// <summary>Authoritative yaw after the movement step.</summary>
            public float Yaw;
            /// <summary>Raw client value, only finite-checked by TryFire. ServerProjectileSystem clamps it through AimGeometry.TrySanitizeAngles / TryBuildProjectile before use.</summary>
            public float Pitch;
            /// <summary>Authoritative position after the movement step.</summary>
            public Vector3 Position;
        }

        /// <summary>
        /// Raised only on the server, once per accepted shot, on authoritative ticks (never during a replay). N2b creates the projectile here.
        /// Clients never raise it; N2c needs a separate owner-prediction hook for client visuals.
        /// </summary>
        internal event System.Action<ServerFireEvent> ServerFired;

        /// <summary>Weapon state of this copy. Meaningful only on the server (authoritative) and on the owner (predicted); spectator copies never update it.</summary>
        internal WeaponState CurrentWeaponState => _weaponState;

        /// <summary>Team of this player. Server-owned; equals OwnerId until real teams exist (N4 replaces this one assignment).</summary>
        internal int TeamId { get; private set; } = -1;

        /// <summary>Weapon tuning of this player, sanitized. Read from the prefab config only, never from the network.</summary>
        internal WeaponSettings WeaponSettings => WeaponSettings.Sanitize(_weaponConfig != null ? _weaponConfig.Settings : WeaponSettings.Default);

        /// <summary>Camera geometry of this player for the server's aim ray. Read from the prefab config only, never from the network.</summary>
        internal CameraGeometrySettings Geometry => CameraGeometrySettings.Sanitize(_geometryConfig != null ? _geometryConfig.Settings : CameraGeometrySettings.Default);

        /// <summary>Set the team on the server. Ignored unless the server runs; no network path reaches it.</summary>
        internal void SetTeamIdForTests(int teamId)
        {
            if (IsServerStarted)
                TeamId = teamId;
        }

        /// <summary>Weapon state of a freshly spawned player: empty, or a full tank when the server was started with -fulltank.</summary>
        internal static WeaponState StartingWeaponState(bool fullTank, in WeaponSettings settings)
            => fullTank ? WeaponMath.AddWater(default, settings.Capacity, settings) : default;

        /// <summary>Whether the process command line contains the flag. Pure, so it can be tested.</summary>
        internal static bool HasFlag(string[] args, string flag) => args != null && System.Array.IndexOf(args, flag) >= 0;

        /// <summary>Give the server a known weapon state, for example a full tank. Ignored unless the server runs; no network path reaches it.</summary>
        internal void SetWeaponStateForTests(WeaponState state)
        {
            if (IsServerStarted)
                _weaponState = state;
        }

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            _reader = GetComponent<PlayerInputReader>();
            SetTickCallbacks(TickCallback.Tick | TickCallback.PostTick);
        }

        // Log every player once per second when started with -netdebug.
        internal static readonly bool NetDebug = HasFlag(System.Environment.GetCommandLineArgs(), "-netdebug");

        // Manual testing only: spawn players with a full tank. Read from this process's own command line, so no client can set it.
        private static readonly bool FullTank = HasFlag(System.Environment.GetCommandLineArgs(), "-fulltank");

        private ServerProjectileSystem _projectileSystem;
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
                $"vel {_state.Velocity} yaw {_state.Yaw} grounded {_state.IsGrounded} water {_weaponState.Water} shot {_weaponState.ShotIndex} cooldown {_weaponState.CooldownTicks} materials [{string.Join(", ", System.Array.ConvertAll(GetComponentsInChildren<Renderer>(true), r => string.Join("/", System.Array.ConvertAll(r.sharedMaterials, m => m != null ? m.name : "null"))))}]");
        }

        public override void OnStartServer()
        {
            Animator animator = GetComponentInChildren<Animator>(true);
            PlayerAnimationDriver driver = GetComponentInChildren<PlayerAnimationDriver>(true);
            if (TimeManager.TickRate != WeaponSettings.AssumedTickRate)
                Debug.LogWarning($"[Net] Tick rate is {TimeManager.TickRate} Hz but weapon tick values assume {WeaponSettings.AssumedTickRate} Hz; recompute FireIntervalTicks and LifetimeTicks.");

            TeamId = OwnerId;
            if (FullTank)
                _weaponState = StartingWeaponState(true, WeaponSettings);

            _projectileSystem = NetworkManager.GetComponent<ServerProjectileSystem>();
            ServerFired -= OnServerFired;
            if (_projectileSystem != null)
                ServerFired += OnServerFired;
            else
                Debug.LogWarning("[Net] No ServerProjectileSystem on the NetworkManager; shots create no projectiles.");

            Debug.Log($"[Net] Server spawned player, owner {OwnerId}; animator enabled: {animator != null && animator.enabled}, driver enabled: {driver != null && driver.enabled}");
        }

        public override void OnStopServer()
        {
            ServerFired -= OnServerFired;
            _projectileSystem = null;
        }

        private void OnServerFired(ServerFireEvent fired)
        {
            if (_projectileSystem != null)
                _projectileSystem.EnqueueShot(this, fired);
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
            if (!IsOwner)
                return default;

            // Sample movement and weapon in one call (#18).
            MovementInput movement;
            WeaponInput weapon;
            if (InputOverride != null)
            {
                movement = InputOverride();
                weapon = default;
            }
            else
            {
                movement = _reader.Sample(out weapon);
            }
            if (WeaponInputOverride != null)
                weapon = WeaponInputOverride();

            return new ReplicateData { Input = movement, Weapon = weapon };
        }

        /// <summary>
        /// Build the authoritative state. The server sends it to clients; clients keep a local copy as fallback.
        /// </summary>
        public override void CreateReconcile()
        {
            PerformReconcile(new ReconcileData(transform.position, _state, _weaponState));
        }

        [Replicate]
        private void PerformReplicate(ReplicateData rd, ReplicateState state = ReplicateState.Invalid, Channel channel = Channel.Unreliable)
        {
            // Step sanitizes input and settings; run the same sequence on server and in client replays.
            MovementSettings settings = _movementConfig != null ? _movementConfig.Settings : MovementSettings.Default;
            float delta = (float)TimeManager.TickDelta;

            // Default data on ticks without real input would snap Yaw to 0: use NaN so Step keeps the state's Yaw.
            MovementInput input = rd.Input;
            WeaponInput weapon = rd.Weapon;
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
            {
                input = new MovementInput { Yaw = float.NaN };
                // No input, no shot. TryFire still runs below so the cooldown counts down the same on server and in replays.
                weapon = default;
            }

            MovementState next = PlayerMovement.Step(_state, input, settings, delta);
            _characterController.Move(next.Velocity * delta);
            next.IsGrounded = _characterController.isGrounded;
            transform.rotation = Quaternion.Euler(0f, next.Yaw, 0f);
            _state = next;

            // Run TryFire once per replicated tick, after movement, with the input the movement step used.
            // Spectators skip it: they never own weapon state, and the server never trusts them.
            if (IsServerStarted || IsOwner)
            {
                WeaponSettings weaponSettings = _weaponConfig != null ? _weaponConfig.Settings : WeaponSettings.Default;
                _weaponState = WeaponMath.TryFire(_weaponState, weapon, input, weaponSettings, out FireResult fire);

                // Authoritative ticks only: the server never replays; clients replay with ReplicateState.Replayed.
                if (fire.Fired && IsServerStarted && !state.ContainsReplayed())
                {
                    ServerFired?.Invoke(new ServerFireEvent
                    {
                        ServerTick = TimeManager.LocalTick,
                        OwnerId = OwnerId,
                        TeamId = TeamId,
                        Result = fire,
                        Aim = input.Aim,
                        Yaw = next.Yaw,
                        Pitch = weapon.Pitch,
                        Position = transform.position,
                    });
                }
            }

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
            // Spectators keep no weapon state.
            if (IsServerStarted || IsOwner)
                _weaponState = rd.Weapon;
            _characterController.enabled = true;
        }
    }
}
