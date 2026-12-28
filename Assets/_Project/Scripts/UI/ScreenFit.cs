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
            float current = 0f;
            void Apply(GeometryChangedEvent _)
            {
                float scale = ScaleFor(content.layout.height, screen.layout.height - reserved);
                if (Settled(current * 1000f, scale * 1000f))
                {
                    return;
                }
                current = scale;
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
            var set = new Vector3(float.NaN, float.NaN, float.NaN);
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
                float lowerEdge = document.layout.center.y + document.layout.height * scale * 0.5f;
                var wanted = new Vector3(2f * shift, right, Mathf.Max(Edge, screen.layout.height - lowerEdge));
                if (Settled(set.x, wanted.x) && Settled(set.y, wanted.y) && Settled(set.z, wanted.z))
                {
                    return;
                }
                set = wanted;
                screen.style.paddingRight = wanted.x; // centred: half of it moves
                buttons.style.right = wanted.y;
                buttons.style.bottom = wanted.z;
            }
            document.RegisterCallback<GeometryChangedEvent>(Apply);
            screen.RegisterCallback<GeometryChangedEvent>(Apply);
            buttons.RegisterCallback<GeometryChangedEvent>(Apply);
        }

        /// <summary>
        /// Moving a document by a fraction rounds its size to the next pixel,
        /// which asks for a new move, and so on without end. A step this small
        /// is not worth a new layout.
        /// </summary>
        public static bool Settled(float set, float wanted) => Mathf.Abs(set - wanted) < 1.5f; // false for NaN (never set)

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
