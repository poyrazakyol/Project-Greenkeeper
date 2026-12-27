using System.Collections.Generic;
using UnityEngine;

namespace Greenkeeper.Pitch
{
    /// <summary>One painted line pass: the recorded cart polyline (world XZ).</summary>
    public sealed class LineStroke
    {
        public List<Vector2> Points { get; } = new List<Vector2>();
    }

    public struct LineScoreParams
    {
        /// <summary>A stroke point farther than this from every element is "stray".</summary>
        public float MaxAssociationM;
        /// <summary>An ideal sample is "covered" if a stroke point is within this.</summary>
        public float CoverageThresholdM;
        /// <summary>Spacing for resampling ideal polylines into coverage samples.</summary>
        public float CoverageSampleSpacingM;
    }

    public struct LineElementScore
    {
        public LineElementType Type;
        public int ElementIndex;
        public float AvgDeviationCm;
        public float MaxDeviationCm;
        public float CoverageRatio;
        public int AssignedPointCount;
    }

    public struct LineScoreReport
    {
        public LineElementScore[] Elements;
        public int StrayPointCount;
        public float OverallCoverage;
        public float OverallAvgDeviationCm;
    }

    /// <summary>
    /// Pure line smoothness + completeness scoring (TDD §4.3, §6.2 — the
    /// inspector's strictest item, T4 risk). Vector math only, no pixel
    /// readback (RT_Paint stays visual-only). Each stroke POINT is assigned to
    /// its nearest ideal element (robust to backwards/crossing strokes); points
    /// beyond MaxAssociationM are stray and never pollute an element's score.
    /// Deterministic: ties break to the lowest element index.
    ///
    /// M.4: both searches run on uniform spatial hashes instead of brute
    /// force (a fully lined pitch took ~1.3 s in the Editor at day end).
    /// The hashes only prune candidates that cannot matter — every segment
    /// within MaxAssociationM and every stroke point within
    /// CoverageThresholdM is still visited — so results equal the
    /// brute-force definition (guarded by a reference test).
    /// </summary>
    public static class LineSmoothnessScorer
    {
        /// <param name="coveredSamplesOut">
        /// Optional (M.4): receives every ideal coverage sample that counted
        /// as covered, so the inspector can read the CPU PaintCoverage under
        /// the painted ideal (paint freshness) without re-running the
        /// coverage search. Cleared before use.
        /// </param>
        public static LineScoreReport Score(
            IReadOnlyList<LineStroke> strokes, IReadOnlyList<IdealLine> ideal, in LineScoreParams p,
            List<Vector2> coveredSamplesOut = null)
        {
            coveredSamplesOut?.Clear();
            int elementCount = ideal.Count;
            var sumDeviationCm = new double[elementCount];
            var maxDeviationCm = new float[elementCount];
            var assignedCount = new int[elementCount];
            int strayCount = 0;

            // --- Deviation: assign each stroke point to its nearest element ---
            var segments = new SegmentHash(ideal, Mathf.Max(p.MaxAssociationM, 0.01f));
            for (int s = 0; s < strokes.Count; s++)
            {
                List<Vector2> pts = strokes[s].Points;
                for (int i = 0; i < pts.Count; i++)
                {
                    int nearest = segments.NearestElement(pts[i], out float distM);
                    if (nearest < 0 || distM > p.MaxAssociationM)
                    {
                        strayCount++;
                        continue;
                    }
                    float distCm = distM * 100f;
                    sumDeviationCm[nearest] += distCm;
                    if (distCm > maxDeviationCm[nearest])
                    {
                        maxDeviationCm[nearest] = distCm;
                    }
                    assignedCount[nearest]++;
                }
            }

            // --- Coverage: fraction of each element's samples near a stroke ---
            var elements = new LineElementScore[elementCount];
            int totalSamples = 0;
            int totalCovered = 0;
            double overallDeviationSum = 0.0;
            int overallAssigned = 0;

            var points = new PointHash(strokes, Mathf.Max(p.CoverageThresholdM, 0.005f));
            float thresholdSq = p.CoverageThresholdM * p.CoverageThresholdM;
            for (int e = 0; e < elementCount; e++)
            {
                Vector2[] samples = Resample(ideal[e].Polyline, p.CoverageSampleSpacingM);
                int covered = 0;
                for (int k = 0; k < samples.Length; k++)
                {
                    if (points.AnyWithin(samples[k], thresholdSq))
                    {
                        covered++;
                        coveredSamplesOut?.Add(samples[k]);
                    }
                }

                elements[e] = new LineElementScore
                {
                    Type = ideal[e].Type,
                    ElementIndex = e,
                    AvgDeviationCm = assignedCount[e] > 0 ? (float)(sumDeviationCm[e] / assignedCount[e]) : 0f,
                    MaxDeviationCm = maxDeviationCm[e],
                    CoverageRatio = samples.Length > 0 ? covered / (float)samples.Length : 0f,
                    AssignedPointCount = assignedCount[e]
                };

                totalSamples += samples.Length;
                totalCovered += covered;
                overallDeviationSum += sumDeviationCm[e];
                overallAssigned += assignedCount[e];
            }

            return new LineScoreReport
            {
                Elements = elements,
                StrayPointCount = strayCount,
                OverallCoverage = totalSamples > 0 ? totalCovered / (float)totalSamples : 0f,
                OverallAvgDeviationCm = overallAssigned > 0 ? (float)(overallDeviationSum / overallAssigned) : 0f
            };
        }

