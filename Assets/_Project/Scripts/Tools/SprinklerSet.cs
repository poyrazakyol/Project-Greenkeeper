using System.Collections.Generic;
using Greenkeeper.Pitch;
using UnityEngine;

namespace Greenkeeper.Tools
{
    /// <summary>
    /// The sprinklers standing on the pitch (GDD §3.1.4, M.10d): where they
    /// are and what they water. CPU grid only, like the hose; the wet look
    /// follows from the grid. They run on game time and never stop by
    /// themselves, so a forgotten one floods its circle.
    /// </summary>
    public sealed class SprinklerSet
    {
        private readonly List<Vector2> _placed = new List<Vector2>();
        private readonly List<Vector2Int> _cells = new List<Vector2Int>(1600);

        public IReadOnlyList<Vector2> Placed => _placed;
        /// <summary>Fraction of a moisture unit not yet written (save).</summary>
        public float Debt { get; private set; }
        /// <summary>Goes up with every change of the list (views).</summary>
        public int Version { get; private set; }

        public void Add(Vector2 at)
        {
            _placed.Add(at);
            Version++;
        }

        public void RemoveAt(int index)
        {
            _placed.RemoveAt(index);
            Version++;
        }

        /// <summary>Evening: all of them go back to the shed.</summary>
        public void Clear()
        {
            _placed.Clear();
            Debt = 0f;
            Version++;
        }

        public void Restore(IEnumerable<Vector2> placed, float debt)
        {
            Clear();
            if (placed != null)
            {
                _placed.AddRange(placed);
            }
            Debt = Mathf.Clamp01(debt);
        }

        /// <summary>Index of the nearest one within reach, or -1.</summary>
        public int Nearest(Vector2 from, float reachM)
        {
            int best = -1;
            float bestSqr = reachM * reachM;
            for (int i = 0; i < _placed.Count; i++)
            {
                float sqr = (_placed[i] - from).sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    best = i;
                }
            }
            return best;
        }

        /// <summary>Waters every circle for some game time; overlapping circles add up.</summary>
        public void Water(PitchGrid grid, SprinklerDefinitionSO kit, float gameSeconds)
        {
            if (kit == null || _placed.Count == 0 || gameSeconds <= 0f)
            {
                return;
            }
            Debt += kit.moisturePerSecond * gameSeconds;
            int add = (int)Debt;
            Debt -= add;
            if (add <= 0)
            {
                return;
            }
            var cells = grid.Cells;
            foreach (Vector2 at in _placed)
            {
                var centre = new Vector3(at.x, 0f, at.y);
                CapsuleCells.Collect(grid, centre, centre, kit.radiusM, _cells);
                for (int i = 0; i < _cells.Count; i++)
                {
                    int index = grid.IndexOf(_cells[i].x, _cells[i].y);
                    CellState cell = cells[index];
                    cell.Moisture = (byte)Mathf.Min(100, cell.Moisture + add);
                    cells[index] = cell;
                }
            }
            grid.MarkMoistureDirty();
        }
    }
}
