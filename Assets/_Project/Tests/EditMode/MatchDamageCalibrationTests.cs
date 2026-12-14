using Greenkeeper.Core;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// Pins the SHIPPED match damage profile against the Tier 1 inspection
    /// (M.5a). Repair arrives with M.6, so damage only accumulates until then;
    /// these scenarios keep that from locking the player out:
    ///   one match on a prepared pitch → ~2–6 % damaged, damage item ≥ 65,
    ///     and a pitch perfect otherwise still grades A or better;
    ///   three unrepaired matches → damage item never improves, gets worse
    ///     after the second, and a perfect-otherwise pitch still reaches B;
    ///   wet or unmowed pitches take more damage than the prepared one.
    /// </summary>
    public class MatchDamageCalibrationTests
    {
        private const string StadiumPath = "Assets/_Project/Data/Stadium_Default.asset";
        private const float CutHeightMm = 30f;

        private StadiumDefinitionSO _stadium;
        private MatchDamageProfileSO _profile;
        private InspectionStandard _tier1;

        [OneTimeSetUp]
        public void LoadAssets()
        {
            _stadium = AssetDatabase.LoadAssetAtPath<StadiumDefinitionSO>(StadiumPath);
            _profile = AssetDatabase.LoadAssetAtPath<MatchDamageProfileSO>(StadiumSceneBuilder.MatchDamageProfilePath);
            var league = AssetDatabase.LoadAssetAtPath<LeagueStandardSO>(StadiumSceneBuilder.LeagueTier1Path);
            Assert.IsNotNull(_stadium);
            Assert.IsNotNull(_profile, "Match damage profile asset missing — run the scene builder.");
            Assert.IsNotNull(league);
            _tier1 = league.ToStandard();
        }

        private PitchGrid NewPitch(bool mow, byte? moisture = null)
        {
            PitchGrid grid = PitchGrid.CreateCentered(_stadium, Allocator.Persistent);
            PitchGridInitializer.Initialize(grid, _stadium.ToInitParams());
            var cells = grid.Cells;
            for (int i = 0; i < cells.Length; i++)
            {
                CellState c = cells[i];
                if (mow && c.GrassHeightMm > CutHeightMm)
                {
                    c.GrassHeightMm = (Unity.Mathematics.half)CutHeightMm;
                }
                if (moisture.HasValue)
                {
                    c.Moisture = moisture.Value;
                }
                cells[i] = c;
            }
            return grid;
        }

        private float DamagedRatioAfterMatches(PitchGrid grid, bool[] mask, params int[] days)
        {
            foreach (int day in days)
            {
                MatchDamageGenerator.Apply(grid, mask, _profile.ToParams(_stadium),
                    MatchDamageGenerator.MatchSeed((uint)_stadium.initialStateSeed, day));
            }
            return PitchInspection.MeasureDamagedRatio(grid.Cells, mask, _tier1.DamageCellThreshold);
        }

        private float TotalWithOtherItemsPerfect(float damageScore)
        {
            var scores = new InspectionScores { GrassHeight = 100f, Lines = 100f, Moisture = 100f, Damage = damageScore };
            return PitchInspection.Combine(scores, _tier1);
        }

        private bool[] Mask(PitchGrid grid) =>
            PitchInspection.BuildPitchMask(grid, _stadium.pitchLengthM, _stadium.pitchWidthM);

        [Test]
        public void OneMatch_PreparedPitch_IsNoticeableButFair()
        {
            PitchGrid grid = NewPitch(mow: true);
            try
            {
                float ratio = DamagedRatioAfterMatches(grid, Mask(grid), 3);
                float score = PitchInspection.DamageScore(ratio, _tier1);
                float total = TotalWithOtherItemsPerfect(score);
                TestContext.WriteLine($"1 match: damaged {ratio * 100f:0.00} %, damage item {score:0.0}, total {total:0.0}");
                Assert.That(ratio, Is.InRange(0.02f, 0.06f));
                Assert.That(score, Is.GreaterThanOrEqualTo(65f));
                Assert.That(PitchInspection.GradeFor(total, _tier1), Is.LessThanOrEqualTo(InspectionGrade.A));
            }
            finally
            {
                grid.Dispose();
            }
        }

        [Test]
        public void ThreeUnrepairedMatches_GetWorse_ButBStaysReachable()
        {
            PitchGrid grid = NewPitch(mow: true);
            try
            {
                bool[] mask = Mask(grid);
                float previous = float.MaxValue;
                float[] scores = new float[3];
                int[] days = { 3, 6, 9 };
                for (int m = 0; m < days.Length; m++)
                {
                    float ratio = DamagedRatioAfterMatches(grid, mask, days[m]);
                    scores[m] = PitchInspection.DamageScore(ratio, _tier1);
                    float total = TotalWithOtherItemsPerfect(scores[m]);
                    TestContext.WriteLine($"after match {m + 1}: damaged {ratio * 100f:0.00} %, item {scores[m]:0.0}, total {total:0.0}");
                    Assert.That(scores[m], Is.LessThanOrEqualTo(previous + 1e-3f));
                    Assert.That(PitchInspection.GradeFor(total, _tier1), Is.LessThanOrEqualTo(InspectionGrade.B));
                    previous = scores[m];
                }
                Assert.That(scores[1], Is.LessThan(scores[0]), "the second match must visibly worsen an unrepaired pitch");
            }
            finally
            {
                grid.Dispose();
            }
        }

        [Test]
        public void WetOrUnmowedPitch_TakesMoreDamageThanPrepared()
        {
            PitchGrid prepared = NewPitch(mow: true);
            PitchGrid wet = NewPitch(mow: true, moisture: 88);
            PitchGrid unmowed = NewPitch(mow: false);
            try
            {
                float p = DamagedRatioAfterMatches(prepared, Mask(prepared), 3);
                float w = DamagedRatioAfterMatches(wet, Mask(wet), 3);
                float u = DamagedRatioAfterMatches(unmowed, Mask(unmowed), 3);
                TestContext.WriteLine($"prepared {p * 100f:0.00} % · wet {w * 100f:0.00} % · unmowed {u * 100f:0.00} %");
                Assert.That(w, Is.GreaterThan(p * 1.3f));
                Assert.That(u, Is.GreaterThan(p * 1.15f));
            }
            finally
            {
                prepared.Dispose();
                wet.Dispose();
                unmowed.Dispose();
            }
        }
    }
}
