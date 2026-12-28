using System.Collections.Generic;
using System.Globalization;
using Greenkeeper.Core;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Morning summary lines (pure; M.9-UI moved them out of the M.1–M.6
    /// OnGUI panel unchanged so the note can be tested). Red lines are the
    /// ones the old panel drew in orange (promotion, erosion); the match-day
    /// warning becomes its own small red note.
    /// </summary>
    public static class MorningSummaryText
    {
        public readonly struct Line
        {
            public readonly string Text;
            public readonly bool Red;

            public Line(string text, bool red = false)
            {
                Text = text;
                Red = red;
            }
        }

        public sealed class Summary
        {
            public string Title;
            public readonly List<Line> Lines = new List<Line>();
            /// <summary>Non-empty on a match day: the separate red note.</summary>
            public string MatchDayNote = "";
            public string Footer;
        }

        public const string MatchDayWarning = "BUGÜN MAÇ GÜNÜ — saha hazır olunca [K] basılı tut: denetim ve maç";

        public static Summary Build(in DayReport report, bool hasMatch, in MatchDamageReport match,
            bool hasIncome, in EconomyDelta income)
        {
            var s = new Summary
            {
                Title = TrText.Upper($"Gün {report.Day} bitti"),
                Footer = $"[Enter / Esc] Gün {report.Day + 1} — yeni güne başla",
            };

            bool matchLines = report.MatchPlayed && hasMatch && match.Day == report.Day;
            if (matchLines)
            {
                s.Lines.Add(new Line($"Maçta {match.DivotCount} yerde çim söküldü, sahanın {TrText.ShareOf(match.BaldRatio)} kel"));
                string reason = MatchReason(match);
                if (reason.Length > 0)
                {
                    s.Lines.Add(new Line(reason));
                }
            }

            bool incomeLine = hasIncome && income.Day == report.Day;
            if (incomeLine)
            {
                s.Lines.Add(new Line($"Maç geliri {Money.FormatSigned(income.Change)} · Bakiye {Money.Format(income.Balance)}"));
                if (income.PromotionEarned)
                {
                    s.Lines.Add(new Line($"TERFİ: {income.NextClubName} (Kademe {income.NextTier}) teklif gönderdi", red: true));
                }
            }

            s.Lines.Add(new Line($"Gece: çim {report.AverageGrowthMm.ToString("0.0", Turkish)} mm uzadı"));
            s.Lines.Add(new Line(report.DriedCellCount > 0 ? $"Sahanın {Share(report.DriedCellCount, report)} kurudu" : "Kuruyan yer yok"));
            s.Lines.Add(new Line(MoistureNight(report.AverageMoistureDelta)));
            int eroded = report.ErodedCellCount + report.ErosionSpreadCellCount;
            if (eroded > 0)
            {
                // M.6: neglect is visible on the card — a nudge to repair, not a penalty line.
                s.Lines.Add(new Line($"Onarılmayan hasar büyüdü: sahanın {Share(eroded, report)}", red: true));
            }

            if (report.NextMatchInDays == 0)
            {
                s.MatchDayNote = MatchDayWarning;
            }
            else if (report.NextMatchInDays > 0)
            {
                s.Lines.Add(new Line(report.NextMatchInDays == 1 ? "Maç: yarın" : $"Maç: {report.NextMatchInDays} gün sonra"));
            }
            return s;
        }

        private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

        private static string Share(int cells, in DayReport report) =>
            TrText.ShareOf(report.CellCount > 0 ? cells / (float)report.CellCount : 0f);

        private static string MoistureNight(float delta)
        {
            int points = (int)System.Math.Round(System.Math.Abs(delta), System.MidpointRounding.AwayFromZero);
            return points == 0 ? "Gece zemin nemi değişmedi" : $"Gece zemin nemi {points} puan {(delta > 0f ? "arttı" : "azaldı")}";
        }

        /// <summary>One-third rule, told once at the start of a career.</summary>
        public const string CutRule = "Çimin üçte birinden fazlasını tek seferde kesme, yoksa sararır.";

        /// <summary>Note of the first morning: no night to report, the first match and the cutting rule instead.</summary>
        public static Summary FirstDay(int day, int daysUntilMatch)
        {
            var s = new Summary { Title = TrText.Upper($"Gün {day}"), Footer = "[Enter / Esc] İşe başla" };
            if (daysUntilMatch > 0)
            {
                s.Lines.Add(new Line(daysUntilMatch == 1 ? "İlk maç: yarın" : $"İlk maç: {daysUntilMatch} gün sonra"));
            }
            s.Lines.Add(new Line(CutRule, red: true));
            return s;
        }

        /// <summary>Why the match hurt more than usual (kick-off conditions), or empty.</summary>
        public static string MatchReason(in MatchDamageReport m)
        {
            bool wet = m.WetBoostAvg >= 1.05f;
            bool longGrass = m.LongGrassBoostAvg >= 1.05f;
            if (wet && longGrass)
            {
                return "Islak zemin ve uzun çim hasarı artırdı.";
            }
            if (wet)
            {
                return "Islak zemin hasarı artırdı.";
            }
            return longGrass ? "Uzun çim hasarı artırdı." : "";
        }
    }
}
