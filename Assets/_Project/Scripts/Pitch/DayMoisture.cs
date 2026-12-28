using Unity.Mathematics;

namespace Greenkeeper.Pitch
{
    /// <summary>What one day does to the moisture of the pitch (from WeatherProfileSO, M.10d).</summary>
    public struct DayMoistureParams
    {
        /// <summary>Moisture units a fully sunlit cell loses over the day.</summary>
        public float EvaporationPerDay;
        /// <summary>Part of that a cell shaded all day keeps (0–1).</summary>
        public float ShadeRelief;
        /// <summary>Moisture units rain adds over the day.</summary>
        public float RainPerDay;
        /// <summary>Extra rain water that collects in the deepest low spots.</summary>
        public float LowSpotRain;
        /// <summary>Rain falls between these times of the day (DayClock.Time01).</summary>
        public float RainStart01;
        public float RainEnd01;
    }

    /// <summary>
    /// Moisture change of the running day per cell class (TDD §3.4, M.10d). A
    /// class is 8 shade levels × 8 drainage levels, so the tick reads one
    /// table entry per cell. The change between two moments is the difference
    /// of two whole-number totals: byte cells lose nothing to rounding, any
    /// tick length gives the same day, and the only state to save is the time.
    /// </summary>
    public sealed class DayMoisture
    {
        public const int Levels = 8;
        public const int ClassCount = Levels * Levels;

        private readonly float[] _loss = new float[ClassCount];
        private readonly float[] _gain = new float[ClassCount];
        private float _rainStart;
        private float _rainEnd;

        public static byte ClassOf(int shadeLevel, int drainageLevel) =>
            (byte)(math.clamp(shadeLevel, 0, Levels - 1) + Levels * math.clamp(drainageLevel, 0, Levels - 1));

        /// <summary>0–1 → level 0–7.</summary>
        public static int LevelOf(float value01) => (int)math.round(math.saturate(value01) * (Levels - 1));

        public void Configure(in DayMoistureParams p)
        {
            for (int c = 0; c < ClassCount; c++)
            {
                float shade = (c % Levels) / (float)(Levels - 1);
                float low = (c / Levels) / (float)(Levels - 1);
                _loss[c] = math.max(0f, p.EvaporationPerDay) * (1f - math.saturate(p.ShadeRelief) * shade);
                _gain[c] = p.RainPerDay > 0f ? p.RainPerDay + math.max(0f, p.LowSpotRain) * low : 0f;
            }
            _rainStart = p.RainStart01;
            _rainEnd = math.max(p.RainStart01, p.RainEnd01);
        }

        /// <summary>0–1 share of the day's rain that has fallen by <paramref name="time01"/>.</summary>
        public float RainFallen01(float time01) =>
            _rainEnd > _rainStart ? math.saturate((time01 - _rainStart) / (_rainEnd - _rainStart)) : (time01 >= _rainEnd ? 1f : 0f);

        private int TotalAt(int c, float rain01, float time01) =>
            (int)math.floor(_gain[c] * rain01 - _loss[c] * math.saturate(time01));

        /// <summary>Fills the per-class change between two times of the day; false when nothing changes.</summary>
        public bool Fill(int[] delta, float from01, float to01)
        {
            float rainFrom = RainFallen01(from01);
            float rainTo = RainFallen01(to01);
            bool any = false;
            for (int c = 0; c < ClassCount; c++)
            {
                delta[c] = TotalAt(c, rainTo, to01) - TotalAt(c, rainFrom, from01);
                any |= delta[c] != 0;
            }
            return any;
        }

        public static byte Apply(byte moisture, int delta)
        {
            int m = moisture + delta;
            return (byte)(m < 0 ? 0 : m > 100 ? 100 : m);
        }
    }
}
