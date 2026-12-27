namespace Greenkeeper.Core
{
    public enum HeldTool
    {
        Mower = 0,
        Liner = 1,
        Hose = 2,
        Fork = 3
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
    /// and the state of the whole pitch. The area share and the score use the
    /// report card's own measures (ToolReadoutRules), so the HUD never shows a
    /// number the card contradicts. Raised only when a shown value changes.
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
        /// <summary>Share of the pitch (liner: of the lines) that is right, whole percent, rounded down.</summary>
        public int AreaPercent;
        /// <summary>Points the report card would print for this item right now.</summary>
        public int CardScore;
        /// <summary>Hose: flow (l/s), pressure step (1-based) and number of steps.</summary>
        public float FlowLPerSec;
        public int PressureStep;
        public int PressureSteps;

        public bool Equals(ToolReadout o) =>
            Tool == o.Tool && Aim == o.Aim && AimValue == o.AimValue && TargetMin == o.TargetMin &&
            TargetMax == o.TargetMax && AreaPercent == o.AreaPercent && CardScore == o.CardScore &&
            FlowLPerSec == o.FlowLPerSec && PressureStep == o.PressureStep && PressureSteps == o.PressureSteps;

        public override bool Equals(object obj) => obj is ToolReadout o && Equals(o);
        public override int GetHashCode() => ((int)Tool * 397) ^ (AimValue * 31) ^ (AreaPercent * 7) ^ CardScore;
    }
}
