using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Key names shown on screen (M.10c), read from the bindings: the HUD, the
    /// pause menu and the controls list can never name a different key than
    /// the one that works. Letters follow the keyboard layout; other keys have
    /// fixed Turkish names, because Windows' own ones vary by driver.
    /// </summary>
    public static class KeyNames
    {
        // Read by PanelKeyRouter, not by the action map.
        public const string Back = "ESC";
        public const string Confirm = "ENTER";
        public const string Shop = "B";

        private static readonly Dictionary<string, string> Named = new Dictionary<string, string>
        {
            ["tab"] = "TAB", ["space"] = "BOŞLUK", ["escape"] = Back, ["enter"] = Confirm, ["backspace"] = "GERİ SİL",
            ["leftShift"] = "SOL SHIFT", ["rightShift"] = "SAĞ SHIFT", ["leftCtrl"] = "SOL CTRL", ["rightCtrl"] = "SAĞ CTRL",
            ["leftAlt"] = "SOL ALT", ["rightAlt"] = "SAĞ ALT", ["capsLock"] = "CAPS LOCK",
            ["upArrow"] = "YUKARI OK", ["downArrow"] = "AŞAĞI OK", ["leftArrow"] = "SOL OK", ["rightArrow"] = "SAĞ OK"
        };

        private static readonly Dictionary<string, string> Mouse = new Dictionary<string, string>
        {
            ["delta"] = "FARE", ["position"] = "FARE", ["leftButton"] = "SOL TIK", ["rightButton"] = "SAĞ TIK",
            ["middleButton"] = "ORTA TIK", ["scroll"] = "TEKER"
        };

        /// <summary>Keyboard / mouse name of an action; empty when it has none. A four-way binding reads "W A S D".</summary>
        public static string Of(InputAction action)
        {
            if (action == null)
            {
                return "";
            }
            var parts = new Dictionary<string, string>();
            foreach (InputBinding binding in action.bindings)
            {
                if (binding.isComposite)
                {
                    continue;
                }
                string name = OfPath(binding.effectivePath);
                if (name.Length == 0)
                {
                    continue;
                }
                if (!binding.isPartOfComposite)
                {
                    return name;
                }
                parts[binding.name] = name;
            }
            var ordered = new List<string>();
            foreach (string part in new[] { "up", "left", "down", "right" })
            {
                if (parts.TryGetValue(part, out string name))
                {
                    ordered.Add(name);
                }
            }
            return string.Join(" ", ordered);
        }

        public static string Of(InputActionAsset actions, string action) =>
            actions != null ? Of(actions.FindActionMap("Player", true).FindAction(action, true)) : "";

        /// <summary>"&lt;Keyboard&gt;/k" → "K"; "" for gamepad and unknown devices.</summary>
        public static string OfPath(string path)
        {
            const string keyboard = "<Keyboard>/";
            const string mouse = "<Mouse>/";
            if (string.IsNullOrEmpty(path))
            {
                return "";
            }
            if (path.StartsWith(mouse))
            {
                string control = path.Substring(mouse.Length).Split('/')[0];
                return Mouse.TryGetValue(control, out string button) ? button : "";
            }
            if (!path.StartsWith(keyboard))
            {
                return "";
            }
            string key = path.Substring(keyboard.Length);
            if (Named.TryGetValue(key, out string named))
            {
                return named;
            }
            string onLayout = InputSystem.FindControl(path)?.displayName;
            string shown = onLayout != null && onLayout.Length == 1 ? onLayout : key;
            return shown.ToUpperInvariant();
        }
    }
}
