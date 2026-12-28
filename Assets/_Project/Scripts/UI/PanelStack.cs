using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    public enum PanelKey
    {
        Escape,
        Enter,
        Shop,
        Interact,
        PageUp,
        PageDown
    }

    /// <summary>What one open panel does with the menu keys (M.10b).</summary>
    public sealed class PanelEntry
    {
        public readonly string Name;
        /// <summary>Focus stays inside this element while the panel is on top.</summary>
        public VisualElement Root;
        /// <summary>Element focused when the panel opens (its main button).</summary>
        public Func<VisualElement> DefaultFocus;
        /// <summary>Enter while no button is focused.</summary>
        public Action Primary;
        /// <summary>Esc. Null: the panel cannot be closed with Esc (contract offer).</summary>
        public Action Cancel;
        /// <summary>B. Null: ignored.</summary>
        public Action Shop;
        /// <summary>E. Null: ignored.</summary>
        public Action Interact;
        /// <summary>PgUp (-1) / PgDn (+1). Null: scrolls the panel's list, if it has one.</summary>
        public Action<int> Page;
        /// <summary>Stops of the Tab ring. Null: every button and field of the panel.</summary>
        public Func<List<VisualElement>> TabStops;
        /// <summary>Entrance still running; the focus waits for its end.</summary>
        public Func<bool> IsAnimating;
        /// <summary>Jumps to the end of the entrance (first Enter).</summary>
        public Action FinishAnimation;
        /// <summary>Report card, season card, morning note: the first Esc also only finishes the entrance.</summary>
        public bool EscapeFinishesAnimation;
        /// <summary>Menu bars: the button under the pointer becomes the selected one.</summary>
        public bool HoverSelects;

        internal int OpenedFrame;
        internal VisualElement LastFocused;

        public PanelEntry(string name)
        {
            Name = name;
        }

        public bool Animating => IsAnimating != null && IsAnimating();
    }

    /// <summary>
    /// Open panels in opening order (M.10b). Exactly one panel, the top one,
    /// answers a key press, and never in the frame it opened: the press that
    /// closed one panel cannot also close the next or open the pause menu.
    /// Pure apart from the callbacks; EditMode tested.
    /// </summary>
    public sealed class PanelStack
    {
        private readonly List<PanelEntry> _open = new List<PanelEntry>();

        public PanelEntry Top => _open.Count > 0 ? _open[_open.Count - 1] : null;
        public int Count => _open.Count;

        public void Push(PanelEntry entry, int frame)
        {
            _open.Remove(entry);
            entry.OpenedFrame = frame;
            entry.LastFocused = null;
            _open.Add(entry);
        }

        public void Remove(PanelEntry entry)
        {
            _open.Remove(entry);
        }

        /// <summary>
        /// Gives the key to the top panel. False only when no panel is open,
        /// so the caller may use the key for the game (pause menu, shop).
        /// </summary>
        public bool Handle(PanelKey key, int frame)
        {
            PanelEntry top = Top;
            if (top == null)
            {
                return false;
            }
            if (top.OpenedFrame == frame)
            {
                return true;
            }
            bool finishes = key == PanelKey.Enter || key == PanelKey.Interact ||
                (key == PanelKey.Escape && top.EscapeFinishesAnimation);
            if (finishes && top.Animating)
            {
                top.FinishAnimation?.Invoke();
                return true;
            }
            switch (key)
            {
                case PanelKey.Escape: top.Cancel?.Invoke(); break;
                case PanelKey.Enter: top.Primary?.Invoke(); break;
                case PanelKey.Shop: top.Shop?.Invoke(); break;
                case PanelKey.PageUp: top.Page?.Invoke(-1); break;
                case PanelKey.PageDown: top.Page?.Invoke(1); break;
                default: top.Interact?.Invoke(); break;
            }
            return true;
        }
    }
}
