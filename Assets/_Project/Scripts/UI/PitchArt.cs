using UnityEngine;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// M.9-UI: main menu backdrop — a tilted, close-up view of a mown pitch
    /// (Docs/ui-ref/ana-menu.png): mowing stripes across the whole element,
    /// touchline, halfway line, centre circle and one penalty area. Pitch
    /// metres → pixels with a fixed tilt; the centre spot sits at
    /// (--pitch-cx, --pitch-cy) of the element (0..1), --pitch-scale px per
    /// metre. Colours: --pitch-light, --pitch-dark, --pitch-line.
    /// </summary>
    [UxmlElement]
    public partial class PitchArt : VisualElement
    {
        private static readonly CustomStyleProperty<Color> LightProperty = new CustomStyleProperty<Color>("--pitch-light");
        private static readonly CustomStyleProperty<Color> DarkProperty = new CustomStyleProperty<Color>("--pitch-dark");
        private static readonly CustomStyleProperty<Color> LineProperty = new CustomStyleProperty<Color>("--pitch-line");
        private static readonly CustomStyleProperty<float> CxProperty = new CustomStyleProperty<float>("--pitch-cx");
        private static readonly CustomStyleProperty<float> CyProperty = new CustomStyleProperty<float>("--pitch-cy");
        private static readonly CustomStyleProperty<float> ScaleProperty = new CustomStyleProperty<float>("--pitch-scale");

        private const float Length = 105f;
        private const float Width = 68f;
        private const float TiltDeg = -14f;
        private const float StripeM = Length / 9f;

        private Color _light = new Color32(94, 156, 80, 255);
        private Color _dark = new Color32(80, 138, 69, 255);
        private Color _line = new Color32(242, 238, 227, 255);
        private float _cx = 0.78f;
        private float _cy = 0.52f;
        private float _scale = 15f;

        public PitchArt()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(OnCustomStyle);
        }

        private void OnCustomStyle(CustomStyleResolvedEvent evt)
        {
            ICustomStyle s = evt.customStyle;
            if (s.TryGetValue(LightProperty, out Color c)) _light = c;
            if (s.TryGetValue(DarkProperty, out c)) _dark = c;
            if (s.TryGetValue(LineProperty, out c)) _line = c;
            if (s.TryGetValue(CxProperty, out float f)) _cx = f;
            if (s.TryGetValue(CyProperty, out f)) _cy = f;
            if (s.TryGetValue(ScaleProperty, out f)) _scale = f;
            MarkDirtyRepaint();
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
            var origin = new Vector2(w * _cx, h * _cy);
            float rad = TiltDeg * Mathf.Deg2Rad;
            var axisX = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * _scale;
            var axisY = new Vector2(-Mathf.Sin(rad), Mathf.Cos(rad)) * _scale;
            Vector2 ToPx(float x, float y) => origin + axisX * (x - Length * 0.5f) + axisY * (y - Width * 0.5f);

            // Stripes: bands across the length, far beyond the pitch so they fill the element.
            float reach = (w + h) / _scale;
            int first = Mathf.FloorToInt((Length * 0.5f - reach) / StripeM);
            int last = Mathf.CeilToInt((Length * 0.5f + reach) / StripeM);
            for (int i = first; i <= last; i++)
            {
                float x0 = i * StripeM;
                float x1 = x0 + StripeM;
                p.fillColor = (i & 1) == 0 ? _light : _dark;
                p.BeginPath();
                p.MoveTo(ToPx(x0, Width * 0.5f - reach));
                p.LineTo(ToPx(x1, Width * 0.5f - reach));
                p.LineTo(ToPx(x1, Width * 0.5f + reach));
                p.LineTo(ToPx(x0, Width * 0.5f + reach));
                p.ClosePath();
                p.Fill();
            }

            p.strokeColor = _line;
            p.lineWidth = Mathf.Max(3f, _scale * 0.34f);
            p.lineJoin = LineJoin.Miter;
            Rect(p, ToPx, 0f, 0f, Length, Width);
            Line(p, ToPx(Length * 0.5f, 0f), ToPx(Length * 0.5f, Width));
            p.BeginPath();
            p.Arc(ToPx(Length * 0.5f, Width * 0.5f), 9.15f * _scale, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Stroke();
            // Left penalty area and goal area.
            Rect(p, ToPx, 0f, (Width - 40.32f) * 0.5f, 16.5f, 40.32f);
            Rect(p, ToPx, 0f, (Width - 18.32f) * 0.5f, 5.5f, 18.32f);
        }

        private static void Line(Painter2D p, Vector2 a, Vector2 b)
        {
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        private static void Rect(Painter2D p, System.Func<float, float, Vector2> toPx, float x, float y, float w, float h)
        {
            p.BeginPath();
            p.MoveTo(toPx(x, y));
            p.LineTo(toPx(x + w, y));
            p.LineTo(toPx(x + w, y + h));
            p.LineTo(toPx(x, y + h));
            p.ClosePath();
            p.Stroke();
        }
    }
}
