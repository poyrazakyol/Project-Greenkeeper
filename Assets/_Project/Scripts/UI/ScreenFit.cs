using UnityEngine;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Shrinks a panel in proportion when it is taller than its screen
    /// (M.10c): with the largest interface size a 1080p screen is only 864
    /// units high and a report card would lose its buttons. Panels that fit
    /// stay at their own size.
    /// </summary>
    public static class ScreenFit
    {
        /// <summary>Screens narrower than this (large interface size) use their "--narrow" layout.</summary>
        public const float NarrowBelow = 1700f;

        /// <param name="content">The panel; laid out at its natural height.</param>
        /// <param name="screen">The full-screen parent.</param>
        /// <param name="reserved">Height that must stay free above and below together.</param>
        public static void Keep(VisualElement content, VisualElement screen, float reserved)
        {
            void Apply(GeometryChangedEvent _)
            {
                float scale = ScaleFor(content.layout.height, screen.layout.height - reserved);
                content.style.scale = new Scale(new Vector3(scale, scale, 1f));
            }
            content.RegisterCallback<GeometryChangedEvent>(Apply);
            screen.RegisterCallback<GeometryChangedEvent>(Apply);
        }

        /// <summary>
        /// Moves a centred document left when the buttons beside it would lie
        /// on it. Up to <see cref="DesignOverlap"/> they may, as designed.
        /// </summary>
        public static void KeepClear(VisualElement document, VisualElement screen, VisualElement buttons)
        {
            void Apply(GeometryChangedEvent _)
            {
                float width = document.layout.width * document.resolvedStyle.scale.value.x;
                screen.style.paddingRight = 2f * ShiftFor(width, screen.layout.width, buttons.layout.xMin); // centred: half of it moves
            }
            document.RegisterCallback<GeometryChangedEvent>(Apply);
            screen.RegisterCallback<GeometryChangedEvent>(Apply);
            buttons.RegisterCallback<GeometryChangedEvent>(Apply);
        }

        private const float DesignOverlap = 40f;

        public static float ShiftFor(float width, float screenWidth, float buttonsLeft)
        {
            float overlap = (screenWidth + width) * 0.5f - buttonsLeft;
            float room = (screenWidth - width) * 0.5f;
            return overlap > DesignOverlap ? Mathf.Min(overlap, room) : 0f; // false for NaN
        }

        public static float ScaleFor(float height, float available) =>
            height > available && available > 0f ? available / height : 1f; // false for NaN (not laid out yet)
    }
}
