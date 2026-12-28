using Greenkeeper.Core;
using Unity.Mathematics;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Pure draw of a day's weather and event (GDD §3.2.4 / §3.2.8, M.10d).
    /// Same career seed, contract and previous days = same plan. A day never
    /// carries two difficulties: a derby wins over hard weather, hard weather
    /// over the small events. Nothing hard on the first days of a career, and
    /// something for certain on one of the next two.
    /// </summary>
    public static class DayPlanGenerator
    {
        /// <param name="previous">Plan of the day before (default on day 1).</param>
        /// <param name="beforeThat">Plan two days before.</param>
        public static DayPlan Generate(uint careerSeed, int day, in ContractInfo contract, in DayPlan previous,
            in DayPlan beforeThat, WeatherProfileSO weather, DayEventProfileSO events)
        {
            uint seed = math.hash(new uint3(careerSeed, (uint)day, 0x6D2B79F5u));
            var random = new Random(seed == 0 ? 1u : seed);
            // Fixed number of draws per day, whatever comes out.
            float weatherRoll = random.NextFloat();
            float eventRoll = random.NextFloat();
            float kindRoll = random.NextFloat();
            float derbyRoll = random.NextFloat();
            float calmRoll = random.NextFloat();

            var plan = new DayPlan { Day = day, Seed = random.NextUInt(1u, uint.MaxValue) };
            plan.Weather = EasyWeather(calmRoll, weather);
            if (day <= weather.calmDays)
            {
                return plan;
            }

            if (IsDerby(day, contract, derbyRoll, careerSeed, events))
            {
                plan.Event = DayEventKind.Derby;
                return plan;
            }

            bool streakFull = weather.maxSameDifficultyInARow <= 1 || previous.SameDifficultyAs(beforeThat);
            DayPlan hard = plan;
            hard.Weather = AnyWeather(weatherRoll, weather);
            if (hard.IsHardWeather)
            {
                return streakFull && hard.SameDifficultyAs(previous) ? plan : hard;
            }

            if (eventRoll < events.eventChance)
            {
                DayPlan eventful = plan;
                eventful.Event = kindRoll < events.molesShare ? DayEventKind.Moles : DayEventKind.YouthTraining;
                // The match already wears the pitch that evening.
                if (eventful.Event == DayEventKind.YouthTraining && MatchCalendar.IsMatchDay(day, contract))
                {
                    eventful.Event = DayEventKind.Moles;
                }
                if (!(streakFull && eventful.SameDifficultyAs(previous)))
                {
                    return eventful;
                }
            }
            bool lastChance = day == weather.calmDays + weather.firstDifficultyWithinDays;
            return lastChance && previous.DifficultyCount == 0 && beforeThat.DifficultyCount == 0
                ? FirstDifficulty(plan, kindRoll, weather.firstRainShare)
                : plan;
        }

        /// <summary>
        /// The days after the calm start were easy too: rain with its own
        /// share, else hot or an event, equally likely. Reuses a roll of the day, so the number of draws
        /// stays the same.
        /// </summary>
        private static DayPlan FirstDifficulty(DayPlan plan, float kindRoll, float rainShare)
        {
            if (kindRoll < rainShare)
            {
                plan.Weather = WeatherKind.Rain;
            }
            else if (kindRoll < 0.5f * (1f + rainShare))
            {
                plan.Weather = WeatherKind.Hot;
            }
            else
            {
                plan.Event = DayEventKind.Moles;
            }
            return plan;
        }

        /// <summary>A match of a high enough tier, not the contract's first one, and not after another derby.</summary>
        private static bool IsDerby(int day, in ContractInfo contract, float roll, uint careerSeed, DayEventProfileSO events)
        {
            if (!contract.IsValid || contract.Tier < events.derbyMinTier || !MatchCalendar.IsMatchDay(day, contract))
            {
                return false;
            }
            int match = MatchCalendar.MatchesPlayedThrough(day, contract);
            // Alternate matches only, so two derbies never follow each other; the seed picks which half.
            uint half = math.hash(new uint2(careerSeed, (uint)contract.StartDay)) & 1u;
            return match >= 2 && (uint)match % 2u == half && roll < events.derbyChance * 2f;
        }

        private static WeatherKind EasyWeather(float roll, WeatherProfileSO p)
        {
            float sum = p.clear.weight + p.cloudy.weight;
            return sum <= 0f || roll * sum < p.clear.weight ? WeatherKind.Clear : WeatherKind.Cloudy;
        }

        private static WeatherKind AnyWeather(float roll, WeatherProfileSO p)
        {
            float r = roll * (p.clear.weight + p.cloudy.weight + p.hot.weight + p.rain.weight);
            if ((r -= p.hot.weight) < 0f) return WeatherKind.Hot;
            if ((r -= p.rain.weight) < 0f) return WeatherKind.Rain;
            return WeatherKind.Clear;
        }
    }
}
