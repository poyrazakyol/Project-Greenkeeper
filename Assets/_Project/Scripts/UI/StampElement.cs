using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// M.9-UI: round rubber stamp — the report card's verdict. Painter2D
    /// draws a thick outer ring and a thin inner ring in the element's text
    /// colour (USS .stamp → --gk-stamp); the top and bottom texts run along
    /// arcs as one rotated Label per character (UI Toolkit has no curved
    /// text, so the letters keep the real font). UXML children (the big
    /// grade letter) sit in the centre.
    /// </summary>
    [UxmlElement]
    public partial class StampElement : VisualElement
    {
        private const string CharClass = "stamp-char";

        private readonly List<Label> _top = new List<Label>();
        private readonly List<Label> _bottom = new List<Label>();
        private string _topText = "";
        private string _bottomText = "";

        [UxmlAttribute]
        public string TopText
        {
            get => _topText;
            set
            {
                _topText = value ?? "";
                Rebuild(_top, _topText);
            }
        }

        [UxmlAttribute]
        public string BottomText
        {
            get => _bottomText;
            set
            {
                _bottomText = value ?? "";
                Rebuild(_bottom, _bottomText);
            }
        }

        public StampElement()
        {
            generateVisualContent += Draw;
            RegisterCallback<GeometryChangedEvent>(_ => Layout());
        }

        private void Rebuild(List<Label> labels, string text)
        {
            foreach (Label l in labels)
            {
                l.RemoveFromHierarchy();
            }
            labels.Clear();
            foreach (char c in text)
            {
                var label = new Label(c.ToString()) { pickingMode = PickingMode.Ignore };
                label.AddToClassList(CharClass);
                labels.Add(label);
                Add(label);
            }
            Layout();
        }

        private float Radius => Mathf.Min(layout.width, layout.height) * 0.5f;

        private void Layout()
        {
            float r = Radius;
            if (float.IsNaN(r) || r <= 0f)
            {
                return;
            }
            float fontSize = r * 0.17f;
            float textRadius = r * 0.73f;
            Place(_top, textRadius, fontSize, top: true);
            Place(_bottom, textRadius, fontSize, top: false);
        }

        private void Place(List<Label> labels, float radius, float fontSize, bool top)
        {
            int n = labels.Count;
            if (n == 0)
            {
                return;
            }
            var centre = new Vector2(layout.width * 0.5f, layout.height * 0.5f);
            // Angular step per character: condensed caps ~0.62 em + tracking.
            float step = fontSize * 0.78f / radius * Mathf.Rad2Deg;
            float span = step * (n - 1);
            float box = fontSize * 1.3f;
            for (int i = 0; i < n; i++)
            {
                // Top arc reads left → right over the top (−90°), bottom arc
                // left → right under the bottom (+90°, angles decreasing).
                float angle = top ? -90f - span * 0.5f + step * i : 90f + span * 0.5f - step * i;
                float rad = angle * Mathf.Deg2Rad;
                Label l = labels[i];
                l.style.fontSize = fontSize;
                l.style.width = box;
                l.style.height = box;
                l.style.left = centre.x + Mathf.Cos(rad) * radius - box * 0.5f;
                l.style.top = centre.y + Mathf.Sin(rad) * radius - box * 0.5f;
                l.style.rotate = new Rotate(top ? angle + 90f : angle - 90f);
            }
        }

        private void Draw(MeshGenerationContext mgc)
        {
            float r = Radius;
            if (float.IsNaN(r) || r <= 0f)
            {
                return;
            }
            var centre = new Vector2(layout.width * 0.5f, layout.height * 0.5f);
            Painter2D p = mgc.painter2D;
            p.strokeColor = resolvedStyle.color;
            float outer = Mathf.Max(3f, r * 0.05f);
            p.lineWidth = outer;
            p.BeginPath();
            p.Arc(centre, r - outer * 0.5f - 1f, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Stroke();
            p.lineWidth = Mathf.Max(1.5f, r * 0.016f);
            p.BeginPath();
            p.Arc(centre, r * 0.86f, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Stroke();
        }
    }
}
