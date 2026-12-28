using System.Collections.Generic;
using Greenkeeper.Core;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// Pins the SHIPPED repair + erosion tuning against the Tier 1 inspection
    /// (M.6), on the real assets:
    ///   one typical match is fully repairable in ≤ 180 s of fork time;
    ///   three matches with the nights between them (erosion + growth), then a
    ///     full repair → the damage item is back to ≥ 80;
    ///   an unrepaired pitch gets worse overnight, but one night never drops
    ///     the damage item to F.
    /// "Full repair" = the player fixes every in-pitch cell the inspector
    /// counts (Damage above the league threshold), aiming at the worst spot
    /// first and holding until the aimed cell is clean — walking time is not
    /// counted, only fork time.
    /// </summary>
    public class RepairCalibrationTests
    {
        private const string StadiumPath = "Assets/_Project/Data/Stadium_Default.asset";
        private const float CutHeightMm = 30f;
        private const float Dt = 1f / 60f;

        private StadiumDefinitionSO _stadium;
        private MatchDamageProfileSO _matchProfile;
        private GrassGrowthProfileSO _growth;
        private RepairToolDefinitionSO _fork;
        private InspectionStandard _tier1;

        [OneTimeSetUp]
        public void LoadAssets()
        {
            _stadium = AssetDatabase.LoadAssetAtPath<StadiumDefinitionSO>(StadiumPath);
            _matchProfile = AssetDatabase.LoadAssetAtPath<MatchDamageProfileSO>(StadiumSceneBuilder.MatchDamageProfilePath);
            _growth = AssetDatabase.LoadAssetAtPath<GrassGrowthProfileSO>(StadiumSceneBuilder.GrowthProfileAssetPath);
            _fork = AssetDatabase.LoadAssetAtPath<RepairToolDefinitionSO>(StadiumSceneBuilder.RepairDefinitionPath);
            var league = AssetDatabase.LoadAssetAtPath<LeagueStandardSO>(StadiumSceneBuilder.LeagueTier1Path);
            Assert.IsNotNull(_stadium);
            Assert.IsNotNull(_matchProfile);
            Assert.IsNotNull(_growth);
            Assert.IsNotNull(_fork, "Divot fork asset missing — run the scene builder.");
            Assert.IsNotNull(league);
            _tier1 = league.ToStandard();
        }

        private PitchGrid NewPreparedPitch()
        {
            PitchGrid grid = PitchGrid.CreateCentered(_stadium, Allocator.Persistent);
            PitchGridInitializer.Initialize(grid, _stadium.ToInitParams());
            var cells = grid.Cells;
            for (int i = 0; i < cells.Length; i++)
            {
                CellState c = cells[i];
                if (c.GrassHeightMm > CutHeightMm)
                {
                    c.GrassHeightMm = (Unity.Mathematics.half)CutHeightMm;
                }
                cells[i] = c;
            }
            return grid;
        }

        private bool[] Mask(PitchGrid grid) =>
            PitchInspection.BuildPitchMask(grid, _stadium.pitchLengthM, _stadium.pitchWidthM);

        private void PlayMatch(PitchGrid grid, bool[] mask, int day)
        {
            MatchDamageGenerator.Apply(grid, mask, _matchProfile.ToParams(_stadium),
                MatchDamageGenerator.MatchSeed((uint)_stadium.initialStateSeed, day));
        }

        /// <summary>The day-end step 1 the pipeline runs: erosion, then growth.</summary>
        private ErosionReport Night(PitchGrid grid, int day)
        {
            uint seed = (uint)(day * 7919 + 17);
            ErosionReport report = PitchNeglectErosion.Apply(grid.Cells, grid.Width, grid.Height,
                _growth.ToErosionParams(), seed ^ 0x7F4A7C15u);
            PitchDayEndSimulation.Run(grid.Cells, _growth.ToParams(), seed);
            return report;
        }

        private float DamageItem(PitchGrid grid, bool[] mask)
        {
            float ratio = PitchInspection.MeasureDamagedRatio(grid.Cells, mask, _tier1);
            return PitchInspection.DamageScore(ratio, _tier1);
        }

        private static int TotalDamage(PitchGrid grid, bool[] mask)
        {
            int sum = 0;
            for (int i = 0; i < grid.CellCount; i++)
            {
                if (mask[i])
                {
                    sum += grid.Cells[i].Damage;
                }
            }
            return sum;
        }

        /// <summary>
        /// Simulated thorough player: worst counted cell first, hold the fork
        /// on it until it is clean, repeat. Returns fork seconds.
        /// </summary>
        private float RepairEverythingCounted(PitchGrid grid, bool[] mask, out int aims)
        {
            var tool = new RepairTool(_fork);
            int threshold = _tier1.DamageCellThreshold;
            int frames = 0;
            aims = 0;
            while (true)
            {
                int worst = -1;
                int worstDamage = threshold;
                for (int i = 0; i < grid.CellCount; i++)
                {
                    if (mask[i] && grid.Cells[i].Damage > worstDamage)
                    {
                        worstDamage = grid.Cells[i].Damage;
                        worst = i;
                    }
                }
                if (worst < 0)
                {
                    break;
                }

                // A player aims at the middle of the bald spot they see, not at
                // its worst cell: damage-weighted centroid of the counted
                // cells around the worst one (±2 cells ≈ one divot).
                aims++;
                Vector3 target = SpotCentre(grid, mask, worst, threshold);
                var origin = new Vector3(target.x, 1.6f, target.z);
                var ctx = new ToolContext(origin, Vector3.forward, new Ray(origin, Vector3.down), grid, _ => { });
                grid.TryWorldToCell(target, out int ax, out int ay);
                int aimIndex = grid.IndexOf(ax, ay);
                int guard = 0;
                while ((grid.Cells[aimIndex].Damage > 0 || grid.Cells[worst].Damage > threshold) && guard++ < 1200)
                {
                    tool.OnUseHeld(ctx, Dt);
                    frames++;
                }
                tool.OnUseReleased(ctx);
                Assert.That(grid.Cells[worst].Damage, Is.LessThanOrEqualTo(threshold), "Holding on a spot must clean it.");
            }
            return frames * Dt;
        }

        private static Vector3 SpotCentre(PitchGrid grid, bool[] mask, int worst, int threshold)
        {
            int wx = worst % grid.Width;
            int wy = worst / grid.Width;
            double sx = 0, sz = 0, sw = 0;
            for (int y = Mathf.Max(0, wy - 2); y <= Mathf.Min(grid.Height - 1, wy + 2); y++)
            {
                for (int x = Mathf.Max(0, wx - 2); x <= Mathf.Min(grid.Width - 1, wx + 2); x++)
                {
                    int i = grid.IndexOf(x, y);
                    int d = grid.Cells[i].Damage;
                    if (!mask[i] || d <= threshold)
                    {
                        continue;
                    }
                    Vector3 c = grid.CellToWorldCenter(x, y);
                    sx += c.x * d;
                    sz += c.z * d;
                    sw += d;
                }
            }
            return sw > 0 ? new Vector3((float)(sx / sw), 0f, (float)(sz / sw)) : grid.CellToWorldCenter(wx, wy);
        }

        [Test]
        public void OneMatch_FullRepair_TakesAtMostThreeMinutes()
        {
            PitchGrid grid = NewPreparedPitch();
            try
            {
                bool[] mask = Mask(grid);
                PlayMatch(grid, mask, 3);
                float before = DamageItem(grid, mask);
                float seconds = RepairEverythingCounted(grid, mask, out int aims);
                float after = DamageItem(grid, mask);
                string line = $"[M.6 calibration] 1 match: damage item {before:0.0} → {after:0.0}; full repair {seconds:0.0} s of fork time, {aims} aims ({seconds / Mathf.Max(1, aims):0.00} s each)";
                TestContext.WriteLine(line);
                Debug.Log(line);
                Assert.That(seconds, Is.LessThanOrEqualTo(180f), "A typical match must be fully repairable in ≤ 3 minutes of fork time. " + line);
                Assert.That(after, Is.EqualTo(100f).Within(0.01f));
            }
            finally
            {
                grid.Dispose();
            }
        }

        [Test]
        public void ThreeMatchesWithNights_ThenFullRepair_DamageItemBackToAtLeast80()
        {
            PitchGrid grid = NewPreparedPitch();
            try
            {
                bool[] mask = Mask(grid);
                int[] matchDays = { 3, 6, 9 };
                foreach (int day in matchDays)
                {
                    PlayMatch(grid, mask, day);
                    if (day != 9)
                    {
                        for (int night = 0; night < 3; night++)
                        {
                            Night(grid, day + night);
                        }
                    }
                }
                float unrepaired = DamageItem(grid, mask);
                float seconds = RepairEverythingCounted(grid, mask, out int aims);
                float repaired = DamageItem(grid, mask);
                string line = $"[M.6 calibration] 3 matches + nights, unrepaired: damage item {unrepaired:0.0}; after full repair {repaired:0.0} ({seconds:0.0} s, {aims} aims)";
                TestContext.WriteLine(line);
                Debug.Log(line);
                Assert.That(repaired, Is.GreaterThanOrEqualTo(80f));
            }
            finally
            {
                grid.Dispose();
            }
        }

        private static bool[] CellsFrom(PitchGrid grid, bool[] mask, int damage)
        {
            var result = new bool[mask.Length];
            for (int i = 0; i < mask.Length; i++)
            {
                result[i] = mask[i] && grid.Cells[i].Damage >= damage;
            }
            return result;
        }

        [Test]
        public void UnrepairedPitch_WorsensOvernight_ButOneNightIsNeverF()
        {
            PitchGrid grid = NewPreparedPitch();
            try
            {
                bool[] mask = Mask(grid);
                PlayMatch(grid, mask, 3);
                float item0 = DamageItem(grid, mask);
                // M.10d: light wear grows out by itself; the divots are what neglect lets grow.
                int divot = _growth.erosionMinDamage;
                bool[] divots = CellsFrom(grid, mask, divot);
                int damage0 = TotalDamage(grid, divots);

                ErosionReport night1 = Night(grid, 3);
                float item1 = DamageItem(grid, mask);
                int damage1 = TotalDamage(grid, divots);
                string line = $"[M.6 calibration] after match: item {item0:0.0}, total damage {damage0}; night 1: item {item1:0.0} ({PitchInspection.GradeFor(item1, _tier1)}), total {damage1}, eroded {night1.ErodedCellCount}, spread {night1.SpreadCellCount}";
                TestContext.WriteLine(line);
                Debug.Log(line);

                Assert.That(damage1, Is.GreaterThan(damage0), "Neglect must show: unrepaired damage grows overnight.");
                Assert.That(item1, Is.LessThanOrEqualTo(item0 + 1e-3f));
                Assert.That(PitchInspection.GradeFor(item1, _tier1), Is.Not.EqualTo(InspectionGrade.F),
                    "One night of neglect must not fail the damage item.");

                var items = new List<string>();
                for (int n = 2; n <= 3; n++)
                {
                    Night(grid, 2 + n);
                    float item = DamageItem(grid, mask);
                    items.Add($"night {n}: {item:0.0} ({PitchInspection.GradeFor(item, _tier1)})");
                }
                string more = "[M.6 calibration] unrepaired " + string.Join(" · ", items);
                TestContext.WriteLine(more);
                Debug.Log(more);
            }
            finally
            {
                grid.Dispose();
            }
        }
    }
}
