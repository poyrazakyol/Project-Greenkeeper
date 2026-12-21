using UnityEngine;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// M.9-UI: correction-pen loop drawn around a failing grade (F) on paper
    /// — the third level of the ART_DIRECTION §7 status scale, which the red
    /// ink alone would merge with C/D. Slightly over one turn, tilted, in
    /// the element's text colour (USS .ink-circle → --gk-ink-red).
    /// </summary>
    [UxmlElement]
    public partial class InkCircle : VisualElement
    {
        public const string ClassName = "ink-circle";
        public const string BoxClassName = "ink-circle-box";

        /// <summary>
        /// Wraps <paramref name="label"/> in a tight box with the loop as its
        /// sibling: a Label must stay a layout leaf (with a child its text is
        /// no longer measured and it collapses).
        /// </summary>
        public static VisualElement Around(Label label)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.AddToClassList(BoxClassName);
            box.Add(label);
            box.Add(new InkCircle());
            return box;
        }

        public InkCircle()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList(ClassName);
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
            var centre = new Vector2(w * 0.5f, h * 0.52f);
            float rx = w * 0.5f - 2f;
            float ry = h * 0.5f - 2f;
            Painter2D p = mgc.painter2D;
            p.strokeColor = resolvedStyle.color;
            p.lineWidth = 2.5f;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            const int steps = 48;
            const float turns = 1.12f;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float a = (-110f + t * 360f * turns) * Mathf.Deg2Rad;
                // The pen drifts outwards a little: the loop does not close on itself.
                float grow = 1f + t * 0.08f;
                var pt = centre + new Vector2(Mathf.Cos(a) * rx * grow, Mathf.Sin(a) * ry * grow);
                if (i == 0)
                {
                    p.MoveTo(pt);
                }
                else
                {
                    p.LineTo(pt);
                }
            }
            p.Stroke();
        }
    }
}
