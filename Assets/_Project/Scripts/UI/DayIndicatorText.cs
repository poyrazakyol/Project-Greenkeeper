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

        private static bool HasWindow(float min, float max) => max > 0f && max >= min;

        private static string Mm(float v) => System.Math.Round(v).ToString("0", CultureInfo.InvariantCulture);
    }
}
