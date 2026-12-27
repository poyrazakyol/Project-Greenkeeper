using UnityEngine;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Bar of slanted segments (M.10c settings), one per step. Colours come
    /// from USS: --bar-on, --bar-off; --bar-slant is the lean in pixels.
    /// </summary>
    public sealed class StepBar : VisualElement
    {
        private static readonly CustomStyleProperty<Color> OnProperty = new CustomStyleProperty<Color>("--bar-on");
        private static readonly CustomStyleProperty<Color> OffProperty = new CustomStyleProperty<Color>("--bar-off");
        private static readonly CustomStyleProperty<float> SlantProperty = new CustomStyleProperty<float>("--bar-slant");
        private const float Gap = 3f;

        private Color _on = Color.white;
        private Color _off = Color.gray;
        private float _slant = 6f;
        private int _segments = 1;
        private int _filled;

        public StepBar()
        {
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(OnCustomStyle);
        }

        public void Set(int filled, int segments)
        {
            _filled = filled;
            _segments = Mathf.Max(1, segments);
            MarkDirtyRepaint();
        }

        /// <summary>Nearest number of filled segments for a pointer at this local x.</summary>
        public int FilledAt(float x) =>
            Mathf.Clamp(Mathf.RoundToInt(x / Mathf.Max(1f, layout.width) * _segments), 0, _segments);

        private void OnCustomStyle(CustomStyleResolvedEvent evt)
        {
            if (evt.customStyle.TryGetValue(OnProperty, out Color on))
            {
                _on = on;
            }
            if (evt.customStyle.TryGetValue(OffProperty, out Color off))
            {
                _off = off;
            }
            if (evt.customStyle.TryGetValue(SlantProperty, out float slant))
            {
                _slant = slant;
            }
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext mgc)
        {
            float h = layout.height;
            float step = (layout.width - _slant) / _segments;
            if (h <= 0f || step <= 0f)
            {
                return;
            }
            Painter2D p = mgc.painter2D;
            for (int i = 0; i < _segments; i++)
            {
                float left = i * step;
                float right = left + Mathf.Max(1f, step - Gap);
                p.fillColor = i < _filled ? _on : _off;
                p.BeginPath();
                p.MoveTo(new Vector2(left + _slant, 0f));
                p.LineTo(new Vector2(right + _slant, 0f));
                p.LineTo(new Vector2(right, h));
                p.LineTo(new Vector2(left, h));
                p.ClosePath();
                p.Fill();
            }
        }
    }
}
