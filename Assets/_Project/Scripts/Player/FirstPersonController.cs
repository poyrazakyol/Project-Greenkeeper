using UnityEngine;
using UnityEngine.InputSystem;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// CharacterController-based first-person locomotion: walk, sprint, gravity.
    /// Yaw rotation is handled by <see cref="MouseLook"/> on the same object.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerInputProvider))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        [SerializeField] private float _walkSpeed = 3.5f;
        [SerializeField] private float _sprintSpeed = 6.0f;
        [SerializeField] private float _gravity = -9.81f;
        [SerializeField] private float _groundedStickVelocity = -2f;

        [Tooltip("M.10c: keeps a loaded position out of the solid goals.")]
        [SerializeField] private Greenkeeper.Pitch.StadiumDefinitionSO _stadium;

        private CharacterController _controller;
        private PlayerInputProvider _input;
        private float _verticalVelocity;
        // M.5b: equipped tool scales walk/sprint (Pro equipment). Same player
        // object and subsystem — optional, absent in bare test rigs.
        private ToolController _tools;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _input = GetComponent<PlayerInputProvider>();
            _tools = GetComponent<ToolController>();
        }

        /// <summary>
        /// M.8 load: places the player (body yaw only; camera pitch lives on
        /// MouseLook). The CharacterController is toggled so the move is not
        /// undone by its cached position. A spot inside a goal's solid parts
        /// (saved before M.10c) becomes the nearest free one.
        /// </summary>
        public void Teleport(Vector3 position, float yawDeg)
        {
            if (_stadium != null)
            {
                position = Greenkeeper.Pitch.GoalLayout.NearestFree(position, _controller.radius + _controller.skinWidth,
                    _stadium.pitchLengthM * 0.5f, _stadium.boundaryMarginM);
            }
            bool wasEnabled = _controller.enabled;
            _controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yawDeg, 0f));
            _controller.enabled = wasEnabled;
            _verticalVelocity = 0f;
        }

        /// <summary>Moves the player by a world offset with collisions (goal clearance, M.10c).</summary>
        public void Push(Vector3 offset) => _controller.Move(offset);

        /// <summary>Horizontal speed chosen this frame (m/s), for verification drivers.</summary>
        public float CurrentSpeed { get; private set; }

        private void Update()
        {
            Vector2 move = _input.Move.ReadValue<Vector2>();
            // M.8.5a: push tools run at walking pace while in use; sprint is
            // for getting around (MoveSpeedRule).
            bool hasTools = _tools != null && _tools.Mower != null;
            float speed = MoveSpeedRule.Resolve(_walkSpeed, _sprintSpeed,
                hasTools ? _tools.CurrentMoveSpeedMultiplier : 1f,
                _input.Sprint.IsPressed(), hasTools && _tools.IsPushToolInUse);
            CurrentSpeed = speed;

            Vector3 planar = (transform.right * move.x + transform.forward * move.y) * speed;

            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = _groundedStickVelocity;
            }
            _verticalVelocity += _gravity * Time.deltaTime;

            _controller.Move((planar + Vector3.up * _verticalVelocity) * Time.deltaTime);
        }
    }
}
