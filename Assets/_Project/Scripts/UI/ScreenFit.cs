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
        /// Puts the buttons beside a centred document, level with its lower
        /// edge (M.10d). The document moves left when there is no room for them.
        /// </summary>
        public static void PlaceBeside(VisualElement document, VisualElement screen, VisualElement buttons)
        {
            void Apply(GeometryChangedEvent _)
            {
                float scale = document.resolvedStyle.scale.value.x;
                float width = document.layout.width * scale;
                float buttonWidth = buttons.layout.width;
                if (!(width > 0f && buttonWidth > 0f && screen.layout.width > 0f))
                {
                    return; // not laid out yet
                }
                (float shift, float right) = Beside(width, buttonWidth, screen.layout.width);
                screen.style.paddingRight = 2f * shift; // centred: half of it moves
                buttons.style.right = right;
                float lowerEdge = document.layout.center.y + document.layout.height * scale * 0.5f;
                buttons.style.bottom = Mathf.Max(Edge, screen.layout.height - lowerEdge);
            }
            document.RegisterCallback<GeometryChangedEvent>(Apply);
            screen.RegisterCallback<GeometryChangedEvent>(Apply);
            buttons.RegisterCallback<GeometryChangedEvent>(Apply);
        }

        private const float ButtonGap = 28f;
        private const float Edge = 32f;

        /// <summary>How far the document moves left, and the buttons' distance from the right edge.</summary>
        public static (float shift, float right) Beside(float width, float buttonWidth, float screenWidth)
        {
            float room = (screenWidth - width) * 0.5f;
            float shift = Mathf.Clamp(ButtonGap + buttonWidth + Edge - room, 0f, Mathf.Max(0f, room - Edge));
            return (shift, Mathf.Max(Edge, room + shift - ButtonGap - buttonWidth));
        }

        public static float ScaleFor(float height, float available) =>
            height > available && available > 0f ? available / height : 1f; // false for NaN (not laid out yet)
    }
}
