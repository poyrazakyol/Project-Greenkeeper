using System.Collections.Generic;
using Greenkeeper.Pitch;
using NUnit.Framework;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// The M.4 spatial-hash scorer must equal the original brute-force
    /// definition exactly (M.2 semantics): nearest element per stroke point
    /// with ties to the lowest index, stray beyond MaxAssociationM, coverage
    /// = any stroke point within CoverageThresholdM. Random jittered strokes
    /// around the real FIFA layout, plus stray points and exact ties.
    /// </summary>
    public class LineScorerReferenceTests
    {
        private static readonly LineScoreParams Params = new LineScoreParams
        {
            MaxAssociationM = 1.0f,
            CoverageThresholdM = 0.15f,
            CoverageSampleSpacingM = 0.25f
        };

        [TestCase(1)]
        [TestCase(7)]
        [TestCase(42)]
        public void HashedScore_EqualsBruteForce(int seed)
        {
            IdealLine[] ideal = LineGeometry.Generate(105f, 68f, 0.25f);
            List<LineStroke> strokes = RandomStrokes(ideal, seed);

            LineScoreReport fast = LineSmoothnessScorer.Score(strokes, ideal, Params);
            LineScoreReport reference = BruteForce(strokes, ideal, Params);

            Assert.That(fast.StrayPointCount, Is.EqualTo(reference.StrayPointCount));
            Assert.That(fast.OverallCoverage, Is.EqualTo(reference.OverallCoverage));
            Assert.That(fast.OverallAvgDeviationCm, Is.EqualTo(reference.OverallAvgDeviationCm));
            for (int e = 0; e < ideal.Length; e++)
            {
                Assert.That(fast.Elements[e].AssignedPointCount, Is.EqualTo(reference.Elements[e].AssignedPointCount), $"element {e}");
                Assert.That(fast.Elements[e].AvgDeviationCm, Is.EqualTo(reference.Elements[e].AvgDeviationCm), $"element {e}");
                Assert.That(fast.Elements[e].MaxDeviationCm, Is.EqualTo(reference.Elements[e].MaxDeviationCm), $"element {e}");
                Assert.That(fast.Elements[e].CoverageRatio, Is.EqualTo(reference.Elements[e].CoverageRatio), $"element {e}");
            }
            Assert.That(reference.StrayPointCount, Is.GreaterThan(0), "Precondition: strays exercised.");
            Assert.That(reference.OverallCoverage, Is.InRange(0.05f, 0.95f), "Precondition: partial coverage.");
        }

        private static List<LineStroke> RandomStrokes(IdealLine[] ideal, int seed)
        {
            var random = new System.Random(seed);
            var strokes = new List<LineStroke>();
            for (int e = 0; e < ideal.Length; e++)
            {
                if (random.NextDouble() < 0.4)
                {
                    continue; // leave some elements unpainted
                }
                var stroke = new LineStroke();
                Vector2[] poly = ideal[e].Polyline;
                for (int i = 0; i < poly.Length; i += 1 + random.Next(2))
                {
                    float jx = (float)(random.NextDouble() * 2.0 - 1.0) * 0.3f;
                    float jy = (float)(random.NextDouble() * 2.0 - 1.0) * 0.3f;
                    stroke.Points.Add(poly[i] + new Vector2(jx, jy));
                    // Occasionally exactly on the ideal vertex (exact distances, possible ties at shared corners).
                    if (random.NextDouble() < 0.05)
                    {
                        stroke.Points.Add(poly[i]);
                    }
                }
                strokes.Add(stroke);
            }
            // Stray points far from every line, and around the 1 m association edge.
            var stray = new LineStroke();
            for (int i = 0; i < 50; i++)
            {
                stray.Points.Add(new Vector2((float)(random.NextDouble() * 80.0 - 40.0), 20f + (float)random.NextDouble() * 5f));
                stray.Points.Add(new Vector2(0.95f + (float)random.NextDouble() * 0.1f, (float)(random.NextDouble() * 20.0 - 10.0)));
            }
            strokes.Add(stray);
            return strokes;
        }

        /// <summary>The M.2 brute-force definition, kept verbatim as the reference.</summary>
        private static LineScoreReport BruteForce(IReadOnlyList<LineStroke> strokes, IReadOnlyList<IdealLine> ideal, in LineScoreParams p)
        {
            int n = ideal.Count;
            var sum = new double[n];
            var max = new float[n];
            var count = new int[n];
            int stray = 0;
            foreach (LineStroke s in strokes)
            {
                foreach (Vector2 pt in s.Points)
                {
                    int best = -1;
                    float bestSq = float.MaxValue;
                    for (int e = 0; e < n; e++)
                    {
                        float sq = PolylineSq(pt, ideal[e].Polyline);
                        if (sq < bestSq)
                        {
                            bestSq = sq;
                            best = e;
                        }
                    }
                    float d = best < 0 ? float.MaxValue : Mathf.Sqrt(bestSq);
                    if (best < 0 || d > p.MaxAssociationM)
                    {
                        stray++;
                        continue;
                    }
                    float cm = d * 100f;
                    sum[best] += cm;
                    if (cm > max[best]) max[best] = cm;
                    count[best]++;
                }
            }

            var elements = new LineElementScore[n];
            int totalSamples = 0, totalCovered = 0, overallAssigned = 0;
            double overallSum = 0.0;
            float thrSq = p.CoverageThresholdM * p.CoverageThresholdM;
            for (int e = 0; e < n; e++)
            {
                Vector2[] samples = LineSmoothnessScorer.Resample(ideal[e].Polyline, p.CoverageSampleSpacingM);
                int covered = 0;
                foreach (Vector2 smp in samples)
                {
                    bool any = false;
                    foreach (LineStroke s in strokes)
                    {
                        foreach (Vector2 pt in s.Points)
                        {
                            if ((pt - smp).sqrMagnitude <= thrSq) { any = true; break; }
                        }
                        if (any) break;
                    }
                    if (any) covered++;
                }
                elements[e] = new LineElementScore
                {
                    ElementIndex = e,
                    AvgDeviationCm = count[e] > 0 ? (float)(sum[e] / count[e]) : 0f,
                    MaxDeviationCm = max[e],
                    CoverageRatio = samples.Length > 0 ? covered / (float)samples.Length : 0f,
                    AssignedPointCount = count[e]
                };
                totalSamples += samples.Length;
                totalCovered += covered;
                overallSum += sum[e];
                overallAssigned += count[e];
            }
            return new LineScoreReport
            {
                Elements = elements,
                StrayPointCount = stray,
                OverallCoverage = totalSamples > 0 ? totalCovered / (float)totalSamples : 0f,
                OverallAvgDeviationCm = overallAssigned > 0 ? (float)(overallSum / overallAssigned) : 0f
            };
        }

        private static float PolylineSq(Vector2 p, Vector2[] poly)
        {
            if (poly.Length == 0) return float.MaxValue;
            if (poly.Length == 1) return (p - poly[0]).sqrMagnitude;
            float best = float.MaxValue;
            for (int i = 0; i < poly.Length - 1; i++)
            {
                float sq = LineSmoothnessScorer.DistanceSqToSegment(p, poly[i], poly[i + 1]);
                if (sq < best) best = sq;
            }
            return best;
        }
    }
}
