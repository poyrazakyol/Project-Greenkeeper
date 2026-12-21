using UnityEngine;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// M.9-UI: hand signature in ballpoint ink (element text colour, USS
    /// .signature → --gk-ink-blue). The stroke is a deterministic looped
    /// curve from <see cref="SignaturePath"/>: the same seed always signs
    /// the same way (club name, inspector, player). Progress01 draws only
    /// the first part of the stroke — the contract's "being signed" moment.
    /// </summary>
    [UxmlElement]
    public partial class SignatureElement : VisualElement
    {
        private Vector2[] _points = SignaturePath.Build(1);
        private string _seedText = "";
        private float _progress = 1f;

        /// <summary>Text hashed into the seed (stable across runs, not string.GetHashCode).</summary>
        [UxmlAttribute]
        public string SeedText
        {
            get => _seedText;
            set
            {
                _seedText = value ?? "";
                _points = SignaturePath.Build(SignaturePath.Seed(_seedText));
                MarkDirtyRepaint();
            }
        }

        /// <summary>0 = blank, 1 = fully signed.</summary>
        public float Progress01
        {
            get => _progress;
            set
            {
                _progress = Mathf.Clamp01(value);
                MarkDirtyRepaint();
            }
        }

        public SignatureElement()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext mgc)
        {
            float w = layout.width;
            float h = layout.height;
            int count = Mathf.CeilToInt(_points.Length * _progress);
            if (w <= 0f || h <= 0f || count < 2)
            {
                return;
            }
            Painter2D p = mgc.painter2D;
            p.strokeColor = resolvedStyle.color;
            p.lineWidth = Mathf.Max(2f, h * 0.035f);
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(Scale(_points[0], w, h));
            for (int i = 1; i < count; i++)
            {
                p.LineTo(Scale(_points[i], w, h));
            }
            p.Stroke();
        }

        private static Vector2 Scale(Vector2 n, float w, float h) => new Vector2(n.x * w, n.y * h);
    }

    /// <summary>Deterministic signature polyline in a 0..1 box (pure; EditMode tested).</summary>
    public static class SignaturePath
    {
        public const int PointCount = 120;

        /// <summary>FNV-1a over the UTF-16 code units — stable, unlike string.GetHashCode.</summary>
        public static int Seed(string text)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (char c in text ?? "")
                {
                    hash = (hash ^ c) * 16777619;
                }
                return (int)(hash & 0x7FFFFFFF);
            }
        }

        /// <summary>
        /// Prolate-cycloid loops (pen moving right while circling) with a
        /// seeded loop count, size and slant, then a trailing flourish.
        /// </summary>
        public static Vector2[] Build(int seed)
        {
            var random = new System.Random(seed);
            int loops = 3 + random.Next(3);                       // 3..5 loops
            float loopW = 0.05f + (float)random.NextDouble() * 0.03f;
            float loopH = 0.26f + (float)random.NextDouble() * 0.12f;
            float phase = (float)random.NextDouble() * Mathf.PI;
            float slant = 0.04f + (float)random.NextDouble() * 0.05f;
            const float writtenShare = 0.78f;                     // rest is the flourish

            var points = new Vector2[PointCount];
            int loopPoints = Mathf.RoundToInt(PointCount * writtenShare);
            for (int i = 0; i < loopPoints; i++)
            {
                float t = i / (float)(loopPoints - 1);
                float a = t * loops * 2f * Mathf.PI + phase;
                float envelope = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 1.15f)) * 0.7f + 0.3f;
                float y = 0.58f - Mathf.Sin(a) * loopH * envelope;
                float x = 0.06f + t * 0.62f + Mathf.Cos(a) * loopW + (0.58f - y) * slant;
                points[i] = new Vector2(x, y);
            }
            Vector2 last = points[loopPoints - 1];
            for (int i = loopPoints; i < PointCount; i++)
            {
                float t = (i - loopPoints + 1) / (float)(PointCount - loopPoints);
                // Long shallow dip to the right, ending slightly high.
                float x = Mathf.Lerp(last.x, 0.96f, t);
                float y = last.y + Mathf.Sin(t * Mathf.PI) * 0.16f - t * 0.12f;
                points[i] = new Vector2(x, Mathf.Clamp(y, 0.04f, 0.96f));
            }
            return points;
        }
    }
}
