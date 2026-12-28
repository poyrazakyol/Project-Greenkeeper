using System.Collections.Generic;
using System.Globalization;
using Greenkeeper.Core;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Player texts for weather and daily events (M.10d): the HUD status and
    /// the lines of the morning note. Pure; EditMode tested.
    /// </summary>
    public static class DayConditionsText
    {
        private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

        /// <summary>"açık", "bulutlu", "sıcak", "yağmurlu".</summary>
        public static string Weather(WeatherKind kind)
        {
            switch (kind)
            {
                case WeatherKind.Cloudy: return "bulutlu";
                case WeatherKind.Hot: return "sıcak";
                case WeatherKind.Rain: return "yağmurlu";
                default: return "açık";
            }
        }

        /// <summary>HUD block next to the day: "SICAK".</summary>
        public static string HudWeather(in DayConditions c) => TrText.Upper(Weather(c.Today.Weather));

        /// <summary>HUD block of today's event; empty on a day without one.</summary>
        public static string HudEvent(in DayConditions c)
        {
            switch (c.Today.Event)
            {
                case DayEventKind.Derby: return "DERBİ";
                case DayEventKind.YouthTraining: return "ANTRENMAN";
                case DayEventKind.Moles: return "KÖSTEBEK";
                default: return "";
            }
        }

        /// <summary>
        /// Place of the training rectangle. The tool shed stands at the +X goal,
        /// behind the +Z touchline; places count goal, middle, goal per side
        /// (DayEvents.TrainingZone).
        /// </summary>
        public static string Place(int place)
        {
            if (place < 0)
            {
                return "";
            }
            string along = place % 3 == 0 ? "kulübeye uzak kale" : place % 3 == 1 ? "orta saha" : "kulübe tarafındaki kale";
            return along + (place / 3 == 0 ? ", karşı kenar" : ", kulübe kenarı");
        }

        /// <summary>Lines about the new day and its promise for tomorrow; red = the day's difficulty.</summary>
        public static List<MorningSummaryText.Line> MorningLines(in DayConditions c)
        {
            var lines = new List<MorningSummaryText.Line>
            {
                new MorningSummaryText.Line("Bugün hava " + Weather(c.Today.Weather) + WeatherAdvice(c.Today.Weather),
                    c.Today.IsHardWeather)
            };
            switch (c.Today.Event)
            {
                case DayEventKind.Derby:
                    lines.Add(new MorningSummaryText.Line(
                        $"Bugün derbi: denetim {c.GradeOffset.ToString("0.#", Turkish)} puan daha sert, ödeme {Times(c.PayMultiplier)}", true));
                    break;
                case DayEventKind.YouthTraining:
                    lines.Add(new MorningSummaryText.Line(
                        $"Bu akşam gençlik antrenmanı var ({Place(c.TrainingPlaceToday)}): orası yıpranacak", true));
                    break;
                case DayEventKind.Moles:
                    lines.Add(new MorningSummaryText.Line("Gece köstebek gelmiş: toprak yığınlarını çatalla düzelt", true));
                    break;
            }
            lines.Add(new MorningSummaryText.Line("Yarın hava " + Weather(c.Tomorrow.Weather) + TomorrowEvent(c)));
            return lines;
        }

        private static string WeatherAdvice(WeatherKind kind)
        {
            switch (kind)
            {
                case WeatherKind.Hot: return ": güneş alan yerler çabuk kurur, gölgeler nemli kalır";
                case WeatherKind.Rain: return ": sulama bedava, çukurlara su dolar, sepet çabuk dolar";
                default: return "";
            }
        }

        private static string TomorrowEvent(in DayConditions c)
        {
            switch (c.Tomorrow.Event)
            {
                case DayEventKind.Derby: return $". Derbi günü, ödeme {Times(c.DerbyPayMultiplier)}";
                case DayEventKind.YouthTraining: return $". Akşam gençlik antrenmanı ({Place(c.TrainingPlaceTomorrow)})";
                case DayEventKind.Moles: return ". Çevrede köstebek görüldü";
                default: return "";
            }
        }

        private static string Times(float multiplier) => multiplier.ToString("0.##", Turkish) + " katı";
    }
}
