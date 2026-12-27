using Greenkeeper.Pitch;
using NUnit.Framework;
using Unity.Mathematics;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// Re-laid turf picture (M.10a): the mask follows the regrowth counters, and
    /// the seeded height under a patch is that of the turf around it.
    /// </summary>
    public class FreshTurfMapTests
    {
        private const int Width = 9;
        private const int Height = 7;

        private static CellState[] Field(float heightMm)
        {
            var cells = new CellState[Width * Height];
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i].GrassHeightMm = (half)heightMm;
            }
            return cells;
        }

        private static void Relay(CellState[] cells, int x, int y, float heightMm, byte nights)
        {
            cells[y * Width + x].GrassHeightMm = (half)heightMm;
            cells[y * Width + x].RegrowthNights = nights;
        }

        [Test]
        public void Mask_MarksOnlyRelaidCells_WithTheirAge()
        {
            CellState[] cells = Field(52f);
            Relay(cells, 4, 3, 15f, 4);
            var rg = new byte[cells.Length * 4];
            FreshTurfMap.WriteMask(cells, rg);

            int patch = 3 * Width + 4;
            for (int i = 0; i < cells.Length; i++)
            {
                Assert.That(rg[i * 4], Is.EqualTo(i == patch ? 255 : 0));
                Assert.That(rg[i * 4 + 1], Is.EqualTo(i == patch ? 4 * 255 / FreshTurfMap.MaxNights : 0));
                // Own height for the pitch view (M.10b): 15 mm, not the turf around it.
                Assert.That(rg[i * 4 + 2], Is.EqualTo(i == patch ? 64 : 255));
            }
        }

        [Test]
        public void SurroundingHeight_FillsAWidePatch_FromTheTurfAroundIt()
        {
            CellState[] cells = Field(52f);
            for (int y = 2; y <= 4; y++)
            {
                for (int x = 3; x <= 5; x++)
                {
                    Relay(cells, x, y, 15f, 3);
                }
            }

            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    Assert.That(FreshTurfMap.SurroundingHeightMm(cells, Width, Height, x, y), Is.EqualTo(52f).Within(0.01f));
                }
            }
            Assert.That((float)cells[3 * Width + 4].GrassHeightMm, Is.EqualTo(15f), "The rule data is only read.");
        }

        [Test]
        public void SurroundingHeight_LeavesOtherTurf_AndTallerPatchesAlone()
        {
            CellState[] cells = Field(12f);
            cells[0].GrassHeightMm = (half)25f;
            Relay(cells, 4, 3, 15f, 2);
            Assert.That(FreshTurfMap.SurroundingHeightMm(cells, Width, Height, 0, 0), Is.EqualTo(25f).Within(0.01f));
            Assert.That(FreshTurfMap.SurroundingHeightMm(cells, Width, Height, 4, 3), Is.EqualTo(15f).Within(0.01f));
        }
    }
}
