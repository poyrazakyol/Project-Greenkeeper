namespace Greenkeeper.Core
{
    public enum HeldTool
    {
        Mower = 0,
        Liner = 1,
        Hose = 2,
        Fork = 3,
        /// <summary>M.10d; only once a kit is bought.</summary>
        Sprinkler = 4
    }

    public enum AimState
    {
        /// <summary>No ground in reach under the crosshair, or the tool measures no spot.</summary>
        None = 0,
        Low = 1,
        Ideal = 2,
        High = 3
    }

    /// <summary>
    /// Payload of the OnToolReadout channel (M.10b): what the player HUD shows
    /// about the held tool — the spot under the crosshair, the target window
    /// and one note for the whole pitch. Points and grade are the report card's
    /// own (ToolReadoutRules), so the HUD never shows a number the card
    /// contradicts. Raised only when a shown value changes.
    /// </summary>
    public struct ToolReadout : System.IEquatable<ToolReadout>
    {
        public HeldTool Tool;
        public AimState Aim;
        /// <summary>Mower: grass height (mm). Hose: moisture 0–100. Fork: damage 0–100.</summary>
        public int AimValue;
        /// <summary>Target window of the active league; both 0 when the tool has none.</summary>
        public int TargetMin;
        public int TargetMax;
        /// <summary>Points the report card would print for this item right now.</summary>
        public int CardScore;
        /// <summary>Grade of those points, by the active league's thresholds.</summary>
        public InspectionGrade CardGrade;
        /// <summary>Hose: flow (l/s), pressure step (1-based) and number of steps.</summary>
        public float FlowLPerSec;
        public int PressureStep;
        public int PressureSteps;
        /// <summary>Sprinkler: how many are carried and how many stand on the pitch.</summary>
        public int InHand;
        public int Placed;
        /// <summary>Sprinkler: one stands within reach.</summary>
        public bool CanPickUp;
        /// <summary>Sprinkler: 0–100 while one is put down or picked up.</summary>
        public int HandlingPercent;
        /// <summary>Mower: lowest cut that is safe for the tallest grass around the deck and the aim (one-third rule); 0 = no grass there.</summary>
        public int SafeCutMm;
        /// <summary>Mower: the chosen cut is below that and would stress the turf.</summary>
        public bool CutTooDeep;
        /// <summary>Mower: the cut to choose next: the safe cut nearest the target, or the chosen one when it is fine; 0 = no grass there.</summary>
        public int AdvisedCutMm;
        /// <summary>Mower: the cut chosen now.</summary>
        public int CutMm;

        public bool Equals(ToolReadout o) =>
            Tool == o.Tool && Aim == o.Aim && AimValue == o.AimValue && TargetMin == o.TargetMin &&
            TargetMax == o.TargetMax && CardScore == o.CardScore && CardGrade == o.CardGrade &&
            FlowLPerSec == o.FlowLPerSec && PressureStep == o.PressureStep && PressureSteps == o.PressureSteps &&
            InHand == o.InHand && Placed == o.Placed && CanPickUp == o.CanPickUp && HandlingPercent == o.HandlingPercent &&
            SafeCutMm == o.SafeCutMm && CutTooDeep == o.CutTooDeep &&
            AdvisedCutMm == o.AdvisedCutMm && CutMm == o.CutMm;

        public override bool Equals(object obj) => obj is ToolReadout o && Equals(o);
        public override int GetHashCode() => ((int)Tool * 397) ^ (AimValue * 31) ^ (CardScore * 7) ^ (int)CardGrade;
    }
}
