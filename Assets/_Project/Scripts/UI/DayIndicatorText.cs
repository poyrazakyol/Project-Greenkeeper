using System.Globalization;
using Greenkeeper.Core;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Pure text rules of the player HUD's day indicator and cut line
    /// (M.8.5a). No UnityEngine dependency; EditMode tested.
    /// </summary>
    public static class DayIndicatorText
    {
        /// <summary>"Gün 3 · Maç: 2 gün sonra" / "Gün 4 · Maç yarın" / "Gün 5 · MAÇ GÜNÜ" / "Gün 1".</summary>
        public static string DayLine(in DayStatus status)
        {
            string day = "Gün " + status.Day.ToString(CultureInfo.InvariantCulture);
            if (status.IsMatchDay)
            {
                return day + " · MAÇ GÜNÜ";
            }
            if (status.DaysUntilMatch == 1)
            {
                return day + " · Maç yarın";
            }
            if (status.DaysUntilMatch > 1)
            {
                return day + " · Maç: " + status.DaysUntilMatch.ToString(CultureInfo.InvariantCulture) + " gün sonra";
            }
            return day;
        }

        /// <summary>"Kesim 25 mm · ideal 25–35"; without a known window just "Kesim 25 mm".</summary>
        public static string CutLine(float cutMm, float idealMinMm, float idealMaxMm)
        {
            string cut = "Kesim " + Mm(cutMm) + " mm";
            return HasWindow(idealMinMm, idealMaxMm) ? cut + " · ideal " + Mm(idealMinMm) + "–" + Mm(idealMaxMm) : cut;
        }

        /// <summary>True when the cut height lies outside a known ideal window (the HUD tints it).</summary>
        public static bool CutOutsideWindow(float cutMm, float idealMinMm, float idealMaxMm)
        {
            return HasWindow(idealMinMm, idealMaxMm) && (cutMm < idealMinMm || cutMm > idealMaxMm);
        }

        // ---------- M.9-UI HUD blocks (hud.png layout; condensed caps) ----------

        /// <summary>"GÜN 3".</summary>
        public static string DayNumber(in DayStatus status) =>
            "GÜN " + status.Day.ToString(CultureInfo.InvariantCulture);

        /// <summary>"MAÇA 2 GÜN" / "MAÇ YARIN" / "MAÇ GÜNÜ"; empty without a contract.</summary>
        public static string MatchCountdown(in DayStatus status)
        {
            if (status.IsMatchDay)
            {
                return "MAÇ GÜNÜ";
            }
            if (status.DaysUntilMatch == 1)
            {
                return "MAÇ YARIN";
            }
            return status.DaysUntilMatch > 1
                ? "MAÇA " + status.DaysUntilMatch.ToString(CultureInfo.InvariantCulture) + " GÜN"
                : "";
        }

        public const string PhaseMorning = "SABAH";
        public const string PhaseNoon = "ÖĞLE";
        public const string PhaseAfternoon = "ÖĞLEDEN SONRA";
        public const string PhaseEvening = "AKŞAM";

        /// <summary>
        /// Time-of-day word from the normalized day (no clock — the game has
        /// none): quarters of Time01; the dusk warning always reads AKŞAM.
        /// </summary>
        public static string Phase(float time01, bool duskWarning)
        {
            if (duskWarning || time01 >= 0.75f)
            {
                return PhaseEvening;
            }
            if (time01 >= 0.5f)
            {
                return PhaseAfternoon;
            }
            return time01 >= 0.25f ? PhaseNoon : PhaseMorning;
        }

        /// <summary>"T · ACTION"; only the action when the hint has no key (hints off, M.10c).</summary>
        public static string WithKey(string key, string text) => string.IsNullOrEmpty(key) ? text : key + " · " + text;

        /// <summary>M.10b: "T · HIZ 4×".</summary>
        public static string Speed(float timeScale, string key) =>
            WithKey(key, "HIZ ") + timeScale.ToString("0.#", CultureInfo.GetCultureInfo("tr-TR")) + "×";

        /// <summary>M.10b: what holding [K] does today.</summary>
        public static string EndDayHint(bool matchDay, string key) =>
            WithKey(key, matchDay ? "DENETİM VE MAÇ (BASILI TUT)" : "GÜNÜ BİTİR (BASILI TUT)");

        /// <summary>"KESİM 25 MM".</summary>
        public static string CutHeight(float cutMm) => "KESİM " + Mm(cutMm) + " MM";

        /// <summary>Whole basket percent, 0..100, floored (same bucket as the event change key).</summary>
        public static int BasketPercent(float fill01) => MowerCutInfo.BasketPercent(fill01);

        /// <summary>"%70" / "DOLU".</summary>
        public static string BasketText(float fill01, bool full) =>
            full ? "DOLU" : "%" + BasketPercent(fill01).ToString(CultureInfo.InvariantCulture);

        /// <summary>Club monogram: initials of the first two words ("Yeşilvadi Amatör SK" → "YA").</summary>
        public static string ClubMark(string clubName)
        {
            if (string.IsNullOrWhiteSpace(clubName))
            {
                return "—";
            }
            string[] words = clubName.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            string mark = words[0].Substring(0, 1);
            if (words.Length > 1)
            {
                mark += words[1].Substring(0, 1);
            }
            return TrText.Upper(mark);
        }

        private static bool HasWindow(float min, float max) => max > 0f && max >= min;

        private static string Mm(float v) => System.Math.Round(v).ToString("0", CultureInfo.InvariantCulture);
    }
}
