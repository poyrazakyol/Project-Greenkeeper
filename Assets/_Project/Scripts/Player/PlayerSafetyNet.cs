using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Safety net (M.8.5a, stays in shipped builds): a player who drops below
    /// <see cref="_fallLimitY"/> (fell through or off the world) is put back
    /// on the spawn point. Same player object as the controller and tools.
    /// The active tool use is released first so the mower/liner does not
    /// sweep a cut or stroke from the old position to the spawn point.
    /// M.10b: holding [R] does the same on request (player key, was a debug key).
    /// </summary>
    [RequireComponent(typeof(FirstPersonController))]
    public sealed class PlayerSafetyNet : MonoBehaviour
    {
        [SerializeField] private Vector3 _spawnPosition = new Vector3(0f, 0.05f, 0f);
        [SerializeField] private float _spawnYawDeg;
        [SerializeField] private float _fallLimitY = -5f;
        [Tooltip("M.10b: seconds [R] must be held to go back to the start point.")]
        [SerializeField] private float _holdSeconds = 1f;
        [Tooltip("M.10b: progress of the running [R] hold, 0-1 (player HUD bar).")]
        [SerializeField] private FloatEventChannelSO _holdChannel;

        private FirstPersonController _controller;
        private ToolController _tools;
        private PlayerInputProvider _input;
        private HoldTimer _hold;
        private float _lastHold;

        public Vector3 SpawnPosition => _spawnPosition;
        public int RespawnCount { get; private set; }

        public static bool ShouldRespawn(float y, float fallLimitY) => y < fallLimitY;

        private void Awake()
        {
            _controller = GetComponent<FirstPersonController>();
            _tools = GetComponent<ToolController>();
            _input = GetComponent<PlayerInputProvider>();
        }

        private void Update()
        {
            if (_input != null && _hold.Tick(_input.Respawn.WasPressedThisFrame(), _input.Respawn.IsPressed(),
                _input.ModalOpen, Time.unscaledDeltaTime, _holdSeconds))
            {
                Respawn();
            }
            if (_hold.Progress01 != _lastHold)
            {
                _lastHold = _hold.Progress01;
                if (_holdChannel != null)
                {
                    _holdChannel.Raise(_lastHold);
                }
            }
        }

        private void LateUpdate()
        {
            if (ShouldRespawn(transform.position.y, _fallLimitY))
            {
                Debug.LogWarning($"[SafetyNet] Player fell to y {transform.position.y:F1}; back to spawn.");
                Respawn();
            }
        }

        /// <summary>Puts the player on the spawn point.</summary>
        public void Respawn()
        {
            _tools?.ReleaseActiveUse();
            _controller.Teleport(_spawnPosition, _spawnYawDeg);
            RespawnCount++;
        }
    }
}
