using System.Globalization;
using Greenkeeper.Core;

namespace Greenkeeper.UI
{
    /// <summary>Pure texts of the HUD's tool readout (M.10b); EditMode tested.</summary>
    public static class ToolReadoutText
    {
        /// <summary>Measured value under the crosshair: "NEM 42", "BOY 48 MM", "HASAR 80".</summary>
        public static string Aim(in ToolReadout r)
        {
            if (r.Tool == HeldTool.Liner)
            {
                return "";
            }
            if (r.Aim == AimState.None)
            {
                return "SAHAYA YAKINDAN BAK";
            }
            switch (r.Tool)
            {
                case HeldTool.Mower: return "BOY " + Int(r.AimValue) + " MM";
                case HeldTool.Hose:
                case HeldTool.Sprinkler: return "NEM " + Int(r.AimValue);
                default: return "HASAR " + Int(r.AimValue);
            }
        }

        /// <summary>State word; the colour only repeats it.</summary>
        public static string State(in ToolReadout r)
        {
            if (r.Aim == AimState.None || r.Tool == HeldTool.Liner)
            {
                return "";
            }
            if (r.Tool == HeldTool.Fork)
            {
                return r.Aim == AimState.High ? "KEL" : r.Aim == AimState.Low ? "HASARLI" : "SAĞLAM";
            }
            if (r.Aim == AimState.Ideal)
            {
                return "İDEAL";
            }
            bool low = r.Aim == AimState.Low;
            return r.Tool != HeldTool.Mower ? (low ? "KURU" : "FAZLA") : (low ? "KISA" : "UZUN");
        }

        /// <summary>"HEDEF 30–85"; empty for the liner and the fork.</summary>
        public static string Target(in ToolReadout r) =>
            r.TargetMax > 0 ? "HEDEF " + Int(r.TargetMin) + "–" + Int(r.TargetMax) : "";

        /// <summary>"ÇİM NOTU 71 · B": points and grade the report card would print for this item now.</summary>
        public static string Note(in ToolReadout r) =>
            NoteName(r.Tool) + " NOTU " + Int(r.CardScore) + " · " + InspectionGradeText.ToLabel(r.CardGrade);

        private static string NoteName(HeldTool tool)
        {
            switch (tool)
            {
                case HeldTool.Mower: return "ÇİM";
                case HeldTool.Hose:
                case HeldTool.Sprinkler: return "NEM";
                case HeldTool.Fork: return "HASAR";
                default: return "ÇİZGİ";
            }
        }

        /// <summary>Tab above the panel: tool name and its number key.</summary>
        public static string Tab(HeldTool tool, string key)
        {
            switch (tool)
            {
                case HeldTool.Mower: return WithKeyAfter("BİÇME MAKİNESİ", key);
                case HeldTool.Liner: return WithKeyAfter("ÇİZGİ ARABASI", key);
                case HeldTool.Hose: return WithKeyAfter("HORTUM", key);
                case HeldTool.Sprinkler: return WithKeyAfter("FISKİYE", key);
                default: return WithKeyAfter("DİVOT ÇATALI", key);
            }
        }

        private static string WithKeyAfter(string text, string key) => string.IsNullOrEmpty(key) ? text : text + " · " + key;

        /// <summary>"5 L/SN".</summary>
        public static string Flow(in ToolReadout r) =>
            r.FlowLPerSec.ToString("0.#", CultureInfo.GetCultureInfo("tr-TR")) + " L/SN";

        /// <summary>What to do about the one-third rule in the strip ahead; empty without grass.</summary>
        public static string CutAdvice(in ToolReadout r)
        {
            if (r.Tool != HeldTool.Mower || r.SafeCutMm <= 0)
            {
                return "";
            }
            if (r.CutTooDeep)
            {
                return "ÇOK DERİN · EN AZ " + Int(System.Math.Max(r.SafeCutMm, r.TargetMin)) + " MM";
            }
            if (r.SafeCutMm > r.TargetMax)
            {
                return "ÖNCE " + Int(r.SafeCutMm) + " MM, SONRA TEKRAR BİÇ";
            }
            return r.CutMm > r.TargetMax ? "KESİMİ " + Int(r.AdvisedCutMm) + " MM'YE İNDİR"
                : r.CutMm < r.TargetMin ? "KESİMİ " + Int(r.AdvisedCutMm) + " MM'YE ÇIKAR"
                : "BU KESİM UYGUN";
        }

        /// <summary>One-time note when a deep cut first wears the turf.</summary>
        public const string FirstStress = "Çim yıprandı: üçte birden fazla kestin.\n1–2 gecede toparlar.";

        /// <summary>Seconds of cutting left: "48 SN".</summary>
        public static string Fuel(in MowerCutInfo c) => Int(MowerCutInfo.WholeSeconds(c.FuelSeconds)) + " SN";

        /// <summary>Fuel warning; empty while there is enough.</summary>
        public static string FuelNote(in MowerCutInfo c) =>
            !c.HasFuel ? "" : c.FuelEmpty ? "YAKIT BİTTİ · KULÜBEDE DOLDUR" : c.FuelLow ? "YAKIT AZ · KULÜBEDE DOLDUR" : "";

        /// <summary>"ELDE 1 · YERDE 1".</summary>
        public static string Sprinklers(in ToolReadout r) => "ELDE " + Int(r.InHand) + " · YERDE " + Int(r.Placed);

        /// <summary>Standing beside one the interact key comes first.</summary>
        public static string SprinklerHint(in ToolReadout r, string interactKey, string useKey) =>
            r.CanPickUp ? interactKey + " · TOPLA (BASILI TUT)" : r.InHand > 0 ? useKey + " · YERE KOY (BASILI TUT)" : "";

        /// <summary>Tool keys; the shed and a full basket ask for the interact key first.</summary>
        public static string Hint(HeldTool tool, bool basketFull, string interactKey, string wheelKey, bool canRefuel = false)
        {
            if (tool == HeldTool.Mower && canRefuel)
            {
                return interactKey + " · DEPOYU DOLDUR (BASILI TUT)";
            }
            switch (tool)
            {
                case HeldTool.Mower: return basketFull ? interactKey + " · SEPETİ BOŞALT (BASILI TUT)" : wheelKey + " · KESİM BOYU";
                case HeldTool.Hose: return wheelKey + " · BASINÇ";
                default: return "";
            }
        }

        /// <summary>Legend of the pitch view: mark, meaning; colour class is the caller's.</summary>
        public static string LegendLow(HeldTool tool)
        {
            switch (tool)
            {
                case HeldTool.Mower: return "KISA";
                case HeldTool.Hose:
                case HeldTool.Sprinkler: return "KURU";
                case HeldTool.Fork: return "HASARLI";
                default: return "EKSİK ÇİZGİ";
            }
        }

        /// <summary>Second legend entry; empty for the liner.</summary>
        public static string LegendHigh(HeldTool tool)
        {
            switch (tool)
            {
                case HeldTool.Mower: return "UZUN";
                case HeldTool.Hose:
                case HeldTool.Sprinkler: return "FAZLA";
                case HeldTool.Fork: return "KEL";
                default: return "";
            }
        }

        public static string LegendIdeal(HeldTool tool) =>
            tool == HeldTool.Fork ? "SAĞLAM" : tool == HeldTool.Liner ? "BOYALI" : "İDEAL";

        private static string Int(int v) => v.ToString(CultureInfo.InvariantCulture);
    }
}
