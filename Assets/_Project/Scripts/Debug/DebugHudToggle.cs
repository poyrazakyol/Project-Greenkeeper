using UnityEngine;
using UnityEngine.InputSystem;

namespace Greenkeeper.Debugging
{
    /// <summary>
    /// [F6] toggles every debug view at once (DebugHudVisibility, M.5b).
    /// F3 stays reserved for the TDD §11 cheat console.
    /// </summary>
    public sealed class DebugHudToggle : MonoBehaviour
    {
        [Tooltip("Start with all debug views hidden (e.g. for recording).")]
        [SerializeField] private bool _startHidden;

        public bool Hidden => DebugHudVisibility.Hidden;

        private void Awake()
        {
            DebugHudVisibility.Hidden = _startHidden;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f6Key.wasPressedThisFrame)
            {
                Toggle();
            }
        }

        public void Toggle()
        {
            DebugHudVisibility.Hidden = !DebugHudVisibility.Hidden;
        }

        public void SetHidden(bool hidden)
        {
            DebugHudVisibility.Hidden = hidden;
        }
    }
}
