using Greenkeeper.Core;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Report card form text (M.9-UI, pure; ReportCardScreen fills its labels
    /// from it). The economy branches are the M.5b ones, only split into the
    /// form's big amount, the small rule line and the promotion line.
    /// </summary>
    public static class ReportCardText
    {
        public const string FormTitle = "SAHA DENETİM FORMU";

        /// <summary>"No. 005 · MAÇ ÖNCESİ" / "No. 004 · GÜNLÜK" — the form number is the day.</summary>
        public static string FormNumber(in InspectionReport r) =>
            $"No. {r.Day:000} · " + (r.IsMatchDay ? "MAÇ ÖNCESİ" : "GÜNLÜK");

        public static string League(in InspectionReport r) => $"{r.LeagueName} · Kademe {r.Tier}";

        public static string Date(in InspectionReport r) => $"Gün {r.Day}";

        /// <summary>The form's fourth field: "Bu akşam" / "Yarın" / "3 gün sonra" / "—".</summary>
        public static string NextMatch(in InspectionReport r)
        {
            if (r.IsMatchDay)
            {
                return "Bu akşam";
            }
            if (r.DaysUntilNextMatch < 0)
            {
                return "—";
            }
            return r.DaysUntilNextMatch == 1 ? "Yarın" : $"{r.DaysUntilNextMatch} gün sonra";
        }

        public struct EconomyLines
        {
            /// <summary>False: no contract, the economy block stays hidden.</summary>
            public bool Visible;
            public string Amount;
            public string Detail;
            public string Promotion;
            /// <summary>Match income paid today and above zero.</summary>
            public bool Paid;
            public bool PromotionEarned;
        }

        public static EconomyLines Economy(in InspectionReport r, bool hasEconomy, in EconomyDelta e)
        {
            var lines = new EconomyLines { Visible = true, Amount = "", Detail = "", Promotion = "" };
            bool paidToday = hasEconomy && e.Reason == EconomyChangeReason.MatchIncome && e.Day == r.Day;
            if (!r.IsMatchDay)
            {
                lines.Visible = r.DaysUntilNextMatch >= 0;
                lines.Amount = "—";
                lines.Detail = "Bugün maç yok · gelir maç günü ödenir";
            }
            else if (paidToday)
            {
                lines.Amount = Money.FormatSigned(e.Change);
                lines.Detail = $"{Money.Format(e.IncomeBaseFee)} × {Money.FormatMultiplier(e.IncomeMultiplier)} " +
                               $"({InspectionGradeText.ToLabel(e.IncomeGrade)})";
                lines.Paid = e.Change > 0;
            }
            else
            {
                lines.Amount = "…";
                lines.Detail = "Maç geliri hesaplanıyor…";
            }

            if (paidToday && e.PromotionEarned)
            {
                lines.PromotionEarned = true;
                lines.Promotion = $"TERFİ! {e.NextClubName} (Kademe {e.NextTier}) teklif gönderecek";
            }
            else if (hasEconomy && e.PromotionRequired > 0)
            {
                lines.Promotion = $"Terfi serisi {e.PromotionStreak} / {e.PromotionRequired} " +
                                  $"({InspectionGradeText.ToLabel(e.PromotionMinGrade)} ve üstü, art arda maç)";
            }
            return lines;
        }
    }
}
