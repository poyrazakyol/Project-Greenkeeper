using UnityEngine;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// M.9-UI: the ⏎ key hint next to button labels, drawn with Painter2D in
    /// the inherited text colour so it does not depend on the font having
    /// U+23CE.
    /// </summary>
    [UxmlElement]
    public partial class EnterGlyph : VisualElement
    {
        public EnterGlyph()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("enter-glyph");
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext mgc)
        {
            float w = layout.width;
            float h = layout.height;
            if (w <= 0f || h <= 0f)
            {
                return;
            }
            Painter2D p = mgc.painter2D;
            p.strokeColor = resolvedStyle.color;
            p.lineWidth = Mathf.Max(2f, h * 0.14f);
            p.lineJoin = LineJoin.Miter;
            p.lineCap = LineCap.Butt;
            float lw = p.lineWidth;
            float right = w - lw * 0.5f;
            float baseY = h * 0.72f;
            float head = h * 0.26f;
            p.BeginPath();
            p.MoveTo(new Vector2(right, lw * 0.5f));
            p.LineTo(new Vector2(right, baseY));
            p.LineTo(new Vector2(lw, baseY));
            p.Stroke();
            p.BeginPath();
            p.MoveTo(new Vector2(lw + head, baseY - head));
            p.LineTo(new Vector2(lw, baseY));
            p.LineTo(new Vector2(lw + head, baseY + head));
            p.Stroke();
        }
    }
}
