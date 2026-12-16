using Unity.Collections;

namespace Greenkeeper.Pitch
{
    /// <summary>Result of one bald-spot count (M.6 polish).</summary>
    public struct BaldSpotCount
    {
        /// <summary>Cells whose damage is above the bald threshold.</summary>
        public int BaldCells;
        /// <summary>4-connected clusters of bald cells — what the player sees as spots.</summary>
        public int Spots;
    }

    /// <summary>
    /// Counts bald cells and bald spots on the CPU grid (M.6 polish, player
    /// repair progress). "Bald" uses the same rule as the divot fork's reseed
    /// test: damage strictly above the threshold. Pure and allocation-free
    /// after the first call (scratch buffers are reused); one linear pass to
    /// copy flags plus a flood fill that only visits bald cells.
    /// </summary>
    public sealed class BaldSpotCounter
    {
        private byte[] _flags = new byte[0];
        private int[] _stack = new int[0];

        public BaldSpotCount Count(NativeArray<CellState> cells, int width, int height, int baldAboveDamage)
        {
            int n = width * height;
            if (_flags.Length < n)
            {
                _flags = new byte[n];
                _stack = new int[n];
            }

            var result = new BaldSpotCount();
            for (int i = 0; i < n; i++)
            {
                bool bald = cells[i].Damage > baldAboveDamage;
                _flags[i] = bald ? (byte)1 : (byte)0;
                if (bald)
                {
                    result.BaldCells++;
                }
            }
            if (result.BaldCells == 0)
            {
                return result;
            }

            for (int start = 0; start < n; start++)
            {
                if (_flags[start] != 1)
                {
                    continue;
                }
                result.Spots++;
                int top = 0;
                _stack[top++] = start;
                _flags[start] = 2; // visited
                while (top > 0)
                {
                    int i = _stack[--top];
                    int x = i % width;
                    int y = i / width;
                    if (x > 0 && _flags[i - 1] == 1) { _flags[i - 1] = 2; _stack[top++] = i - 1; }
                    if (x < width - 1 && _flags[i + 1] == 1) { _flags[i + 1] = 2; _stack[top++] = i + 1; }
                    if (y > 0 && _flags[i - width] == 1) { _flags[i - width] = 2; _stack[top++] = i - width; }
                    if (y < height - 1 && _flags[i + width] == 1) { _flags[i + width] = 2; _stack[top++] = i + width; }
                }
            }
            return result;
        }
    }
}
