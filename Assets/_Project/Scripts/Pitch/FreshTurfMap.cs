using UnityEngine;

namespace Greenkeeper.Pitch
{
    /// <summary>
    /// Picture of re-laid turf (M.6 repairs), derived from the CPU grid: cells
    /// whose RegrowthNights counter still runs. The shaders break up its outline
    /// and draw young sprouts inside, so RT_GrassState.R keeps the height of the
    /// turf AROUND the patch. Visual only: rules and scoring read the grid.
    /// </summary>
    public static class FreshTurfMap
    {
        /// <summary>Counter value that maps to a full G byte (matches GrassCommon.hlsl).</summary>
        public const int MaxNights = 16;

        /// <summary>How far (cells) the fill looks for turf that was not re-laid.</summary>
        public const int MaxFillRadius = 8;

        /// <summary>
        /// RGBA8 per cell. R = re-laid or not, G = nights left / MaxNights. Bilinear
        /// sampling fades both together, so G / R is the age anywhere in a patch.
        /// B = the cell's own height (GrassStateEncoding), for the pitch view (M.10b).
        /// </summary>
        public static void WriteMask(CellState[] cells, byte[] rgba)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                int nights = Mathf.Min(cells[i].RegrowthNights, MaxNights);
                rgba[i * 4] = nights > 0 ? (byte)255 : (byte)0;
                rgba[i * 4 + 1] = (byte)(nights * 255 / MaxNights);
                rgba[i * 4 + 2] = nights > 0
                    ? (byte)Mathf.RoundToInt(GrassStateEncoding.HeightTo01(cells[i].GrassHeightMm) * 255f)
                    : (byte)255;
            }
        }

        /// <summary>
        /// Height to seed into RT_GrassState.R: a re-laid cell takes the mean of
        /// the nearest ring that holds other turf, never less than its own height.
        /// </summary>
        public static float SurroundingHeightMm(CellState[] cells, int width, int height, int x, int y)
        {
            CellState cell = cells[y * width + x];
            float own = cell.GrassHeightMm;
            if (cell.RegrowthNights == 0)
            {
                return own;
            }
            for (int r = 1; r <= MaxFillRadius; r++)
            {
                float sum = 0f;
                int count = 0;
                for (int dy = -r; dy <= r; dy++)
                {
                    // Ring only: full rows at the top and bottom, two ends between.
                    int step = Mathf.Abs(dy) == r ? 1 : 2 * r;
                    for (int dx = -r; dx <= r; dx += step)
                    {
                        int cx = x + dx;
                        int cy = y + dy;
                        if (cx < 0 || cy < 0 || cx >= width || cy >= height)
                        {
                            continue;
                        }
                        CellState other = cells[cy * width + cx];
                        if (other.RegrowthNights == 0)
                        {
                            sum += other.GrassHeightMm;
                            count++;
                        }
                    }
                }
                if (count > 0)
                {
                    return Mathf.Max(own, sum / count);
                }
            }
            return own;
        }
    }
}
