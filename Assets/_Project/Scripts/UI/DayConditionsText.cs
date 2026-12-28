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

        /// <summary>HUD block next to the day: "BUGÜN AÇIK · YARIN YAĞMUR".</summary>
        public static string HudWeather(in DayConditions c) =>
            "BUGÜN " + HudName(c.Today.Weather) + " · YARIN " + HudName(c.Tomorrow.Weather);

        private static string HudName(WeatherKind kind) => kind == WeatherKind.Rain ? "YAĞMUR" : TrText.Upper(Weather(kind));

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

        /// <summary>
        /// Lines about the new day and its promise for tomorrow, each with what
        /// to do about it; red = the day's difficulty.
        /// </summary>
        /// <param name="matchToday">The card is written tonight: watering cannot wait for tomorrow's rain.</param>
        public static List<MorningSummaryText.Line> MorningLines(in DayConditions c, bool matchToday)
        {
            var lines = new List<MorningSummaryText.Line>
            {
                new MorningSummaryText.Line("Bugün hava " + Weather(c.Today.Weather) + ": " + TodayAdvice(c, matchToday),
                    c.Today.IsHardWeather)
            };
            if (matchToday && c.Today.Weather == WeatherKind.Rain)
            {
                // Ending the day early lets the rest of the rain fall, and the
                // water it leaves can no longer be forked away.
                lines.Add(new MorningSummaryText.Line("Maçtan önce yağmurun dinmesini bekle, birikintileri çatalla boşalt", true));
            }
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
            lines.Add(new MorningSummaryText.Line(TomorrowLine(c, matchToday)));
            return lines;
        }

        private static string TodayAdvice(in DayConditions c, bool matchToday)
        {
            switch (c.Today.Weather)
            {
                case WeatherKind.Hot: return "önce güneş alan yerleri sula, gölgeler nemli kalır";
                case WeatherKind.Rain:
                    return matchToday
                        ? "sulama yapma, biçmeye bak" // the match line speaks of the puddles
                        : "sulama yapma, biçmeye bak. Çukurlarda biriken suyu çatalla boşalt";
                case WeatherKind.Cloudy: return "çim yavaş kurur, biçmeye öncelik ver";
                // Tomorrow's line says what to do about the water.
                default: return c.Tomorrow.Weather == WeatherKind.Rain ? "biçmek için iyi gün" : "biç, kuru yerleri sula";
            }
        }

        private static string TomorrowLine(in DayConditions c, bool matchToday)
        {
            string weather = "Yarın hava " + Weather(c.Tomorrow.Weather);
            switch (c.Tomorrow.Event)
            {
                case DayEventKind.Derby: return $"{weather}. Derbi günü, ödeme {Times(c.DerbyPayMultiplier)}: eksikleri bugünden kapat";
                case DayEventKind.YouthTraining: return $"{weather}. Akşam gençlik antrenmanı ({Place(c.TrainingPlaceTomorrow)}): orada çatal gerekecek";
                case DayEventKind.Moles: return weather + ". Çevrede köstebek görüldü: çatala vakit ayır";
            }
            switch (c.Tomorrow.Weather)
            {
                case WeatherKind.Rain:
                    return matchToday
                        ? "Yarın yağmur var, ama maç bu akşam: sulamayı yağmura bırakma"
                        : c.Today.Weather == WeatherKind.Rain
                            ? "Yarın da yağmur var"
                            : "Yarın yağmur var, bugün sulamana gerek yok";
                case WeatherKind.Hot: return "Yarın hava sıcak: biçmeyi bugün ilerlet, yarın su ister";
                default: return weather;
            }
        }

        private static string Times(float multiplier) => multiplier.ToString("0.##", Turkish) + " katı";
    }
}
