using Greenkeeper.Core;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using Greenkeeper.UI;
using NUnit.Framework;
using UnityEditor;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.8.5a pure rules: share curve, sprint rule, day clock remainder, dusk
    /// warning, per-day → per-second scaling and the HUD day/cut texts.
    /// </summary>
    public class DayPacingRulesTests
    {
        // ---------------------------------------------------------- share curve

        [Test]
        public void ShareCurve_HitsKneeAndFullPoints()
        {
            Assert.That(ShareCurve.Evaluate(0f, 0.5f, 0.85f, 0.7f), Is.EqualTo(0f));
            Assert.That(ShareCurve.Evaluate(0.25f, 0.5f, 0.85f, 0.7f), Is.EqualTo(0.425f).Within(1e-5f));
            Assert.That(ShareCurve.Evaluate(0.5f, 0.5f, 0.85f, 0.7f), Is.EqualTo(0.85f).Within(1e-5f));
            Assert.That(ShareCurve.Evaluate(0.6f, 0.5f, 0.85f, 0.7f), Is.EqualTo(0.925f).Within(1e-5f));
            Assert.That(ShareCurve.Evaluate(0.7f, 0.5f, 0.85f, 0.7f), Is.EqualTo(1f));
            Assert.That(ShareCurve.Evaluate(1f, 0.5f, 0.85f, 0.7f), Is.EqualTo(1f));
        }

        [Test]
        public void ShareCurve_IsMonotoneAndClamped()
        {
            float previous = -1f;
            for (int k = -10; k <= 110; k++)
            {
                float v = ShareCurve.Evaluate(k / 100f, 0.45f, 0.85f, 0.7f);
                Assert.That(v, Is.InRange(0f, 1f));
                Assert.That(v, Is.GreaterThanOrEqualTo(previous), $"share {k}%");
                previous = v;
            }
        }

        [Test]
        public void ShareCurve_ZeroFullShare_IsIdentity()
        {
            Assert.That(ShareCurve.Evaluate(0.37f, 0f, 0f, 0f), Is.EqualTo(0.37f).Within(1e-6f));
            Assert.That(ShareCurve.Evaluate(1.5f, 0f, 0f, 0f), Is.EqualTo(1f));
        }

        [TestCase(StadiumSceneBuilder.LeagueTier1Path)]
        [TestCase(StadiumSceneBuilder.LeagueTier2Path)]
        public void League_SharesAtKnee_NotAPlus_SharesAtFull_APlus(string path)
        {
            // Decision 1 (M.8.5): reaching the "A share" on every area item
            // must not be enough for A+; A+ needs the clearly higher full share.
            var league = AssetDatabase.LoadAssetAtPath<LeagueStandardSO>(path);
            Assert.IsNotNull(league);
            InspectionStandard s = league.ToStandard();
            Assert.That(Total(s, s.AreaKneeShare), Is.LessThan(s.GradeAPlus), "all shares at the knee");
            Assert.That(Total(s, s.AreaFullShare), Is.GreaterThanOrEqualTo(s.GradeAPlus), "all shares at full");
        }

        /// <summary>Total with every area share equal to <paramref name="share"/>, lines and damage perfect.</summary>
        private static float Total(in InspectionStandard s, float share)
        {
            var h = new HeightBreakdown
            {
                Band01 = share,
                IdealShare01 = share,
                BandCredit01 = s.AreaCredit(share),
                IdealCredit01 = s.AreaCredit(share)
            };
            var scores = new InspectionScores
            {
                GrassHeight = PitchInspection.HeightScore(h, s),
                Lines = 100f,
                Moisture = 100f * s.AreaCredit(share),
                Damage = 100f
            };
            return PitchInspection.Combine(scores, s);
        }

        // ---------------------------------------------------------- sprint rule

        [Test]
        public void MoveSpeed_PushToolInUse_LocksSprint()
        {
            Assert.That(MoveSpeedRule.Resolve(3.5f, 6f, 1.5f, true, true), Is.EqualTo(5.25f).Within(1e-5f));
            Assert.That(MoveSpeedRule.Resolve(3.5f, 6f, 1.5f, false, true), Is.EqualTo(5.25f).Within(1e-5f));
        }

        [Test]
        public void MoveSpeed_NotInUse_SprintIsFree_ButNeverSlowerThanWork()
        {
            Assert.That(MoveSpeedRule.Resolve(3.5f, 6f, 1.5f, true, false), Is.EqualTo(6f));
            Assert.That(MoveSpeedRule.Resolve(3.5f, 6f, 1.5f, false, false), Is.EqualTo(5.25f).Within(1e-5f));
            // Elite-class multiplier faster than sprint: sprint does not slow it down.
            Assert.That(MoveSpeedRule.Resolve(3.5f, 6f, 2.3f, true, false), Is.EqualTo(8.05f).Within(1e-4f));
        }

        [Test]
        public void MoveSpeed_NonPositiveMultiplier_MeansOne()
        {
            Assert.That(MoveSpeedRule.Resolve(3.5f, 6f, 0f, false, false), Is.EqualTo(3.5f));
        }

        // ---------------------------------------------------------- day pacing

        [Test]
        public void DayClock_RemainingGameSeconds_AndIsOver()
        {
            var clock = DayClock.StartOfGame;
            clock.Time01 = 0.25f;
            Assert.That(clock.RemainingGameSeconds(480f), Is.EqualTo(360f).Within(1e-3f));
            Assert.That(clock.IsOver, Is.False);
            clock.Time01 = 1f;
            Assert.That(clock.RemainingGameSeconds(480f), Is.EqualTo(0f));
            Assert.That(clock.IsOver, Is.True);
            Assert.That(clock.RemainingGameSeconds(0f), Is.EqualTo(0f));
        }

        [Test]
        public void Dusk_WarnsInTheLastMinute()
        {
            Assert.That(DayEndController.IsDusk(61f, 480f, 60f), Is.False);
            Assert.That(DayEndController.IsDusk(60f, 480f, 60f), Is.True);
            Assert.That(DayEndController.IsDusk(0f, 480f, 60f), Is.True);
            Assert.That(DayEndController.IsDusk(10f, 480f, 0f), Is.False, "warning disabled");
            Assert.That(DayEndController.IsDusk(0f, 0f, 60f), Is.False, "no day length");
        }

        [Test]
        public void Evaporation_PerDayTotal_IndependentOfDayLength()
        {
            // M.10d: the change follows the time of day (0–1), whatever the tick count.
            var moisture = new DayMoisture();
            moisture.Configure(new DayMoistureParams { EvaporationPerDay = 18f });
            var delta = new int[DayMoisture.ClassCount];
            foreach (int ticks in new[] { 720, 1920 })
            {
                int total = 0;
                for (int t = 0; t < ticks; t++)
                {
                    moisture.Fill(delta, t / (float)ticks, (t + 1) / (float)ticks);
                    total += delta[0];
                }
                Assert.That(total, Is.EqualTo(-18), ticks + " ticks");
            }
        }

        // ---------------------------------------------------------- HUD texts

        [Test]
        public void DayLine_MatchCountdown()
        {
            Assert.That(DayIndicatorText.DayLine(new DayStatus { Day = 3, DaysUntilMatch = 2 }), Is.EqualTo("Gün 3 · Maç: 2 gün sonra"));
            Assert.That(DayIndicatorText.DayLine(new DayStatus { Day = 4, DaysUntilMatch = 1 }), Is.EqualTo("Gün 4 · Maç yarın"));
            Assert.That(DayIndicatorText.DayLine(new DayStatus { Day = 5, DaysUntilMatch = 0, IsMatchDay = true }), Is.EqualTo("Gün 5 · MAÇ GÜNÜ"));
            Assert.That(DayIndicatorText.DayLine(new DayStatus { Day = 1, DaysUntilMatch = -1 }), Is.EqualTo("Gün 1"));
        }

        [Test]
        public void CutLine_ShowsLeagueWindow()
        {
            Assert.That(DayIndicatorText.CutLine(25f, 25f, 35f), Is.EqualTo("Kesim 25 mm · ideal 25–35"));
            Assert.That(DayIndicatorText.CutLine(30f, 0f, 0f), Is.EqualTo("Kesim 30 mm"));
            Assert.That(DayIndicatorText.CutOutsideWindow(20f, 22f, 28f), Is.True);
            Assert.That(DayIndicatorText.CutOutsideWindow(25f, 22f, 28f), Is.False);
            Assert.That(DayIndicatorText.CutOutsideWindow(20f, 0f, 0f), Is.False, "no window, no warning");
        }
    }
}
