using UnityEngine;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// M.9-UI: flat block with a slanted edge (HUD day block, menu panel,
    /// menu-bar marker). USS has no clip-path, so the shape is a Painter2D
    /// fill (anti-aliased, no sprite). Colour and slant come from USS:
    /// --slant-fill (colour), --slant-px (horizontal run of the slant).
    /// The right edge leans "/" (top further right); Left mirrors it; Both is a "/" parallelogram.
    /// Children render on top as usual.
    /// </summary>
    [UxmlElement]
    public partial class SlantBlock : VisualElement
    {
        public enum SlantSide
        {
            Right,
            Left,
            Both,
        }

        private static readonly CustomStyleProperty<Color> FillProperty = new CustomStyleProperty<Color>("--slant-fill");
        private static readonly CustomStyleProperty<float> SlantProperty = new CustomStyleProperty<float>("--slant-px");

        private Color _fill = new Color(0.078f, 0.157f, 0.11f);
        private float _slant = 24f;

        [UxmlAttribute]
        public SlantSide Side { get; set; } = SlantSide.Right;

        public SlantBlock()
        {
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(OnCustomStyle);
        }

        private void OnCustomStyle(CustomStyleResolvedEvent evt)
        {
            if (evt.customStyle.TryGetValue(FillProperty, out Color fill))
            {
                _fill = fill;
            }
            if (evt.customStyle.TryGetValue(SlantProperty, out float slant))
            {
                _slant = slant;
            }
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext mgc)
        {
            float w = layout.width;
            float h = layout.height;
            if (w <= 0f || h <= 0f || _fill.a <= 0f)
            {
                return;
            }
            float s = Mathf.Clamp(_slant, 0f, w * 0.5f);
            // Both = "/" parallelogram (menu-bar marker): top shifted right on both sides.
            float topLeft = Side == SlantSide.Both ? s : 0f;
            float bottomLeft = Side == SlantSide.Left ? s : 0f;
            float topRight = w;
            float bottomRight = Side == SlantSide.Left ? w : w - s;

            Painter2D p = mgc.painter2D;
            p.fillColor = _fill;
            p.BeginPath();
            p.MoveTo(new Vector2(topLeft, 0f));
            p.LineTo(new Vector2(topRight, 0f));
            p.LineTo(new Vector2(bottomRight, h));
            p.LineTo(new Vector2(bottomLeft, h));
            p.ClosePath();
            p.Fill();
        }
    }
}