        public static float DistanceSqToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float abLenSq = ab.sqrMagnitude;
            if (abLenSq < 1e-8f)
            {
                return (p - a).sqrMagnitude;
            }
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / abLenSq);
            return (p - (a + ab * t)).sqrMagnitude;
        }

        /// <summary>Resamples a polyline to ~uniform spacing for coverage testing.</summary>
        public static Vector2[] Resample(Vector2[] polyline, float spacingM)
        {
            if (polyline.Length <= 1)
            {
                return polyline;
            }
            float spacing = Mathf.Max(spacingM, 0.05f);
            var samples = new List<Vector2> { polyline[0] };
            float carry = 0f;
            for (int i = 0; i < polyline.Length - 1; i++)
            {
                Vector2 a = polyline[i];
                Vector2 b = polyline[i + 1];
                float segLen = Vector2.Distance(a, b);
                float pos = spacing - carry;
                while (pos < segLen)
                {
                    samples.Add(Vector2.Lerp(a, b, pos / segLen));
                    pos += spacing;
                }
                carry = segLen - (pos - spacing);
            }
            return samples.ToArray();
        }

        internal static long Key(int cx, int cy) => ((long)cx << 32) ^ (uint)cy;

        /// <summary>
        /// Ideal segments bucketed into every cell their bounding box touches.
        /// With cell size = MaxAssociationM, any segment within that distance
        /// of a point lies in the point's 3×3 cell neighbourhood.
        /// </summary>
        internal sealed class SegmentHash
        {
            private readonly float _cell;
            private readonly List<Vector2> _a = new List<Vector2>();
            private readonly List<Vector2> _b = new List<Vector2>();
            private readonly List<int> _element = new List<int>();
            private readonly Dictionary<long, List<int>> _buckets = new Dictionary<long, List<int>>();

            public SegmentHash(IReadOnlyList<IdealLine> ideal, float cellSize)
            {
                _cell = cellSize;
                for (int e = 0; e < ideal.Count; e++)
                {
                    Vector2[] poly = ideal[e].Polyline;
                    if (poly.Length == 1)
                    {
                        Add(poly[0], poly[0], e); // point element
                    }
                    for (int i = 0; i < poly.Length - 1; i++)
                    {
                        Add(poly[i], poly[i + 1], e);
                    }
                }
            }

            private void Add(Vector2 a, Vector2 b, int element)
            {
                int index = _a.Count;
                _a.Add(a);
                _b.Add(b);
                _element.Add(element);
                int x0 = Mathf.FloorToInt(Mathf.Min(a.x, b.x) / _cell);
                int x1 = Mathf.FloorToInt(Mathf.Max(a.x, b.x) / _cell);
                int y0 = Mathf.FloorToInt(Mathf.Min(a.y, b.y) / _cell);
                int y1 = Mathf.FloorToInt(Mathf.Max(a.y, b.y) / _cell);
                for (int cy = y0; cy <= y1; cy++)
                {
                    for (int cx = x0; cx <= x1; cx++)
                    {
                        long key = Key(cx, cy);
                        if (!_buckets.TryGetValue(key, out List<int> list))
                        {
                            list = new List<int>(4);
                            _buckets.Add(key, list);
                        }
                        list.Add(index);
                    }
                }
            }

            /// <summary>
            /// Nearest element among candidate segments; ties go to the lowest
            /// element index — the same rule as the brute-force argmin over
            /// elements of their minimum segment distance.
            /// </summary>
            public int NearestElement(Vector2 point, out float distM)
            {
                int cx = Mathf.FloorToInt(point.x / _cell);
                int cy = Mathf.FloorToInt(point.y / _cell);
                int best = -1;
                float bestSq = float.MaxValue;
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (!_buckets.TryGetValue(Key(cx + dx, cy + dy), out List<int> list))
                        {
                            continue;
                        }
                        for (int i = 0; i < list.Count; i++)
                        {
                            int s = list[i];
                            float sq = DistanceSqToSegment(point, _a[s], _b[s]);
                            int element = _element[s];
                            if (sq < bestSq || (sq == bestSq && element < best))
                            {
                                bestSq = sq;
                                best = element;
                            }
                        }
                    }
                }
                distM = best < 0 ? float.MaxValue : Mathf.Sqrt(bestSq);
                return best;
            }
        }

        /// <summary>Stroke points bucketed with cell size = coverage threshold.</summary>
        private sealed class PointHash
        {
            private readonly float _cell;
            private readonly Dictionary<long, List<Vector2>> _buckets = new Dictionary<long, List<Vector2>>();

            public PointHash(IReadOnlyList<LineStroke> strokes, float cellSize)
            {
                _cell = cellSize;
                for (int s = 0; s < strokes.Count; s++)
                {
                    List<Vector2> pts = strokes[s].Points;
                    for (int i = 0; i < pts.Count; i++)
                    {
                        long key = Key(Mathf.FloorToInt(pts[i].x / _cell), Mathf.FloorToInt(pts[i].y / _cell));
                        if (!_buckets.TryGetValue(key, out List<Vector2> list))
                        {
                            list = new List<Vector2>(4);
                            _buckets.Add(key, list);
                        }
                        list.Add(pts[i]);
                    }
                }
            }

            public bool AnyWithin(Vector2 sample, float thresholdSq)
            {
                int cx = Mathf.FloorToInt(sample.x / _cell);
                int cy = Mathf.FloorToInt(sample.y / _cell);
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (!_buckets.TryGetValue(Key(cx + dx, cy + dy), out List<Vector2> list))
                        {
                            continue;
                        }
                        for (int i = 0; i < list.Count; i++)
                        {
                            if ((list[i] - sample).sqrMagnitude <= thresholdSq)
                            {
                                return true;
                            }
                        }
                    }
                }
                return false;
            }
        }
    }
}
