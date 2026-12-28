using System;

namespace Greenkeeper.Core
{
    /// <summary>Weather of one day (GDD §3.2.4, M.10d). Values are written into saves: append only.</summary>
    public enum WeatherKind
    {
        Clear = 0,
        Cloudy = 1,
        Hot = 2,
        Rain = 3
    }

    /// <summary>Daily event (GDD §3.2.8, M.10d). Values are written into saves: append only.</summary>
    public enum DayEventKind
    {
        None = 0,
        Derby = 1,
        YouthTraining = 2,
        Moles = 3
    }

    /// <summary>
    /// What a day brings. Decided one day ahead, so the forecast in the
    /// morning note is a promise. At most one of weather / event is a
    /// difficulty.
    /// </summary>
    [Serializable]
    public struct DayPlan : IEquatable<DayPlan>
    {
        public int Day;
        public WeatherKind Weather;
        public DayEventKind Event;
        /// <summary>Seeds the day's own details (heap positions, training zone).</summary>
        public uint Seed;

        public bool IsHardWeather => Weather == WeatherKind.Hot || Weather == WeatherKind.Rain;
        public int DifficultyCount => (IsHardWeather ? 1 : 0) + (Event != DayEventKind.None ? 1 : 0);

        /// <summary>Same trouble as another day (two calm days do not count).</summary>
        public bool SameDifficultyAs(in DayPlan other) =>
            DifficultyCount > 0 && other.DifficultyCount > 0
            && Event == other.Event && (Event != DayEventKind.None || Weather == other.Weather);

        public bool Equals(DayPlan o) => Day == o.Day && Weather == o.Weather && Event == o.Event && Seed == o.Seed;
        public override bool Equals(object obj) => obj is DayPlan o && Equals(o);
        public override int GetHashCode() => (Day * 397) ^ ((int)Weather * 31 + (int)Event) ^ (int)Seed;
        public override string ToString() => $"D{Day} {Weather}{(Event == DayEventKind.None ? "" : " + " + Event)}";
    }
}
