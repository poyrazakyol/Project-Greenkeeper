using Greenkeeper.Core;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using Greenkeeper.UI;
using NUnit.Framework;
using UnityEditor;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.8.5b season end: the pure season log and rule, the calendar count
    /// that ends the season (also for saves that predate the log), the real
    /// contracts' season length, and the season card's text and colours.
    /// </summary>
    public class SeasonLedgerTests
    {
        private static SeasonMatchEntry Match(int day, int tier, float score, InspectionGrade grade, int income) =>
            new SeasonMatchEntry { Day = day, Tier = tier, Score = score, Grade = grade, Income = income };

        [Test]
        public void Ledger_AveragesBestAndIncome()
        {
            var ledger = new SeasonLedger();
            Assert.That(ledger.AverageScore, Is.EqualTo(0f));
            Assert.That(ledger.BestGrade, Is.EqualTo(InspectionGrade.F));
            ledger.RecordMatch(Match(2, 1, 87f, InspectionGrade.B, 1000));
            ledger.RecordMatch(Match(5, 1, 89f, InspectionGrade.A, 1250));
            ledger.RecordMatch(Match(7, 2, 71f, InspectionGrade.C, 1250));
            Assert.That(ledger.AverageScore, Is.EqualTo(247f / 3f).Within(1e-4f));
            Assert.That(ledger.BestGrade, Is.EqualTo(InspectionGrade.A));
            Assert.That(ledger.TotalIncome, Is.EqualTo(3500));
        }

        [Test]
        public void Ledger_CompletesOnce_ThenFreezes_AndTheCardIsPendingUntilShown()
        {
            var ledger = new SeasonLedger();
            ledger.RecordMatch(Match(2, 1, 80f, InspectionGrade.B, 1000));
            ledger.RecordPromotion(5);
            ledger.RecordPromotion(8); // only the first promotion counts
            Assert.That(ledger.PromotionDay, Is.EqualTo(5));

            Assert.That(ledger.Complete(13), Is.True);
            Assert.That(ledger.Complete(16), Is.False, "a season ends once");
            Assert.That(ledger.CompletedDay, Is.EqualTo(13));
            Assert.That(ledger.ScreenPending, Is.True);

            ledger.RecordMatch(Match(16, 2, 99f, InspectionGrade.APlus, 3750));
            Assert.That(ledger.Matches.Count, Is.EqualTo(1), "play after the season does not change the card");

            ledger.MarkScreenShown();
            Assert.That(ledger.ScreenPending, Is.False);
            Assert.That(ledger.Completed, Is.True);
        }

        [Test]
        public void Ledger_Restore_PendingOnlyWhenCompleted()
        {
            var ledger = new SeasonLedger();
            ledger.Restore(new[] { Match(2, 1, 80f, InspectionGrade.B, 1000) }, 5, false, 13, true, false);
            Assert.That(ledger.ScreenPending, Is.False);
            Assert.That(ledger.CompletedDay, Is.EqualTo(-1));
            ledger.Restore(null, -1, true, 13, true, true);
            Assert.That(ledger.Matches.Count, Is.EqualTo(0));
            Assert.That(ledger.ScreenPending, Is.True);
            Assert.That(ledger.PartialLog, Is.True);
        }

        [TestCase(true, 3, 2, false)]
        [TestCase(true, 3, 3, true)]
        [TestCase(true, 3, 5, true)]
        [TestCase(false, 3, 3, false)]
        [TestCase(true, 0, 9, false)]
        public void Rule_FinalContractAfterItsSeasonMatches(bool final, int endMatches, int played, bool complete)
        {
            Assert.That(SeasonRule.IsComplete(final, endMatches, played), Is.EqualTo(complete));
        }

        [TestCase(6, 0)]
        [TestCase(7, 1)]
        [TestCase(9, 1)]
        [TestCase(10, 2)]
        [TestCase(13, 3)]
        public void Calendar_MatchesPlayedThrough(int day, int played)
        {
            var contract = AssetDatabase.LoadAssetAtPath<ContractSO>(StadiumSceneBuilder.ContractTier2Path);
            ContractInfo info = contract.ToInfo(6, true); // accepted the morning after the day-5 promotion
            Assert.That(MatchCalendar.MatchesPlayedThrough(day, info), Is.EqualTo(played));
        }

        [Test]
        public void Contracts_OnlyTheFinalTierEndsTheSeason_OnDay13()
        {
            var t1 = AssetDatabase.LoadAssetAtPath<ContractSO>(StadiumSceneBuilder.ContractTier1Path);
            var t2 = AssetDatabase.LoadAssetAtPath<ContractSO>(StadiumSceneBuilder.ContractTier2Path);
            Assert.That(t1.seasonEndMatches, Is.EqualTo(0));
            Assert.That(t2.seasonEndMatches, Is.EqualTo(3));
            Assert.That(t2.nextContract, Is.Null);

            // T1: promotion after its 2nd match (days 2, 5) → T2 from day 6 → 3rd match.
            int promotionDay = MatchCalendar.FirstMatchDay(t1.ToInfo(1)) + (t1.promotionMatchesRequired - 1) * t1.calendar.matchIntervalDays;
            Assert.That(promotionDay, Is.EqualTo(5));
            ContractInfo t2Info = t2.ToInfo(promotionDay + 1, true);
            int lastDay = MatchCalendar.FirstMatchDay(t2Info) + (t2.seasonEndMatches - 1) * t2Info.MatchIntervalDays;
            Assert.That(lastDay, Is.EqualTo(13));
            Assert.That(SeasonRule.IsComplete(true, t2.seasonEndMatches, MatchCalendar.MatchesPlayedThrough(lastDay, t2Info)), Is.True);
            Assert.That(SeasonRule.IsComplete(true, t2.seasonEndMatches, MatchCalendar.MatchesPlayedThrough(lastDay - 1, t2Info)), Is.False);
        }

        [Test]
        public void SeasonGrade_UsesTheReportCardThresholds()
        {
            var t2 = AssetDatabase.LoadAssetAtPath<ContractSO>(StadiumSceneBuilder.ContractTier2Path);
            Assert.That(PitchInspection.GradeFor(88f, t2.league.ToStandard()), Is.EqualTo(InspectionGrade.A));
            Assert.That(PitchInspection.GradeFor(87.9f, t2.league.ToStandard()), Is.EqualTo(InspectionGrade.B));
        }

        [Test]
        public void CardText_TitleSubtitleScoreAndStats()
        {
            var s = new SeasonSummary
            {
                ClubName = "Kuzeyliman Belediyespor", LeagueName = "3. Lig", Tier = 2, LastDay = 13, PromotionDay = 5,
                Matches = new[] { Match(2, 1, 87f, InspectionGrade.B, 1000), Match(5, 1, 89f, InspectionGrade.A, 1250) },
                AverageScore = 88f, SeasonGrade = InspectionGrade.A, BestGrade = InspectionGrade.A, TotalIncome = 2250
            };
            Assert.That(SeasonCardText.Title, Is.EqualTo("SEZON TAMAMLANDI"));
            Assert.That(SeasonCardText.Subtitle(s), Is.EqualTo("Kuzeyliman Belediyespor · 3. Lig · Kademe 2"));
            Assert.That(SeasonCardText.Grade(s), Is.EqualTo("A"));
            Assert.That(SeasonCardText.Score(s), Is.EqualTo("88 / 100"));
            Assert.That(SeasonCardText.Stats(s), Is.EqualTo("2 maç · 13 gün · terfi 5. gün · en iyi not A"));
            Assert.That(SeasonCardText.MatchDay(s.Matches[0]), Is.EqualTo("Gün 2"));
            Assert.That(SeasonCardText.MatchTier(s.Matches[0]), Is.EqualTo("K1"));

            Assert.That(SeasonCardText.PhotoCaption(true, new SeasonPhoto { Day = 2 }, s),
                Is.EqualTo($"İLK MAÇ · GÜN 2 · 87 {InspectionGradeText.ToLabel(s.Matches[0].Grade)}"));
            Assert.That(SeasonCardText.PhotoCaption(false, new SeasonPhoto { Day = 99 }, s), Is.EqualTo("SON MAÇ · GÜN 99"));

            SeasonMatchEntry derby = Match(8, 2, 78.9f, InspectionGrade.C, 2000);
            derby.Derby = true;
            Assert.That(SeasonCardText.MatchDay(derby), Is.EqualTo("Gün 8 · derbi"), "why 78 is a C that day");
            Assert.That(SeasonCardText.MatchScore(derby), Is.EqualTo("78"));

            var empty = new SeasonSummary { LastDay = 13, PromotionDay = -1, Matches = new SeasonMatchEntry[0] };
            Assert.That(SeasonCardText.Grade(empty), Is.EqualTo("—"));
            Assert.That(SeasonCardText.Score(empty), Is.EqualTo("— / 100"));
            Assert.That(SeasonCardText.Stats(empty), Is.EqualTo("0 maç · 13 gün"));
        }

        /// <summary>No printed number may sit on the other side of a letter limit than its letter.</summary>
        [Test]
        public void PrintedPoints_AlwaysMatchTheLetter()
        {
            foreach (string path in new[] { StadiumSceneBuilder.LeagueTier1Path, StadiumSceneBuilder.LeagueTier2Path })
            {
                InspectionStandard s = AssetDatabase.LoadAssetAtPath<LeagueStandardSO>(path).ToStandard();
                foreach (InspectionStandard day in new[] { s, s.WithGradeOffset(4f) })
                {
                    for (int k = 0; k <= 10000; k++)
                    {
                        float score = k * 0.01f;
                        Assert.That(PitchInspection.GradeFor(InspectionGradeText.Points(score), day),
                            Is.EqualTo(PitchInspection.GradeFor(score, day)), score.ToString("0.00"));
                    }
                }
            }
            Assert.That(InspectionGradeText.Points(99.99999f), Is.EqualTo(100), "a perfect pitch is not 99");
        }

        [TestCase(InspectionGrade.APlus, GradeStyle.Good)]
        [TestCase(InspectionGrade.B, GradeStyle.Good)]
        [TestCase(InspectionGrade.C, GradeStyle.Warn)]
        [TestCase(InspectionGrade.D, GradeStyle.Warn)]
        [TestCase(InspectionGrade.F, GradeStyle.Bad)]
        public void GradeColours_FollowTheReportCardScale(InspectionGrade grade, string cls)
        {
            Assert.That(GradeStyle.ClassFor(grade), Is.EqualTo(cls));
        }
    }
}
