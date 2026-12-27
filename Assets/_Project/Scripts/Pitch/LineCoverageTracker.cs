using System.Collections.Generic;
using UnityEngine;

namespace Greenkeeper.Pitch
{
    /// <summary>
    /// Running version of LineSmoothnessScorer for the player HUD (M.10b): the
    /// ideal lines are prepared once and only new stroke points are processed,
    /// so the line share can be refreshed every second. Same segment search,
    /// same distance tests and same summing order as the scorer — equal results
    /// for the same strokes (EditMode tested against it).
    /// </summary>
    public sealed class LineCoverageTracker
    {
        private readonly LineScoreParams _params;
        private readonly LineSmoothnessScorer.SegmentHash _segments;
        private readonly Vector2[] _samples;
        private readonly bool[] _covered;
        private readonly Dictionary<long, List<int>> _sampleBuckets = new Dictionary<long, List<int>>();
        private readonly float _sampleCell;
        private readonly double[] _deviationCm;
        private readonly List<LineStroke> _seenStrokes = new List<LineStroke>();
        private readonly List<int> _seenPoints = new List<int>();
        private readonly List<Vector2> _coveredSamples = new List<Vector2>(1024);
        private int _assigned;

        public LineCoverageTracker(IReadOnlyList<IdealLine> ideal, in LineScoreParams p)
        {
            _params = p;
            _segments = new LineSmoothnessScorer.SegmentHash(ideal, Mathf.Max(p.MaxAssociationM, 0.01f));
            _deviationCm = new double[ideal.Count];
            _sampleCell = Mathf.Max(p.CoverageThresholdM, 0.005f);
            var samples = new List<Vector2>();
            for (int e = 0; e < ideal.Count; e++)
            {
                samples.AddRange(LineSmoothnessScorer.Resample(ideal[e].Polyline, p.CoverageSampleSpacingM));
            }
            _samples = samples.ToArray();
            _covered = new bool[_samples.Length];
            for (int i = 0; i < _samples.Length; i++)
            {
                long key = Key(_samples[i]);
                if (!_sampleBuckets.TryGetValue(key, out List<int> list))
                {
                    list = new List<int>(2);
                    _sampleBuckets.Add(key, list);
                }
                list.Add(i);
            }
        }

        public float Coverage => _samples.Length > 0 ? _coveredSamples.Count / (float)_samples.Length : 0f;

        /// <summary>Ideal samples with paint near them (paint freshness is read under these).</summary>
        public IReadOnlyList<Vector2> CoveredSamples => _coveredSamples;

        public float AvgDeviationCm
        {
            get
            {
                double sum = 0.0;
                for (int e = 0; e < _deviationCm.Length; e++)
                {
                    sum += _deviationCm[e];
                }
                return _assigned > 0 ? (float)(sum / _assigned) : 0f;
            }
        }

        /// <summary>Takes in what was painted since the last call; a cleared or reloaded record starts over.</summary>
        public void Sync(IReadOnlyList<LineStroke> strokes)
        {
            if (!Continues(strokes))
            {
                Reset();
            }
            for (int s = 0; s < strokes.Count; s++)
            {
                if (s == _seenStrokes.Count)
                {
                    _seenStrokes.Add(strokes[s]);
                    _seenPoints.Add(0);
                }
                List<Vector2> points = strokes[s].Points;
                for (int i = _seenPoints[s]; i < points.Count; i++)
                {
                    AddPoint(points[i]);
                }
                _seenPoints[s] = points.Count;
            }
        }

        private bool Continues(IReadOnlyList<LineStroke> strokes)
        {
            if (strokes.Count < _seenStrokes.Count)
            {
                return false;
            }
            for (int s = 0; s < _seenStrokes.Count; s++)
            {
                if (!ReferenceEquals(strokes[s], _seenStrokes[s]) || strokes[s].Points.Count < _seenPoints[s])
                {
                    return false;
                }
            }
            return true;
        }

        private void Reset()
        {
            System.Array.Clear(_covered, 0, _covered.Length);
            System.Array.Clear(_deviationCm, 0, _deviationCm.Length);
            _coveredSamples.Clear();
            _seenStrokes.Clear();
            _seenPoints.Clear();
            _assigned = 0;
        }

        private void AddPoint(Vector2 point)
        {
            int element = _segments.NearestElement(point, out float distM);
            if (element >= 0 && distM <= _params.MaxAssociationM)
            {
                float distCm = distM * 100f;
                _deviationCm[element] += distCm;
                _assigned++;
            }

            float thresholdSq = _params.CoverageThresholdM * _params.CoverageThresholdM;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    long key = LineSmoothnessScorer.Key(
                        Mathf.FloorToInt(point.x / _sampleCell) + dx, Mathf.FloorToInt(point.y / _sampleCell) + dy);
                    if (!_sampleBuckets.TryGetValue(key, out List<int> list))
                    {
                        continue;
                    }
                    for (int i = 0; i < list.Count; i++)
                    {
                        int sample = list[i];
                        if (!_covered[sample] && (point - _samples[sample]).sqrMagnitude <= thresholdSq)
                        {
                            _covered[sample] = true;
                            _coveredSamples.Add(_samples[sample]);
                        }
                    }
                }
            }
        }

        private long Key(Vector2 p) =>
            LineSmoothnessScorer.Key(Mathf.FloorToInt(p.x / _sampleCell), Mathf.FloorToInt(p.y / _sampleCell));
    }
}
