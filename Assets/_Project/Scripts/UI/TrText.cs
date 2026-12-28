namespace Greenkeeper.UI
{
    /// <summary>
    /// Turkish upper case for the condensed caps of the new UI (M.9-UI).
    /// USS has no text-transform and the invariant culture maps i → I:
    /// "Yeşilvadi" must become "YEŞİLVADİ". Pure, EditMode tested.
    /// </summary>
    public static class TrText
    {
        public static string Upper(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text ?? "";
            }
            return text.Replace('i', 'İ').Replace('ı', 'I').ToUpperInvariant();
        }

        /// <summary>Share with its possessive suffix: "%9'u", "%20'si"; "%1'den azı" for a trace.</summary>
        public static string ShareOf(float share01)
        {
            int percent = (int)System.Math.Round(share01 * 100.0, System.MidpointRounding.AwayFromZero);
            return percent < 1 ? "%1'den azı" : "%" + percent + "'" + Possessive(percent);
        }

        private static string Possessive(int n)
        {
            switch (n % 10)
            {
                case 1: case 5: case 8: return "i";
                case 2: case 7: return "si";
                case 3: case 4: return "ü";
                case 6: return "sı";
                case 9: return "u";
            }
            switch (n % 100)
            {
                case 10: case 30: return "u";
                case 20: case 50: return "si";
                case 40: case 60: case 90: return "ı";
                case 70: case 80: return "i";
                default: return "ü"; // yüz
            }
        }
    }
}
