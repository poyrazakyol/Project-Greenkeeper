using System.Globalization;

namespace Greenkeeper.UI
{
    /// <summary>Turkish lira formatting for the HUD and screens: "1.250 ₺".</summary>
    public static class Money
    {
        private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

        public static string Format(int amount)
        {
            return amount.ToString("N0", Turkish) + " ₺";
        }

        /// <summary>Signed change: "+1.250 ₺" / "−2.500 ₺".</summary>
        public static string FormatSigned(int amount)
        {
            if (amount == 0)
            {
                return Format(0);
            }
            return (amount > 0 ? "+" : "−") + Format(System.Math.Abs(amount));
        }

        /// <summary>Multiplier with a Turkish decimal comma: "1,25".</summary>
        public static string FormatMultiplier(float multiplier)
        {
            return multiplier.ToString("0.##", Turkish);
        }
    }
}
