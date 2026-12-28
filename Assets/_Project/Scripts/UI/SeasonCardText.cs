using Greenkeeper.Core;

namespace Greenkeeper.UI
{
    /// <summary>Season report card text (M.8.5b, pure; SeasonCompleteScreen fills its labels from it).</summary>
    public static class SeasonCardText
    {
        public const string Title = "SEZON TAMAMLANDI";
        public const string GradeCaption = "SEZON KARNESİ";

        /// <summary>"Kuzeyliman Belediyespor · 3. Lig · Kademe 2".</summary>
        public static string Subtitle(in SeasonSummary s)
        {
            string club = string.IsNullOrEmpty(s.ClubName) ? "" : s.ClubName + " · ";
            return $"{club}{s.LeagueName} · Kademe {s.Tier}";
        }

        /// <summary>Season score under the big letter: "87 / 100", "— / 100" with no match.</summary>
        public static string Score(in SeasonSummary s) =>
            s.Matches != null && s.Matches.Length > 0 ? $"{InspectionGradeText.Points(s.AverageScore)} / 100" : "— / 100";

        public static string Grade(in SeasonSummary s) =>
            s.Matches != null && s.Matches.Length > 0 ? InspectionGradeText.ToLabel(s.SeasonGrade) : "—";

        /// <summary>"5 maç · 13 gün · terfi 5. gün · en iyi not A".</summary>
        public static string Stats(in SeasonSummary s)
        {
            int count = s.Matches != null ? s.Matches.Length : 0;
            string line = $"{count} maç · {s.LastDay} gün";
            if (s.PromotionDay > 0)
            {
                line += $" · terfi {s.PromotionDay}. gün";
            }
            if (count > 0)
            {
                line += $" · en iyi not {InspectionGradeText.ToLabel(s.BestGrade)}";
            }
            return line;
        }

        public static string MatchDay(in SeasonMatchEntry m) => m.Derby ? $"Gün {m.Day} · derbi" : $"Gün {m.Day}";
        public static string MatchTier(in SeasonMatchEntry m) => $"K{m.Tier}";
        public static string MatchScore(in SeasonMatchEntry m) => InspectionGradeText.Points(m.Score).ToString();
        public static string MatchIncome(in SeasonMatchEntry m) => Money.FormatSigned(m.Income);

        /// <summary>Under a picture: "İLK MAÇ · GÜN 2 · 64 C"; score and grade only if the match is on the card.</summary>
        public static string PhotoCaption(bool first, in SeasonPhoto photo, in SeasonSummary s)
        {
            string line = $"{(first ? "İLK MAÇ" : "SON MAÇ")} · GÜN {photo.Day}";
            if (s.Matches != null)
            {
                foreach (SeasonMatchEntry m in s.Matches)
                {
                    if (m.Day == photo.Day)
                    {
                        return $"{line} · {InspectionGradeText.Points(m.Score)} {InspectionGradeText.ToLabel(m.Grade)}";
                    }
                }
            }
            return line;
        }

        public static string TotalIncome(in SeasonSummary s) => $"Toplam maç geliri: {Money.Format(s.TotalIncome)}";

        public const string PartialNote = "Kayıt bu sürümden eski: önceki maçlar bu karneye girmedi.";
        public const string ContinueHint = "Aynı sözleşmeyle oynamaya devam edebilirsin.";
    }
}
