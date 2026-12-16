using Greenkeeper.Pitch;
using NUnit.Framework;
using Unity.Collections;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.6 polish: bald cells / bald spots for the player repair progress line.
    /// Bald = damage strictly above the threshold (same rule as the fork's
    /// reseed test); spots are 4-connected clusters.
    /// </summary>
    public class BaldSpotCounterTests
    {
        private const int W = 12;
        private const int H = 8;

        private static NativeArray<CellState> Grid()
        {
            return new NativeArray<CellState>(W * H, Allocator.Temp);
        }

        private static void Damage(NativeArray<CellState> cells, int x, int y, byte damage)
        {
            CellState c = cells[y * W + x];
            c.Damage = damage;
            cells[y * W + x] = c;
        }

        [Test]
        public void CleanPitch_HasNoSpots()
        {
            using NativeArray<CellState> cells = Grid();
            BaldSpotCount count = new BaldSpotCounter().Count(cells, W, H, 50);
            Assert.AreEqual(0, count.BaldCells);
            Assert.AreEqual(0, count.Spots);
        }

        [Test]
        public void ThresholdIsStrict_WornCellsAreNotBald()
        {
            using NativeArray<CellState> cells = Grid();
            Damage(cells, 1, 1, 50); // at the threshold: worn, not bald
            Damage(cells, 3, 3, 49);
            Damage(cells, 5, 5, 51);
            BaldSpotCount count = new BaldSpotCounter().Count(cells, W, H, 50);
            Assert.AreEqual(1, count.BaldCells);
            Assert.AreEqual(1, count.Spots);
        }

        [Test]
        public void Clusters_AreFourConnected()
        {
            using NativeArray<CellState> cells = Grid();
            // Spot A: an L of 4 cells.
            Damage(cells, 1, 1, 90);
            Damage(cells, 2, 1, 90);
            Damage(cells, 3, 1, 90);
            Damage(cells, 3, 2, 90);
            // Spot B: diagonal neighbour of A only → separate.
            Damage(cells, 4, 3, 90);
            // Spot C: touching the grid edges (wrap must not join it to anything).
            Damage(cells, W - 1, 0, 90);
            Damage(cells, 0, 1 + 1, 90); // left edge, row 2 — not adjacent to (W-1, 1)
            BaldSpotCount count = new BaldSpotCounter().Count(cells, W, H, 50);
            Assert.AreEqual(7, count.BaldCells);
            Assert.AreEqual(4, count.Spots);
        }

        [Test]
        public void RowWrap_DoesNotJoinSpots()
        {
            using NativeArray<CellState> cells = Grid();
            Damage(cells, W - 1, 2, 90); // last cell of row 2
            Damage(cells, 0, 3, 90);     // first cell of row 3 — next in memory
            BaldSpotCount count = new BaldSpotCounter().Count(cells, W, H, 50);
            Assert.AreEqual(2, count.Spots);
        }

        [Test]
        public void CounterIsReusable_AndDoesNotMutateTheGrid()
        {
            using NativeArray<CellState> cells = Grid();
            Damage(cells, 2, 2, 80);
            Damage(cells, 2, 3, 80);
            var counter = new BaldSpotCounter();
            BaldSpotCount first = counter.Count(cells, W, H, 50);
            BaldSpotCount second = counter.Count(cells, W, H, 50);
            Assert.AreEqual(first.Spots, second.Spots);
            Assert.AreEqual(1, second.Spots);
            Assert.AreEqual(80, cells[3 * W + 2].Damage);

            Damage(cells, 2, 2, 0);
            Damage(cells, 2, 3, 0);
            Assert.AreEqual(0, counter.Count(cells, W, H, 50).Spots, "Repaired spot leaves the count.");
        }
    }
}
