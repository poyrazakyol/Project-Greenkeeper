using Greenkeeper.Core;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using NUnit.Framework;
using UnityEditor;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// Asset contract for the M.4 inspection data: the two shipped league
    /// standards carry the TDD §5.3 / GDD §1.5 table values, Tier 2 is
    /// stricter than Tier 1 on every tolerance, and every item has a
    /// definition with non-empty comment pools.
    /// </summary>
    public class LeagueStandardAssetTests
    {
        private static LeagueStandardSO Load(string path)
        {
            var league = AssetDatabase.LoadAssetAtPath<LeagueStandardSO>(path);
            Assert.IsNotNull(league, $"League asset missing at {path}.");
            return league;
        }

        [Test]
        public void Tier1_MatchesTddTable()
        {
            LeagueStandardSO t1 = Load(StadiumSceneBuilder.LeagueTier1Path);
            Assert.That(t1.tier, Is.EqualTo(1));
            Assert.That(t1.grassHeightMinMm, Is.EqualTo(25f));
            // M.10d: 50 ±10 → 45 ±5, so an unmown pitch (52 mm) no longer earns the band.
            Assert.That(t1.grassHeightMaxMm, Is.EqualTo(45f));
            Assert.That(t1.grassHeightToleranceMm, Is.EqualTo(5f));
            Assert.That(t1.lineDeviationMaxCm, Is.EqualTo(5f));
        }

        [Test]
        public void Tier2_MatchesTddTable()
        {
            LeagueStandardSO t2 = Load(StadiumSceneBuilder.LeagueTier2Path);
            Assert.That(t2.tier, Is.EqualTo(2));
            Assert.That(t2.grassHeightMinMm, Is.EqualTo(20f));
            Assert.That(t2.grassHeightMaxMm, Is.EqualTo(35f));
            Assert.That(t2.grassHeightToleranceMm, Is.EqualTo(5f));
            Assert.That(t2.lineDeviationMaxCm, Is.EqualTo(3f));
        }

        [Test]
        public void Tier2_IsStricterThanTier1_OnEveryTolerance()
        {
            LeagueStandardSO t1 = Load(StadiumSceneBuilder.LeagueTier1Path);
            LeagueStandardSO t2 = Load(StadiumSceneBuilder.LeagueTier2Path);

            Assert.That(t2.grassHeightMaxMm - t2.grassHeightMinMm, Is.LessThan(t1.grassHeightMaxMm - t1.grassHeightMinMm), "band width");
            Assert.That(t2.grassHeightToleranceMm, Is.LessThanOrEqualTo(t1.grassHeightToleranceMm), "height tolerance");
            Assert.That(t2.idealHeightMaxMm - t2.idealHeightMinMm, Is.LessThan(t1.idealHeightMaxMm - t1.idealHeightMinMm), "ideal window width");
            Assert.That(t2.lineDeviationMaxCm, Is.LessThan(t1.lineDeviationMaxCm), "line deviation");
            Assert.That(t2.lineCoverageFullCredit, Is.GreaterThan(t1.lineCoverageFullCredit), "line coverage credit");
            Assert.That(t2.lineFreshPaintFullCredit, Is.GreaterThan(t1.lineFreshPaintFullCredit), "paint freshness");
            Assert.That(t2.moistureTargetMax - t2.moistureTargetMin, Is.LessThan(t1.moistureTargetMax - t1.moistureTargetMin), "moisture range");
            Assert.That(t2.moistureTolerance, Is.LessThan(t1.moistureTolerance), "moisture tolerance");
            Assert.That(t2.damageCellThreshold, Is.LessThan(t1.damageCellThreshold), "damage threshold");
            Assert.That(t2.damagedRatioForZero, Is.LessThan(t1.damagedRatioForZero), "damaged ratio");
        }

        [Test]
        public void DefaultCut_LiesInTheAmateurBand_AndWindowsLieInTheirBands()
        {
            // M.10d: the default step is the first safe cut of the long starting
            // grass (one-third rule), inside the amateur league's band.
            var mower = AssetDatabase.LoadAssetAtPath<Greenkeeper.Tools.ToolDefinitionSO>(StadiumSceneBuilder.MowerDefinitionAssetPath);
            Assert.IsNotNull(mower);
            float cut = mower.cutHeightStepsMm[mower.defaultStepIndex];
            LeagueStandardSO amateur = Load(StadiumSceneBuilder.LeagueTier1Path);
            Assert.That(cut, Is.InRange(amateur.grassHeightMinMm, amateur.grassHeightMaxMm));
            foreach (string path in new[] { StadiumSceneBuilder.LeagueTier1Path, StadiumSceneBuilder.LeagueTier2Path })
            {
                LeagueStandardSO league = Load(path);
                Assert.That(league.idealHeightMinMm, Is.GreaterThanOrEqualTo(league.grassHeightMinMm), path + " window inside band");
                Assert.That(league.idealHeightMaxMm, Is.LessThanOrEqualTo(league.grassHeightMaxMm), path + " window inside band");
                Assert.That(league.areaFullShare, Is.GreaterThan(league.areaKneeShare), path + " A+ share above the A share");
            }
        }

        [Test]
        public void Leagues_HavePositiveWeights_AndOrderedGrades()
        {
            foreach (string path in new[] { StadiumSceneBuilder.LeagueTier1Path, StadiumSceneBuilder.LeagueTier2Path })
            {
                LeagueStandardSO l = Load(path);
                Assert.That(l.weightGrassHeight + l.weightLines + l.weightMoisture + l.weightDamage, Is.GreaterThan(0f));
                Assert.That(l.gradeAPlus, Is.GreaterThan(l.gradeA));
                Assert.That(l.gradeA, Is.GreaterThan(l.gradeB));
                Assert.That(l.gradeB, Is.GreaterThan(l.gradeC));
                Assert.That(l.gradeC, Is.GreaterThan(l.gradeD));
                Assert.That(string.IsNullOrEmpty(l.leagueName), Is.False);
            }
        }

        [Test]
        public void EveryItemKind_HasADefinitionWithCommentPools()
        {
            for (int k = 0; k < PitchInspection.ItemCount; k++)
            {
                var kind = (InspectionItemKind)k;
                var item = AssetDatabase.LoadAssetAtPath<InspectionItemSO>(StadiumSceneBuilder.InspectionItemPath(kind));
                Assert.IsNotNull(item, $"Inspection item asset missing for {kind}.");
                Assert.That(item.kind, Is.EqualTo(kind));
                Assert.That(string.IsNullOrEmpty(item.displayName), Is.False);
                Assert.That(item.goodLines.Length, Is.GreaterThan(0), $"{kind} good pool");
                Assert.That(item.okLines.Length, Is.GreaterThan(0), $"{kind} ok pool");
                Assert.That(item.badLines.Length, Is.GreaterThan(0), $"{kind} bad pool");
            }
            var lines = AssetDatabase.LoadAssetAtPath<InspectionItemSO>(
                StadiumSceneBuilder.InspectionItemPath(InspectionItemKind.Lines));
            Assert.That(lines.absentLines.Length, Is.GreaterThan(0), "Lines need a 'no lines at all' pool.");
        }

        /// <summary>The shipped assets carry the builder's seed text (re-seeded in M.4 review).</summary>
        [Test]
        public void ItemAssets_MatchTheCommentSeed()
        {
            for (int k = 0; k < PitchInspection.ItemCount; k++)
            {
                var kind = (InspectionItemKind)k;
                var asset = AssetDatabase.LoadAssetAtPath<InspectionItemSO>(StadiumSceneBuilder.InspectionItemPath(kind));
                var seed = UnityEngine.ScriptableObject.CreateInstance<InspectionItemSO>();
                try
                {
                    StadiumSceneBuilder.ApplyCommentSeed(seed, kind);
                    Assert.That(asset.displayName, Is.EqualTo(seed.displayName));
                    Assert.That(asset.goodLines, Is.EqualTo(seed.goodLines), $"{kind} good");
                    Assert.That(asset.okLines, Is.EqualTo(seed.okLines), $"{kind} ok");
                    Assert.That(asset.badLines, Is.EqualTo(seed.badLines), $"{kind} bad");
                    Assert.That(asset.absentLines, Is.EqualTo(seed.absentLines), $"{kind} absent");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(seed);
                }
            }
        }

        [Test]
        public void ReportCardUiAssets_LiveUnderTheUiFolder()
        {
            Assert.That(StadiumSceneBuilder.PanelSettingsPath, Does.StartWith("Assets/_Project/UI/"));
            Assert.That(StadiumSceneBuilder.ReportCardUxmlPath, Does.StartWith("Assets/_Project/UI/"));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>(StadiumSceneBuilder.ReportCardUxmlPath));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.ThemeStyleSheet>(StadiumSceneBuilder.ThemePath));
        }
    }
}
