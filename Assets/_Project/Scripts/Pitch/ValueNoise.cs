using Unity.Mathematics;

namespace Greenkeeper.Pitch
{
    /// <summary>Smooth seeded 2D noise for broad pitch maps (starting moisture, drainage). Pure and deterministic.</summary>
    public static class ValueNoise
    {
        /// <summary>Value in [-1, 1]; one feature per unit of <paramref name="x"/> / <paramref name="y"/>.</summary>
        public static float Signed(float x, float y, uint seed)
        {
            int x0 = (int)math.floor(x);
            int y0 = (int)math.floor(y);
            float tx = Smooth(x - x0);
            float ty = Smooth(y - y0);
            float a = math.lerp(Lattice(x0, y0, seed), Lattice(x0 + 1, y0, seed), tx);
            float b = math.lerp(Lattice(x0, y0 + 1, seed), Lattice(x0 + 1, y0 + 1, seed), tx);
            return math.lerp(a, b, ty);
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        private static float Lattice(int x, int y, uint seed)
        {
            uint h = math.hash(new int3(x, y, (int)seed));
            return (h & 0x00FFFFFFu) / 8388607.5f - 1f;
        }
    }
}
