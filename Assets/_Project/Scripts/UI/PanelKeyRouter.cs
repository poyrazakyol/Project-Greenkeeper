using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// The only reader of the menu keys (M.10b): Esc closes the top panel or
    /// opens the pause menu, B opens and closes the shop, Enter presses the
    /// main button, E dismisses the morning note, PgUp / PgDn change the
    /// settings tab. At most one key acts per
    /// frame. Arrows and Tab move the focus inside the top panel; the focus
    /// never reaches a panel underneath. Enter on a focused button is left to
    /// UI Toolkit (Submit), so a button is never pressed twice.
    /// </summary>
    public sealed class PanelKeyRouter : MonoBehaviour
    {
        [Tooltip("Opened by Esc when no panel is open. Empty in the main menu.")]
        [SerializeField] private PauseMenuScreen _pauseMenu;
        [Tooltip("Opened by B when no panel is open. Empty in the main menu.")]
        [SerializeField] private ShopScreen _shop;

        private readonly PanelStack _stack = new PanelStack();
        private PanelEntry _focusedEntry;

        /// <summary>Name of the panel that owns the keys, or empty (verification drivers).</summary>
        public string TopName => _stack.Top != null ? _stack.Top.Name : "";
        /// <summary>Focused element of the top panel (verification drivers).</summary>
        public string FocusName => Focused(_stack.Top) is VisualElement v ? v.name : "";

        public void Open(PanelEntry entry)
        {
            Remember(_stack.Top);
            _stack.Push(entry, Time.frameCount);
            if (entry.Root != null)
            {
                entry.Root.UnregisterCallback<NavigationMoveEvent>(OnNavigate, TrickleDown.TrickleDown);
                entry.Root.RegisterCallback<NavigationMoveEvent>(OnNavigate, TrickleDown.TrickleDown);
            }
            if (entry.HoverSelects && entry.Root != null)
            {
                entry.Root.UnregisterCallback<PointerOverEvent>(OnPointerOver);
                entry.Root.RegisterCallback<PointerOverEvent>(OnPointerOver);
            }
        }

        public void Close(PanelEntry entry)
        {
            _stack.Remove(entry);
        }

        /// <summary>
        /// Tab / Shift+Tab run in a ring inside the panel. UI Toolkit's own ring
        /// spans the whole document and would leave a dialog after its last button.
        /// </summary>
        private void OnNavigate(NavigationMoveEvent evt)
        {
            bool next = evt.direction == NavigationMoveEvent.Direction.Next;
            VisualElement focused = Focused(_stack.Top);
            if (focused == null || (!next && evt.direction != NavigationMoveEvent.Direction.Previous))
            {
                return;
            }
            evt.StopImmediatePropagation();
            _stack.Top.Root.panel.focusController.IgnoreEvent(evt);
            List<VisualElement> stops = _stack.Top.TabStops?.Invoke() ?? FocusStops(_stack.Top.Root);
            // A slider hands the focus to its inner part: look for the stop around it.
            int index = stops.FindIndex(stop => stop == focused || stop.Contains(focused));
            if (stops.Count > 0)
            {
                stops[(index + (next ? 1 : -1) + stops.Count) % stops.Count].Focus();
            }
        }

        /// <summary>Buttons and fields of a panel in document order.</summary>
        public static List<VisualElement> FocusStops(VisualElement root) =>
            root.Query<VisualElement>().Where(e => e.canGrabFocus && e.tabIndex >= 0 &&
                !(e is ScrollView) && e.GetFirstAncestorOfType<Scroller>() == null &&
                e.GetFirstAncestorOfType<Slider>() == null).ToList();

        private static void OnPointerOver(PointerOverEvent evt)
        {
            for (var e = evt.target as VisualElement; e != null; e = e.hierarchy.parent)
            {
                if (e is Button button)
                {
                    if (button.enabledInHierarchy)
                    {
                        button.Focus();
                    }
                    return;
                }
            }
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                if (!_stack.Handle(PanelKey.Escape, Time.frameCount) && _pauseMenu != null)
                {
                    _pauseMenu.TryOpen();
                }
            }
            else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            {
                if (!(Focused(_stack.Top) is Button))
                {
                    _stack.Handle(PanelKey.Enter, Time.frameCount);
                }
            }
            else if (keyboard.bKey.wasPressedThisFrame)
            {
                if (!_stack.Handle(PanelKey.Shop, Time.frameCount) && _shop != null)
                {
                    _shop.TryOpen();
                }
            }
            else if (keyboard.eKey.wasPressedThisFrame)
            {
                _stack.Handle(PanelKey.Interact, Time.frameCount);
            }
            else if (keyboard.pageUpKey.wasPressedThisFrame)
            {
                _stack.Handle(PanelKey.PageUp, Time.frameCount);
            }
            else if (keyboard.pageDownKey.wasPressedThisFrame)
            {
                _stack.Handle(PanelKey.PageDown, Time.frameCount);
            }
        }

        private void LateUpdate()
        {
            PanelEntry top = _stack.Top;
            if (top == null)
            {
                _focusedEntry = null;
                return;
            }
            if (top.Root == null || top.Root.panel == null || top.Animating)
            {
                return;
            }
            // On open, after a click on empty space, or when the focused button
            // was disabled or removed: back to the last or the main button. It
            // is retried until the panel accepts it (layout may be a frame late).
            VisualElement focused = Focused(top);
            if (focused == null)
            {
                VisualElement target = CanFocus(top.LastFocused) ? top.LastFocused : top.DefaultFocus?.Invoke();
                if (CanFocus(target))
                {
                    target.Focus();
                }
                else
                {
                    (top.Root.panel.focusController.focusedElement as VisualElement)?.Blur();
                }
            }
            else
            {
                if (_focusedEntry == top && focused != top.LastFocused)
                {
                    focused.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(focused);
                }
                top.LastFocused = focused;
            }
            _focusedEntry = top;
        }

        private void Remember(PanelEntry entry)
        {
            VisualElement focused = Focused(entry);
            if (focused != null)
            {
                entry.LastFocused = focused;
            }
        }

        /// <summary>canGrabFocus does not notice a hidden parent (the closed dialog inside the settings).</summary>
        private static bool CanFocus(VisualElement element)
        {
            if (element == null || element.panel == null || !element.canGrabFocus)
            {
                return false;
            }
            for (VisualElement e = element; e != null; e = e.hierarchy.parent)
            {
                if (e.resolvedStyle.display == DisplayStyle.None)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>The focused element if it lies inside the entry's panel, else null.</summary>
        private static VisualElement Focused(PanelEntry entry)
        {
            if (entry == null || entry.Root == null || entry.Root.panel == null)
            {
                return null;
            }
            var focused = entry.Root.panel.focusController.focusedElement as VisualElement;
            return focused != null && entry.Root.Contains(focused) ? focused : null;
        }
    }
}
