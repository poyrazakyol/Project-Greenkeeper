using Greenkeeper.Core.Events;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Owns the Player action map of the shared input asset so sibling
    /// components (movement, look, tools later) read one action state.
    /// Actions are resolved by name once in Awake; a missing action throws
    /// immediately instead of failing silently at first read.
    /// While a modal screen is open (OnUiModalChanged, M.4 report card) the
    /// Player map is suspended — no walking, looking, tool use or End Day —
    /// and the cursor is released so the screen's buttons can be clicked.
    /// </summary>
    public sealed class PlayerInputProvider : MonoBehaviour
    {
        [SerializeField] private InputActionAsset _actionsAsset;
        [Tooltip("Modal UI open/closed (M.4). Optional: without it input is never suspended.")]
        [SerializeField] private BoolEventChannelSO _uiModalChannel;

        public InputAction Move { get; private set; }
        public InputAction Look { get; private set; }
        public InputAction Sprint { get; private set; }
        public InputAction UseTool { get; private set; }
        public InputAction Interact { get; private set; }
        public InputAction HeightAdjust { get; private set; }
        public InputAction ToolWheel { get; private set; }
        public InputAction EndDay { get; private set; }
        public InputAction TimeScale { get; private set; }
        /// <summary>M.10b: hold to go back to the start point.</summary>
        public InputAction Respawn { get; private set; }
        /// <summary>M.10b: hold to colour the pitch for the held tool (Tab).</summary>
        public InputAction Tablet { get; private set; }
        /// <summary>M.6: direct tool selection, 1–5 (Mower, Liner, Hose, Repair, Sprinkler); Q still cycles.</summary>
        public InputAction[] ToolSlots { get; private set; }

        /// <summary>True while a modal screen suspends player input.</summary>
        public bool ModalOpen { get; private set; }

        private InputActionMap _playerMap;

        private void Awake()
        {
            _playerMap = _actionsAsset.FindActionMap("Player", throwIfNotFound: true);
            Move = _playerMap.FindAction("Move", throwIfNotFound: true);
            Look = _playerMap.FindAction("Look", throwIfNotFound: true);
            Sprint = _playerMap.FindAction("Sprint", throwIfNotFound: true);
            UseTool = _playerMap.FindAction("UseTool", throwIfNotFound: true);
            Interact = _playerMap.FindAction("Interact", throwIfNotFound: true);
            HeightAdjust = _playerMap.FindAction("HeightAdjust", throwIfNotFound: true);
            ToolWheel = _playerMap.FindAction("ToolWheel", throwIfNotFound: true);
            EndDay = _playerMap.FindAction("EndDay", throwIfNotFound: true);
            TimeScale = _playerMap.FindAction("TimeScale", throwIfNotFound: true);
            Respawn = _playerMap.FindAction("Respawn", throwIfNotFound: true);
            Tablet = _playerMap.FindAction("Tablet", throwIfNotFound: true);
            ToolSlots = new[]
            {
                _playerMap.FindAction("ToolSlot1", throwIfNotFound: true),
                _playerMap.FindAction("ToolSlot2", throwIfNotFound: true),
                _playerMap.FindAction("ToolSlot3", throwIfNotFound: true),
                _playerMap.FindAction("ToolSlot4", throwIfNotFound: true),
                _playerMap.FindAction("ToolSlot5", throwIfNotFound: true)
            };
        }

        private void OnEnable()
        {
            if (!ModalOpen)
            {
                _playerMap.Enable();
            }
            if (_uiModalChannel != null)
            {
                _uiModalChannel.Subscribe(OnUiModalChanged);
            }
        }

        private void OnDisable()
        {
            if (_uiModalChannel != null)
            {
                _uiModalChannel.Unsubscribe(OnUiModalChanged);
            }
            _playerMap.Disable();
        }

        private void OnUiModalChanged(bool open)
        {
            ModalOpen = open;
            if (open)
            {
                _playerMap.Disable();
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                _playerMap.Enable();
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }
}
