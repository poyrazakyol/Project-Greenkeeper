using Greenkeeper.Pitch;
using NUnit.Framework;
using Unity.Collections;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// Neglect erosion (M.6, TDD §3.4): seeded and deterministic; damage only
    /// rises and health only falls; isolated sub-threshold damage stays put;
    /// all-zero parameters are a no-op; values clamp at 0/100.
    /// </summary>
    public class NeglectErosionTests
    {
        private const int W = 9;
        private const int H = 7;

        private static ErosionParams Params() => new ErosionParams
        {
            MinDamage = 30,
            DamagePerNight = 2f,
            SpreadFraction = 0.08f,
            SpreadJitter = 0.5f,
            HealthLossAtFullDamage = 6f
        };

        /// <summary>Clean 70-health field with a few damaged spots.</summary>
        private static NativeArray<CellState> Field()
        {
            var cells = new NativeArray<CellState>(W * H, Allocator.Temp);
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = new CellState { Health = 70, Damage = 0 };
            }
            Set(cells, 2, 2, 80);  // divot
            Set(cells, 3, 2, 60);  // divot neighbour
            Set(cells, 6, 4, 45);  // worn
            Set(cells, 7, 1, 20);  // light wear, below threshold, isolated
            return cells;
        }

        private static void Set(NativeArray<CellState> cells, int x, int y, byte damage)
        {
            CellState c = cells[y * W + x];
            c.Damage = damage;
            cells[y * W + x] = c;
        }

        private static int Sum(NativeArray<CellState> cells)
        {
            int s = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                s += cells[i].Damage;
            }
            return s;
        }

        [Test]
        public void Apply_IsDeterministic_AndSeedChangesSpread()
        {
            using NativeArray<CellState> a = Field();
            using NativeArray<CellState> b = Field();
            using NativeArray<CellState> c = Field();

            ErosionReport ra = PitchNeglectErosion.Apply(a, W, H, Params(), 42u);
            ErosionReport rb = PitchNeglectErosion.Apply(b, W, H, Params(), 42u);
            PitchNeglectErosion.Apply(c, W, H, Params(), 9001u);

            bool anyDifferent = false;
            for (int i = 0; i < a.Length; i++)
            {
                Assert.That(a[i].Damage, Is.EqualTo(b[i].Damage), "Same grid + seed must be identical.");
                Assert.That(a[i].Health, Is.EqualTo(b[i].Health));
                anyDifferent |= a[i].Damage != c[i].Damage;
            }
            Assert.That(ra.AddedDamage, Is.EqualTo(rb.AddedDamage));
            Assert.That(anyDifferent, Is.True, "A different seed must change the spread jitter.");
        }

        [Test]
        public void Apply_DamageNeverFalls_HealthNeverRises()
        {
            using NativeArray<CellState> cells = Field();
            for (int night = 0; night < 10; night++)
            {
                var before = new CellState[cells.Length];
                cells.CopyTo(before);
                PitchNeglectErosion.Apply(cells, W, H, Params(), (uint)(night + 1));
                for (int i = 0; i < cells.Length; i++)
                {
                    Assert.That(cells[i].Damage, Is.GreaterThanOrEqualTo(before[i].Damage));
                    Assert.That(cells[i].Health, Is.LessThanOrEqualTo(before[i].Health));
                }
            }
        }

        [Test]
        public void Apply_MoreNights_NeverLessTotalDamage()
        {
            using NativeArray<CellState> cells = Field();
            int previous = Sum(cells);
            for (int night = 0; night < 8; night++)
            {
                PitchNeglectErosion.Apply(cells, W, H, Params(), (uint)(night + 1));
                int now = Sum(cells);
                Assert.That(now, Is.GreaterThan(previous), "Unrepaired damage must keep growing night after night.");
                previous = now;
            }
        }

        [Test]
        public void Apply_ErodesAndSpreads_AroundDamage_Only()
        {
            using NativeArray<CellState> cells = Field();
            ErosionReport report = PitchNeglectErosion.Apply(cells, W, H, Params(), 7u);

            Assert.That(cells[2 * W + 2].Damage, Is.GreaterThan(80), "A divot grows.");
            Assert.That(cells[2 * W + 1].Damage, Is.GreaterThan(0), "Its clean neighbour takes spread.");
            Assert.That(cells[1 * W + 7].Damage, Is.EqualTo(20), "Isolated light wear below the threshold does not erode.");
            Assert.That(cells[1 * W + 7].Health, Is.EqualTo(70));
            Assert.That(cells[5 * W + 0].Damage, Is.EqualTo(0), "A far clean cell stays clean.");
            Assert.That(report.ErodedCellCount, Is.EqualTo(3), "Three cells at/above the threshold eroded.");
            Assert.That(report.SpreadCellCount, Is.GreaterThan(0));
        }

        [Test]
        public void Apply_HigherDamage_LosesAtLeastAsMuchHealth()
        {
            using NativeArray<CellState> cells = Field();
            PitchNeglectErosion.Apply(cells, W, H, Params(), 3u);
            int lossDivot = 70 - cells[2 * W + 2].Health;   // damage 80
            int lossWorn = 70 - cells[4 * W + 6].Health;    // damage 45
            Assert.That(lossDivot, Is.GreaterThan(0));
            Assert.That(lossDivot, Is.GreaterThanOrEqualTo(lossWorn));
        }

        [Test]
        public void Apply_ZeroParams_IsNoOp()
        {
            using NativeArray<CellState> cells = Field();
            var before = new CellState[cells.Length];
            cells.CopyTo(before);

            ErosionReport report = PitchNeglectErosion.Apply(cells, W, H, default, 1u);

            for (int i = 0; i < cells.Length; i++)
            {
                Assert.That(cells[i].Damage, Is.EqualTo(before[i].Damage));
                Assert.That(cells[i].Health, Is.EqualTo(before[i].Health));
            }
            Assert.That(report.AddedDamage, Is.EqualTo(0));
        }

        [Test]
        public void Apply_ClampsAt100And0()
        {
            var cells = new NativeArray<CellState>(W * H, Allocator.Temp);
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = new CellState { Health = 2, Damage = 99 };
            }
            var harsh = new ErosionParams
            {
                MinDamage = 30, DamagePerNight = 50f, SpreadFraction = 0.5f, SpreadJitter = 0f, HealthLossAtFullDamage = 50f
            };
            PitchNeglectErosion.Apply(cells, W, H, harsh, 1u);
            for (int i = 0; i < cells.Length; i++)
            {
                Assert.That(cells[i].Damage, Is.EqualTo(100));
                Assert.That(cells[i].Health, Is.EqualTo(0));
            }
            cells.Dispose();
        }
    }
}
