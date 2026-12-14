using Greenkeeper.Core;
using Greenkeeper.Gameplay;
using NUnit.Framework;

namespace Greenkeeper.Tests
{
    /// <summary>M.5a match schedule: StartDay + offset + k × interval.</summary>
    public class MatchCalendarTests
    {
        private static ContractInfo Contract(int startDay, int offset = 2, int interval = 3)
        {
            return new ContractInfo
            {
                ClubName = "Test SK",
                LeagueName = "Test",
                Tier = 1,
                StartDay = startDay,
                FirstMatchOffsetDays = offset,
                MatchIntervalDays = interval
            };
        }

        [Test]
        public void DefaultCalendar_MatchesOnDays3_6_9()
        {
            ContractInfo c = Contract(1);
            for (int day = 1; day <= 12; day++)
            {
                bool expected = day == 3 || day == 6 || day == 9 || day == 12;
                Assert.AreEqual(expected, MatchCalendar.IsMatchDay(day, c), $"day {day}");
            }
        }

        [TestCase(1, 2)]
        [TestCase(2, 1)]
        [TestCase(3, 0)]
        [TestCase(4, 2)]
        [TestCase(5, 1)]
        [TestCase(6, 0)]
        [TestCase(7, 2)]
        public void DaysUntilNextMatch_CountsDown(int day, int expected)
        {
            Assert.AreEqual(expected, MatchCalendar.DaysUntilNextMatch(day, Contract(1)));
        }

        [Test]
        public void NoContract_IsMinusOne_AndNeverMatchDay()
        {
            var none = default(ContractInfo);
            Assert.IsFalse(none.IsValid);
            Assert.AreEqual(-1, MatchCalendar.DaysUntilNextMatch(3, none));
            Assert.AreEqual(-1, MatchCalendar.NextMatchDay(3, none));
            Assert.IsFalse(MatchCalendar.IsMatchDay(3, none));
        }

        [Test]
        public void StartDay_ShiftsTheSchedule()
        {
            ContractInfo c = Contract(5);
            Assert.AreEqual(7, MatchCalendar.FirstMatchDay(c));
            Assert.IsTrue(MatchCalendar.IsMatchDay(7, c));
            Assert.IsTrue(MatchCalendar.IsMatchDay(10, c));
            Assert.IsFalse(MatchCalendar.IsMatchDay(6, c));
            Assert.AreEqual(10, MatchCalendar.NextMatchDay(8, c));
        }

        [Test]
        public void ZeroOffset_StartDayIsMatchDay()
        {
            ContractInfo c = Contract(4, 0, 2);
            Assert.IsTrue(MatchCalendar.IsMatchDay(4, c));
            Assert.IsFalse(MatchCalendar.IsMatchDay(5, c));
            Assert.IsTrue(MatchCalendar.IsMatchDay(6, c));
        }
    }
}
