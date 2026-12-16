using Unity.Collections;
using Unity.Mathematics;

namespace Greenkeeper.Pitch
{
    /// <summary>
    /// Parameters of the overnight neglect erosion (M.6). Plain data so the
    /// pass stays UnityEngine-free (CLAUDE.md rule 5). All-zero = no-op.
    /// </summary>
    public struct ErosionParams
    {
        /// <summary>Cells at or above this damage count as unrepaired damage and erode.</summary>
        public int MinDamage;
        /// <summary>Damage an eroding cell gains per night.</summary>
        public float DamagePerNight;
        /// <summary>Each 4-neighbour of an eroding cell gains this fraction of the source's damage per night…</summary>
        public float SpreadFraction;
        /// <summary>…scaled by 1 ± this (seeded per cell), so spots grow irregularly.</summary>
        public float SpreadJitter;
        /// <summary>Health an eroding cell loses per night at damage 100 (scales linearly with damage).</summary>
        public float HealthLossAtFullDamage;
    }

    /// <summary>Counts of one erosion night (morning card + debug).</summary>
    public struct ErosionReport
    {
        /// <summary>Cells whose damage was at/above the threshold and grew in place.</summary>
        public int ErodedCellCount;
        /// <summary>Cells below the threshold that took damage spreading in from a neighbour (spots widening).</summary>
        public int SpreadCellCount;
        /// <summary>Total damage added this night (all cells).</summary>
        public int AddedDamage;
    }

    /// <summary>
    /// Neglect accumulation (GDD §3.2.1 "ihmal birikir", TDD §3.4 "hasar→sağlık
    /// erozyonu"), M.6. Pure, seeded, deterministic: unrepaired damage costs
    /// health overnight and grows slightly, partly spreading into its
    /// 4-neighbours. The pass reads a snapshot of the night's starting damage,
    /// so the result does not depend on iteration order. Damage only goes up,
    /// health only goes down, both clamped to 0–100. Run by the day-end
    /// pipeline before growth (lost health slows tonight's growth).
    /// 📌 TDD §3.4 lists erosion inside the night simulation; it is a separate
    /// pass here because it needs the grid's neighbourhood.
    /// </summary>
    public static class PitchNeglectErosion
    {
        public static ErosionReport Apply(NativeArray<CellState> cells, int width, int height,
            in ErosionParams p, uint seed)
        {
            var report = new ErosionReport();
            int count = cells.Length;
            if (count == 0 || width <= 0 || height <= 0 || width * height != count)
            {
                return report;
            }

            var copy = new CellState[count];
            cells.CopyTo(copy);
            var startDamage = new byte[count];
            for (int i = 0; i < count; i++)
            {
                startDamage[i] = copy[i].Damage;
            }

            int minDamage = math.max(1, p.MinDamage);
            uint safeSeed = seed == 0 ? 1u : seed;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    CellState cell = copy[i];
                    float add = 0f;
                    bool eroding = startDamage[i] >= minDamage;

                    if (eroding)
                    {
                        add += math.max(0f, p.DamagePerNight);
                        float loss = math.max(0f, p.HealthLossAtFullDamage) * startDamage[i] / 100f;
                        cell.Health = (byte)math.clamp((int)math.round(cell.Health - loss), 0, 100);
                    }

                    // Spread: the strongest eroding 4-neighbour pushes into this cell.
                    int source = 0;
                    source = math.max(source, NeighbourDamage(startDamage, width, height, x - 1, y, minDamage));
                    source = math.max(source, NeighbourDamage(startDamage, width, height, x + 1, y, minDamage));
                    source = math.max(source, NeighbourDamage(startDamage, width, height, x, y - 1, minDamage));
                    source = math.max(source, NeighbourDamage(startDamage, width, height, x, y + 1, minDamage));
                    if (source > 0 && p.SpreadFraction > 0f)
                    {
                        float jitter = 1f + math.clamp(p.SpreadJitter, 0f, 1f) * (Hash01((uint)i, safeSeed) * 2f - 1f);
                        float spread = p.SpreadFraction * source * jitter;
                        add += math.max(0f, spread);
                    }

                    int before = startDamage[i];
                    int after = math.clamp((int)math.round(before + add), before, 100);
                    if (after > before)
                    {
                        if (eroding)
                        {
                            report.ErodedCellCount++;
                        }
                        else
                        {
                            report.SpreadCellCount++;
                        }
                    }
                    report.AddedDamage += after - before;
                    cell.Damage = (byte)after;
                    copy[i] = cell;
                }
            }

            cells.CopyFrom(copy);
            return report;
        }

        private static int NeighbourDamage(byte[] damage, int width, int height, int x, int y, int minDamage)
        {
            if (x < 0 || y < 0 || x >= width || y >= height)
            {
                return 0;
            }
            int d = damage[y * width + x];
            return d >= minDamage ? d : 0;
        }

        /// <summary>Deterministic per-cell hash in [0,1).</summary>
        private static float Hash01(uint index, uint seed)
        {
            uint h = math.hash(new uint2(index, seed ^ 0x5bd1e995u));
            return (h & 0x00FFFFFFu) / 16777216f;
        }
    }
}
