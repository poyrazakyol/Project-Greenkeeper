using UnityEngine;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>◄ or ► drawn with the text colour (M.10c settings); the fonts have no such glyph.</summary>
    public sealed class ArrowGlyph : VisualElement
    {
        private readonly bool _right;

        public ArrowGlyph(bool right)
        {
            _right = right;
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            if (r.width <= 0f || r.height <= 0f)
            {
                return;
            }
            float tip = _right ? r.xMax : r.xMin;
            float back = _right ? r.xMin : r.xMax;
            Painter2D p = mgc.painter2D;
            p.fillColor = resolvedStyle.color;
            p.BeginPath();
            p.MoveTo(new Vector2(back, r.yMin));
            p.LineTo(new Vector2(tip, r.center.y));
            p.LineTo(new Vector2(back, r.yMax));
            p.ClosePath();
            p.Fill();
        }
    }
}
