using Greenkeeper.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Greenkeeper.Debugging
{
    /// <summary>
    /// M.10a debug view [F7]: current look and stadium tier set. While open,
    /// Home switches the tier set and PageUp/PageDown the look profile.
    /// </summary>
    public sealed class LookDebugPanel : MonoBehaviour
    {
        [SerializeField] private LookController _look;
        [SerializeField] private StadiumEnvironment _environment;

        private bool _visible;

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }
            if (keyboard.f7Key.wasPressedThisFrame)
            {
                _visible = !_visible;
            }
            if (!_visible)
            {
                return;
            }
            if (keyboard.homeKey.wasPressedThisFrame)
            {
                _environment.SetTier(_environment.CurrentTier == 1 ? 2 : 1);
            }
            int step = (keyboard.pageDownKey.wasPressedThisFrame ? 1 : 0) - (keyboard.pageUpKey.wasPressedThisFrame ? 1 : 0);
            if (step != 0 && _look.ProfileCount > 0)
            {
                _look.Apply((_look.ProfileIndex + step + _look.ProfileCount) % _look.ProfileCount, _look.Time01);
            }
        }

        private void OnGUI()
        {
            if (!_visible || DebugHudVisibility.Hidden)
            {
                return;
            }
            string profile = _look.Profile != null ? _look.Profile.displayName : "-";
            GUI.Box(new Rect(8f, 40f, 420f, 62f), GUIContent.none);
            GUI.Label(new Rect(14f, 44f, 410f, 20f), $"Görünüm [F7]: {profile}  [PgUp/PgDn]");
            GUI.Label(new Rect(14f, 64f, 410f, 20f), $"Çevre seti: K{_environment.CurrentTier}  [Home]");
        }
    }
}
