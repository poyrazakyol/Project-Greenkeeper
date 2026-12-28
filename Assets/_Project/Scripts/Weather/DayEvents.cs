using System.Collections.Generic;
using Greenkeeper.Core;
using Greenkeeper.Pitch;
using Unity.Mathematics;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// What the small events do to the pitch (GDD §3.2.8, M.10d). Pure and
    /// seeded by the day plan: the zone the morning note names is the zone
    /// that wears in the evening.
    /// </summary>
    public static class DayEvents
    {
        // ------------------------------------------------------------ youth training

        /// <summary>Training rectangle on the pitch (x = length, y = width), one of six fixed places.</summary>
        public static Rect TrainingZone(uint seed, Vector2 pitchHalf, DayEventProfileSO p, out int place)
        {
            place = (int)(math.hash(new uint2(seed, 0xA511E9B3u)) % 6u);
            var size = new Vector2(Mathf.Min(p.trainingLengthM, 2f * pitchHalf.x), Mathf.Min(p.trainingWidthM, 2f * pitchHalf.y));
            float cx = (place % 3 - 1) * (pitchHalf.x - size.x * 0.5f);
            float cz = (place / 3 == 0 ? -1f : 1f) * (pitchHalf.y - size.y * 0.5f);
            return new Rect(cx - size.x * 0.5f, cz - size.y * 0.5f, size.x, size.y);
        }

        /// <summary>The evening's wear inside the zone, with the match damage model at low strength.</summary>
        public static MatchDamageReport Train(PitchGrid grid, bool[] pitchMask, Rect zone, MatchDamageParams match,
            DayEventProfileSO p, uint seed)
        {
            var mask = new bool[pitchMask.Length];
            for (int i = 0; i < mask.Length; i++)
            {
                if (pitchMask[i])
                {
                    Vector3 c = grid.CellToWorldCenter(i % grid.Width, i / grid.Width);
                    mask[i] = zone.Contains(new Vector2(c.x, c.z));
                }
            }
            match.Intensity *= p.trainingIntensity;
            match.EvenDensity = p.trainingDensity;
            return MatchDamageGenerator.Apply(grid, mask, match, seed);
        }

        // ------------------------------------------------------------ moles

        /// <summary>Heap centres for a mole night: seeded, apart from each other and off the lines.</summary>
        public static List<Vector2> MoleHeaps(uint seed, Vector2 pitchHalf, DayEventProfileSO p)
        {
            var random = new Unity.Mathematics.Random(math.hash(new uint2(seed, 0xC2B2AE35u)) | 1u);
            int count = random.NextInt(p.heapsMin, p.heapsMax + 1);
            var heaps = new List<Vector2>(count);
            for (int attempt = 0; attempt < 500 && heaps.Count < count; attempt++)
            {
                var c = new Vector2(random.NextFloat(-1f, 1f) * (pitchHalf.x - p.heapEdgeM),
                    random.NextFloat(-1f, 1f) * (pitchHalf.y - p.heapEdgeM));
                if (!heaps.Exists(h => (h - c).sqrMagnitude < p.heapSpacingM * p.heapSpacingM))
                {
                    heaps.Add(c);
                }
            }
            return heaps;
        }

        /// <summary>Raises the heaps: the turf under each is damaged; the fork is the cure.</summary>
        public static void RaiseHeaps(PitchGrid grid, IReadOnlyList<Vector2> heaps, DayEventProfileSO p)
        {
            SetHeapDamage(grid, heaps, p, raise: true);
        }

        /// <summary>Debug: takes heaps and their damage away again.</summary>
        public static void LevelHeaps(PitchGrid grid, IReadOnlyList<Vector2> heaps, DayEventProfileSO p) =>
            SetHeapDamage(grid, heaps, p, raise: false);

        private static void SetHeapDamage(PitchGrid grid, IReadOnlyList<Vector2> heaps, DayEventProfileSO p, bool raise)
        {
            var buffer = new List<Vector2Int>();
            var cells = grid.Cells;
            foreach (Vector2 h in heaps)
            {
                var centre = new Vector3(h.x, 0f, h.y);
                Tools.CapsuleCells.Collect(grid, centre, centre, p.heapRadiusM, buffer);
                foreach (Vector2Int c in buffer)
                {
                    int i = grid.IndexOf(c.x, c.y);
                    CellState cell = cells[i];
                    cell.Damage = raise ? (byte)math.max((int)cell.Damage, p.heapDamage) : (byte)0;
                    cells[i] = cell;
                }
            }
            grid.MarkDamageDirty();
        }

        /// <summary>How much of a heap still stands, 0–1: the worst damage under it, 0 once it is as good as repaired.</summary>
        public static float HeapLeft01(PitchGrid grid, Vector2 heap, DayEventProfileSO p, List<Vector2Int> buffer)
        {
            var centre = new Vector3(heap.x, 0f, heap.y);
            Tools.CapsuleCells.Collect(grid, centre, centre, p.heapRadiusM, buffer);
            var cells = grid.Cells;
            int worst = 0;
            for (int k = 0; k < buffer.Count; k++)
            {
                worst = math.max(worst, (int)cells[grid.IndexOf(buffer[k].x, buffer[k].y)].Damage);
            }
            return worst < p.heapGoneBelowDamage ? 0f : math.saturate(worst / (float)p.heapDamage);
        }

        // ------------------------------------------------------------ derby

        public static InspectionStandard StandardFor(in InspectionStandard league, in DayPlan plan, DayEventProfileSO p) =>
            plan.Event == DayEventKind.Derby ? league.WithGradeOffset(p.derbyGradeOffset) : league;

        public static float PayMultiplier(in DayPlan plan, DayEventProfileSO p) =>
            plan.Event == DayEventKind.Derby ? p.derbyPayMultiplier : 1f;
    }
}
