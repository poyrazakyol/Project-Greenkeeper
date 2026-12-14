using Greenkeeper.Core;
using Greenkeeper.Gameplay;
using NUnit.Framework;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// Report card comment selection (M.4): talks about the weakest item, in
    /// the band of that item's grade, deterministic per day, safe on empty pools.
    /// </summary>
    public class InspectionFeedbackTests
    {
        private InspectionStandard _s;
        private string[][][] _pools;

        [SetUp]
        public void SetUp()
        {
            _s = InspectionTestUtil.UnitStandard();
            _pools = new[]
            {
                new[] { new[] { "h-good" }, new[] { "h-ok" }, new[] { "h-bad" } },
                new[] { new[] { "l-good" }, new[] { "l-ok-0", "l-ok-1", "l-ok-2", "l-ok-3" }, new[] { "l-bad" } },
                new[] { new[] { "m-good" }, new[] { "m-ok" }, new[] { "m-bad" } },
                new[] { new[] { "d-good" }, new[] { "d-ok" }, new[] { "d-bad" } }
            };
        }

        [TestCase(InspectionGrade.APlus, FeedbackBand.Good)]
        [TestCase(InspectionGrade.B, FeedbackBand.Good)]
        [TestCase(InspectionGrade.C, FeedbackBand.Ok)]
        [TestCase(InspectionGrade.D, FeedbackBand.Ok)]
        [TestCase(InspectionGrade.F, FeedbackBand.Bad)]
        public void BandFor_Grade(InspectionGrade grade, FeedbackBand expected)
        {
            Assert.That(InspectionFeedback.BandFor(grade), Is.EqualTo(expected));
        }

        [Test]
        public void Pick_TalksAboutTheWeakestItem_InItsBand()
        {
            var scores = new InspectionScores { GrassHeight = 90f, Lines = 10f, Moisture = 80f, Damage = 100f };
            Assert.That(InspectionFeedback.WeakestItem(scores), Is.EqualTo((int)InspectionItemKind.Lines));
            Assert.That(InspectionFeedback.Pick(scores, _s, _pools, 1), Is.EqualTo("l-bad"));

            scores.Lines = 65f; // C → ok band; still the weakest
            Assert.That(InspectionFeedback.Pick(scores, _s, _pools, 1), Does.StartWith("l-ok-"));
        }

        [Test]
        public void Pick_NoLinesAtAll_UsesTheAbsentPool()
        {
            AddAbsentLinePool();
            var scores = new InspectionScores { GrassHeight = 90f, Lines = 0f, Moisture = 80f, Damage = 100f };
            scores.Line.Coverage = 0f;
            Assert.That(InspectionFeedback.IsAbsent(scores, InspectionItemKind.Lines), Is.True);
            Assert.That(InspectionFeedback.Pick(scores, _s, _pools, 1), Is.EqualTo("l-absent"));
        }

        [Test]
        public void Pick_SomeLinesButBad_UsesTheBadPool_NotAbsent()
        {
            AddAbsentLinePool();
            var scores = new InspectionScores { GrassHeight = 90f, Lines = 5f, Moisture = 80f, Damage = 100f };
            scores.Line.Coverage = 0.05f;
            Assert.That(InspectionFeedback.IsAbsent(scores, InspectionItemKind.Lines), Is.False);
            Assert.That(InspectionFeedback.Pick(scores, _s, _pools, 1), Is.EqualTo("l-bad"));
        }

        [Test]
        public void Pick_AbsentOnlyAppliesToLines()
        {
            AddAbsentLinePool();
            var scores = new InspectionScores { GrassHeight = 10f, Lines = 90f, Moisture = 80f, Damage = 100f };
            scores.Line.Coverage = 0f; // irrelevant: the weakest item is grass height
            Assert.That(InspectionFeedback.IsAbsent(scores, InspectionItemKind.GrassHeight), Is.False);
            Assert.That(InspectionFeedback.Pick(scores, _s, _pools, 1), Is.EqualTo("h-bad"));
        }

        [Test]
        public void Pick_NoLines_WithoutAbsentPool_FallsBackToBad()
        {
            var scores = new InspectionScores { GrassHeight = 90f, Lines = 0f, Moisture = 80f, Damage = 100f };
            Assert.That(InspectionFeedback.Pick(scores, _s, _pools, 1), Is.EqualTo("l-bad"));
        }

        private void AddAbsentLinePool()
        {
            int lines = (int)InspectionItemKind.Lines;
            _pools[lines] = new[] { _pools[lines][0], _pools[lines][1], _pools[lines][2], new[] { "l-absent" } };
        }

        [Test]
        public void Pick_TiesGoToTheFirstItem()
        {
            var scores = new InspectionScores { GrassHeight = 100f, Lines = 100f, Moisture = 100f, Damage = 100f };
            Assert.That(InspectionFeedback.WeakestItem(scores), Is.EqualTo(0));
            Assert.That(InspectionFeedback.Pick(scores, _s, _pools, 7), Is.EqualTo("h-good"));
        }

        [Test]
        public void Pick_IsDeterministicPerDay_AndVariesAcrossDays()
        {
            var scores = new InspectionScores { GrassHeight = 90f, Lines = 65f, Moisture = 80f, Damage = 100f };
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int day = 1; day <= 20; day++)
            {
                string first = InspectionFeedback.Pick(scores, _s, _pools, day);
                Assert.That(InspectionFeedback.Pick(scores, _s, _pools, day), Is.EqualTo(first));
                seen.Add(first);
            }
            Assert.That(seen.Count, Is.GreaterThan(1), "Different days should not always pick the same line.");
        }

        [Test]
        public void Pick_EmptyOrMissingPools_ReturnEmpty()
        {
            var scores = new InspectionScores { GrassHeight = 10f, Lines = 90f, Moisture = 90f, Damage = 90f };
            Assert.That(InspectionFeedback.Pick(scores, _s, null, 1), Is.EqualTo(string.Empty));

            _pools[0] = new[] { new string[0], new string[0], new string[0] };
            Assert.That(InspectionFeedback.Pick(scores, _s, _pools, 1), Is.EqualTo(string.Empty));
        }

        [Test]
        public void BuildReport_CarriesItemsGradesAndTotal()
        {
            var scores = new InspectionScores
            {
                GrassHeight = 96f, Lines = 50f, Moisture = 80f, Damage = 100f, Total = 81.5f, Grade = InspectionGrade.B
            };
            InspectionReport r = InspectionFeedback.BuildReport(scores, _s, 4, "Amatör Lig", 1,
                new[] { "Çim boyu", "Çizgiler", "Nem", "Hasar" }, _pools);

            Assert.That(r.Day, Is.EqualTo(4));
            Assert.That(r.Tier, Is.EqualTo(1));
            Assert.That(r.Items.Length, Is.EqualTo(4));
            Assert.That(r.Items[0].Grade, Is.EqualTo(InspectionGrade.APlus));
            Assert.That(r.Items[1].Grade, Is.EqualTo(InspectionGrade.D));
            Assert.That(r.Items[1].DisplayName, Is.EqualTo("Çizgiler"));
            Assert.That(r.TotalScore, Is.EqualTo(81.5f));
            Assert.That(r.Grade, Is.EqualTo(InspectionGrade.B));
            Assert.That(r.FeedbackLine, Is.EqualTo("l-ok-0").Or.StartWith("l-ok-"));
        }
    }
}
